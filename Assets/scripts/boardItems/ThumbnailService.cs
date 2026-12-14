using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Yaguar.StoryMaker.DB;

// Loads the thumbnails of the works (and the profile pictures) for the whole app.
// - One texture per image (folder/id), shared by every screen that shows it, counted by references
// - The same image asked twice while it loads is loaded once
// - Disk cache first (imageCache in persistentDataPath, by the server timestamp), then the server
// - A queue by priority: what is visible goes first, and what is not wanted anymore is dropped before it starts
// - Failed downloads are retried; a missing file is not
// - The images nobody shows are kept for a while (LRU) and then destroyed
public class ThumbnailService : MonoBehaviour
{
    public enum Priority { Prefetch = 0, Normal = 1, Visible = 2 }

    const int MaxParallelDownloads = 6;
    const int MaxDiskDecodesPerFrame = 3;
    const int MaxDiskChecksPerFrame = 24;
    const int MaxUnusedTextures = 80;
    const int MaxAttempts = 3;
    const float RetryDelay = 1.5f;      // doubled on each attempt
    const float DownloadTimeout = 30f;
    const float MetaFlushInterval = 10f;

    static ThumbnailService instance;
    public static ThumbnailService Instance {
        get {
            if (instance == null) {
                GameObject go = new GameObject("ThumbnailService");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ThumbnailService>();
            }
            return instance;
        }
    }

    public static string CacheDir => Application.persistentDataPath + "/imageCache";

    // A request for an image. It holds a reference to it until Release
    public class Request
    {
        internal Entry entry;
        internal Action<Request> onDone;
        internal Priority priority;
        internal bool released;

        public bool Done { get; internal set; }
        public Texture2D Texture => entry?.texture;
        public Sprite Sprite => entry?.GetSprite();
    }

    internal enum State { Queued, NetQueued, Downloading, Ready, Failed }

    internal class Entry
    {
        public string key, folder, id, userId, timestamp;
        public State state;
        public Texture2D texture;
        Sprite sprite;
        public int refCount;
        public bool detached;           // replaced by a newer version: not in the dictionary anymore
        public readonly List<Request> waiting = new List<Request>();
        public int attempts;
        public float retryAt, startedAt, lastUsed;
        public int downloadToken;
        public long order;
        public Priority priority;

        public Sprite GetSprite() {
            if (sprite == null && texture != null)
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
            return sprite;
        }

        public void DestroyAssets() {
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);
            sprite = null;
            texture = null;
        }
    }

    [Serializable]
    class ImageMeta
    {
        public string serverTimestamp;
        public long lastAccess;
    }

    readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
    readonly List<Entry> pending = new List<Entry>();       // Queued + NetQueued
    readonly List<Entry> downloading = new List<Entry>();
    readonly Dictionary<string, ImageMeta> dirtyMetas = new Dictionary<string, ImageMeta>();
    long nextOrder;
    bool trimNeeded;
    float nextMetaFlush;

    // Loads an image. onDone gets null when it fails. The texture is shared: do not destroy it or change it.
    // The image is kept loaded while the request lives: Release it when it is not shown anymore
    public Request Load(string folder, string id, string timestamp, string userId, Action<Texture2D> onDone, Priority priority = Priority.Normal) {
        return Load(folder, id, timestamp, userId, r => onDone?.Invoke(r.Texture), priority);
    }

    public Request Load(string folder, string id, string timestamp, string userId, Action<Request> onDone, Priority priority = Priority.Normal) {
        string key = folder + "/" + id;
        entries.TryGetValue(key, out Entry e);

        if (e != null && e.state == State.Ready && e.texture == null) {
            // Its texture was destroyed outside: loaded again
            e.DestroyAssets();
            e.state = State.Queued;
            Enqueue(e);
        }

        if (e != null && IsOutdated(e.timestamp, timestamp)) {
            if (e.state == State.Ready || e.state == State.Downloading) {
                // The one loaded is old: a new entry; the old one lives while it is shown
                Detach(e);
                e = null;
            } else {
                e.timestamp = timestamp; // not loaded yet: it loads the newer one
            }
        }

        if (e == null) {
            e = new Entry { key = key, folder = folder, id = id, userId = userId, timestamp = timestamp, state = State.Queued };
            entries[key] = e;
            Enqueue(e);
        } else if (e.state == State.Failed) {
            // Asked again after failing: one more try
            e.attempts = 0;
            e.state = State.NetQueued;
            e.retryAt = 0;
            Enqueue(e);
        }

        Request r = new Request { entry = e, onDone = onDone, priority = priority };
        e.refCount++;
        if (e.state == State.Ready) {
            e.lastUsed = Time.realtimeSinceStartup;
            Notify(r);
        } else {
            e.waiting.Add(r);
        }
        return r;
    }

    // The request is not wanted anymore: if it did not start, it is dropped
    public void Release(Request r) {
        if (r == null || r.released)
            return;
        r.released = true;
        Entry e = r.entry;
        e.waiting.Remove(r);
        e.refCount--;
        if (e.refCount > 0)
            return;

        switch (e.state) {
            case State.Queued:
            case State.NetQueued:
            case State.Failed:
                pending.Remove(e);
                Forget(e);
                e.DestroyAssets();
                break;
            case State.Ready:
                e.lastUsed = Time.realtimeSinceStartup;
                if (e.detached)
                    e.DestroyAssets();
                else
                    trimNeeded = true;
                break;
            case State.Downloading:
                break; // it is cached when it arrives
        }
    }

    public void SetPriority(Request r, Priority priority) {
        if (r != null)
            r.priority = priority;
    }

    // An image saved by somebody else (an upload, a profile picture): the disk gets it, and the loaded one is
    // replaced when it is older
    public void Store(string folder, string id, byte[] bytes, string timestamp) {
        WriteDisk(folder, id, bytes, timestamp);
        if (entries.TryGetValue(folder + "/" + id, out Entry e) && e.state == State.Ready && IsOutdated(e.timestamp, timestamp))
            Detach(e);
    }

    // Wanted is newer than had. No wanted version: anything loaded is fine
    static bool IsOutdated(string had, string wanted) {
        if (string.IsNullOrEmpty(wanted))
            return false;
        if (string.IsNullOrEmpty(had))
            return true;
        return string.CompareOrdinal(had, wanted) < 0;
    }

    void Enqueue(Entry e) {
        e.order = nextOrder++;
        if (!pending.Contains(e))
            pending.Add(e);
    }

    void Detach(Entry e) {
        Forget(e);
        e.detached = true;
        if (e.state == State.Ready && e.refCount == 0)
            e.DestroyAssets();
    }

    void Forget(Entry e) {
        if (entries.TryGetValue(e.key, out Entry current) && current == e)
            entries.Remove(e.key);
    }

    void Notify(Request r) {
        r.Done = true;
        try {
            r.onDone?.Invoke(r);
        } catch (Exception ex) {
            Debug.LogException(ex);
        }
    }

    void Complete(Entry e, Texture2D tex) {
        e.texture = tex;
        e.state = tex != null ? State.Ready : State.Failed;
        e.lastUsed = Time.realtimeSinceStartup;
        List<Request> toNotify = new List<Request>(e.waiting);
        e.waiting.Clear();
        foreach (Request r in toNotify)
            Notify(r);

        if (e.refCount <= 0) {
            if (e.state == State.Failed || e.detached) {
                Forget(e);
                e.DestroyAssets();
            } else {
                trimNeeded = true;
            }
        }
    }

    void Update() {
        if (pending.Count > 0) {
            float now = Time.realtimeSinceStartup;
            foreach (Entry e in pending)
                e.priority = HighestPriority(e);
            pending.Sort(ComparePending);
            ProcessDisk();
            ProcessNetwork(now);
        }
        CheckTimeouts();
        if (trimNeeded)
            TrimUnused();
        if (dirtyMetas.Count > 0 && Time.realtimeSinceStartup >= nextMetaFlush)
            FlushMetas();
    }

    static Priority HighestPriority(Entry e) {
        Priority p = Priority.Prefetch;
        foreach (Request r in e.waiting) {
            if (r.priority > p)
                p = r.priority;
        }
        return p;
    }

    static int ComparePending(Entry a, Entry b) {
        int byPriority = b.priority.CompareTo(a.priority);
        return byPriority != 0 ? byPriority : a.order.CompareTo(b.order);
    }

    void ProcessDisk() {
        int decodes = 0, checks = 0;
        for (int i = 0; i < pending.Count && decodes < MaxDiskDecodesPerFrame && checks < MaxDiskChecksPerFrame; i++) {
            Entry e = pending[i];
            if (e.state != State.Queued)
                continue;
            checks++;
            byte[] bytes = ReadDisk(e.folder, e.id, e.timestamp);
            if (bytes == null) {
                e.state = State.NetQueued;
                continue;
            }
            decodes++;
            Texture2D tex = Decode(bytes, e.key);
            if (tex == null) {
                e.state = State.NetQueued; // corrupted file: downloaded again
                continue;
            }
            pending.RemoveAt(i);
            i--;
            Complete(e, tex);
        }
    }

    void ProcessNetwork(float now) {
        for (int i = 0; i < pending.Count && downloading.Count < MaxParallelDownloads; i++) {
            Entry e = pending[i];
            if (e.state != State.NetQueued || e.retryAt > now)
                continue;
            pending.RemoveAt(i);
            i--;
            StartDownload(e);
        }
    }

    void StartDownload(Entry e) {
        e.state = State.Downloading;
        e.startedAt = Time.realtimeSinceStartup;
        int token = ++e.downloadToken;
        downloading.Add(e);
        FirebaseStoryMakerDBManager.Instance.DownloadImageBytes(e.folder, e.id, e.userId, (bytes, missing) => OnDownloaded(e, token, bytes, missing));
    }

    void OnDownloaded(Entry e, int token, byte[] bytes, bool missing) {
        if (token != e.downloadToken || e.state != State.Downloading)
            return; // timed out before
        downloading.Remove(e);

        Texture2D tex = bytes != null && bytes.Length > 0 ? Decode(bytes, e.key) : null;
        if (tex == null) {
            DownloadFailed(e, missing);
            return;
        }
        if (!e.detached) {
            try {
                WriteDisk(e.folder, e.id, bytes, e.timestamp);
            } catch (Exception ex) {
                Debug.LogWarning("ThumbnailService: could not cache " + e.key + ": " + ex.Message);
            }
        }
        Complete(e, tex);
    }

    void DownloadFailed(Entry e, bool missing) {
        e.attempts++;
        if (!missing && e.attempts < MaxAttempts && e.refCount > 0) {
            e.state = State.NetQueued;
            e.retryAt = Time.realtimeSinceStartup + RetryDelay * Mathf.Pow(2, e.attempts - 1);
            Enqueue(e);
        } else {
            Complete(e, null);
        }
    }

    void CheckTimeouts() {
        float now = Time.realtimeSinceStartup;
        for (int i = downloading.Count - 1; i >= 0; i--) {
            Entry e = downloading[i];
            if (now - e.startedAt < DownloadTimeout)
                continue;
            downloading.RemoveAt(i);
            e.downloadToken++; // the late answer is ignored
            Debug.LogWarning("ThumbnailService: timeout " + e.key);
            DownloadFailed(e, false);
        }
    }

    void TrimUnused() {
        trimNeeded = false;
        List<Entry> unused = new List<Entry>();
        foreach (Entry e in entries.Values) {
            if (e.state == State.Ready && e.refCount <= 0)
                unused.Add(e);
        }
        if (unused.Count <= MaxUnusedTextures)
            return;
        unused.Sort((a, b) => a.lastUsed.CompareTo(b.lastUsed));
        for (int i = 0; i < unused.Count - MaxUnusedTextures; i++) {
            Forget(unused[i]);
            unused[i].DestroyAssets();
        }
    }

    static Texture2D Decode(byte[] bytes, string name) {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(bytes)) {
            Destroy(tex);
            return null;
        }
        tex.name = name;
        return tex;
    }

    // ---- Disk cache ----

    static string ImagePath(string folder, string id) => Path.Combine(CacheDir, folder, id + ".jpg");
    static string MetaPath(string folder, string id) => Path.Combine(CacheDir, folder, id + ".meta");

    byte[] ReadDisk(string folder, string id, string timestamp) {
        try {
            string path = ImagePath(folder, id);
            string metaPath = MetaPath(folder, id);
            if (!File.Exists(path) || !File.Exists(metaPath))
                return null;
            if (!dirtyMetas.TryGetValue(metaPath, out ImageMeta meta))
                meta = JsonUtility.FromJson<ImageMeta>(File.ReadAllText(metaPath));
            if (meta == null || IsOutdated(meta.serverTimestamp, timestamp))
                return null;
            byte[] bytes = File.ReadAllBytes(path);
            // Its last use is saved later, with the others
            meta.lastAccess = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            MarkMetaDirty(metaPath, meta);
            return bytes;
        } catch (Exception ex) {
            Debug.LogWarning("ThumbnailService: could not read the cache of " + folder + "/" + id + ": " + ex.Message);
            return null;
        }
    }

    void WriteDisk(string folder, string id, byte[] bytes, string timestamp) {
        string dir = Path.Combine(CacheDir, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(ImagePath(folder, id), bytes);
        string metaPath = MetaPath(folder, id);
        ImageMeta meta = new ImageMeta { serverTimestamp = timestamp ?? "", lastAccess = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        dirtyMetas.Remove(metaPath);
        File.WriteAllText(metaPath, JsonUtility.ToJson(meta));
    }

    void MarkMetaDirty(string metaPath, ImageMeta meta) {
        if (dirtyMetas.Count == 0)
            nextMetaFlush = Time.realtimeSinceStartup + MetaFlushInterval;
        dirtyMetas[metaPath] = meta;
    }

    void FlushMetas() {
        foreach (var pair in dirtyMetas) {
            try {
                if (File.Exists(pair.Key))
                    File.WriteAllText(pair.Key, JsonUtility.ToJson(pair.Value));
            } catch (Exception ex) {
                Debug.LogWarning("ThumbnailService: could not save " + pair.Key + ": " + ex.Message);
            }
        }
        dirtyMetas.Clear();
    }

    void OnApplicationPause(bool paused) {
        if (paused)
            FlushMetas();
    }

    void OnApplicationQuit() {
        FlushMetas();
    }
}
