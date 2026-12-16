using BoardItems.BoardData;
using Firebase.Database;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Mathematics;
using UnityEngine;
using Yaguar.Auth;
using Yaguar.FirebaseRest;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;

namespace BoardItems
{
    [Serializable]
    public class FilmData
    {
        public int speed;
        public string id;
        public int localId;
        public int framecount;
        public Texture2D thumb;
        public string name;
        public string userID;
        public string username;
        public string timestamp;
        public int likes;
        public bool isPublic;
        public List<string> tags;
        // The users that made it, the one that modified it last at the end (WorkCreators)
        public List<string> creators;
        public void AddTag(string tagID) {
            if (tags == null) {
                tags = new List<string>();
            }
            if (!tags.Contains(tagID)) {
                tags.Add(tagID);
            }
        }
        public bool IsMyStory() {
            if (userID == null || (Data.Instance.userData.userDataInDatabase != null && userID == Data.Instance.userData.userDataInDatabase.uid))
                return true;
            return false;
        }
        public Sprite GetSprite() {
            if (thumb == null) {
                Debug.LogError("No thumb for film id: " + id);
                return null;
            }
            return Sprite.Create(thumb, new Rect(0, 0, thumb.width, thumb.height), Vector2.zero);
        }
        public string GetTimestamp() {
            DateTime dateTime = DateTime.Parse(timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind);
            return dateTime.ToLocalTime().ToString("dd-MM-yyyy");
        }
    }

    [Serializable]
    public class ServerFilmData
    {
        public string name;
        public string userID;
        public int likes;
        public int speed;
        public string timestamp;
        public bool isPublic;
        public List<string> tags;
        public List<string> creators;
    }

    public class ScenesData : MonoBehaviour {

        [field: SerializeField] public Vector2Int ThumbSize { get; private set; }

        string sdSeparator = "|";
        string fieldSeparator = "#";
        public List<FilmData> userFilmsData;
        public List<FilmData> filmsData;
        public FilmData currentFilmData;
        // public string currentName;

        public bool loadedDone;
        // True when the story being edited was started with StartNewStory, false when it was loaded
        public bool IsNewStory { get; private set; }

        public bool ScenesDataLoadedDone { get; private set; }

        string initTimeStamp;

#if UNITY_WEBGL && !UNITY_EDITOR
        StreamListener streamListener;
#endif

        private void Start() {
            //Events.OnThemesLoadedComplete += LoadThemeFilmMetadataFromServer;
            FirebaseAuthManager.Instance.OnTokenUpdated += OnTokenUpdated;
            FirebaseAuthManager.Instance.OnSignedOut += OnSignedOut;
            StoryMakerEvents.ChangeSpeed += ChangeSpeed;
        }
                
        private void OnDestroy() {
            //Events.OnThemesLoadedComplete -= LoadUserFilmMetadataFromServer;
            FirebaseAuthManager.Instance.OnTokenUpdated -= OnTokenUpdated;
            FirebaseAuthManager.Instance.OnSignedOut -= OnSignedOut;
            StoryMakerEvents.ChangeSpeed -= ChangeSpeed;
        }
        void ChangeSpeed(int speed) {
            if (currentFilmData != null) {
                currentFilmData.speed = speed;
                ScenesManager.Instance.currentFilmData = currentFilmData;
            }
        }

        public void StartNewStory(string storyName) {
            Debug.Log("#StartNewStory");
            ScenesManager.Instance.Restart();
            //hace un nuevo id unico:
            ScenesManager.Instance.currentFDataID = UnityEngine.Random.Range(0, 1000).ToString();
            bool idExists = false;
            foreach (FilmData filmData in userFilmsData) {
                if (ScenesManager.Instance.currentFDataID == filmData.id)
                    idExists = true;
            }
            currentFilmData = new FilmData();
            currentFilmData.name = storyName;
            loadedStoryAssets = null;
            loadedStoryAssetsId = null;
            ScenesManager.Instance.currentFilmData = currentFilmData;
            ScenesManager.Instance.currentFDataID = "";
            if (idExists) {
                Debug.Log("#StartNewStory idExists");
                StartNewStory(storyName);
            }

            IsNewStory = true;
            StoryMakerEvents.OnStartNewStory();
            loadedDone = true;
        }

        void OnSignedOut() {
            userFilmsData = new();
#if UNITY_WEBGL && !UNITY_EDITOR
            streamListener.CloseStream();
#else
            var filmMetadata = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/");
            filmMetadata.ChildAdded -= OnFilmdAdded;
            filmMetadata.ChildChanged -= OnFilmChanged;
            filmMetadata.ChildRemoved -= OnFilmRemoved;
#endif
            ScenesDataLoadedDone = false;
        }

        void OnTokenUpdated() {
            if (Data.Instance.userData.IsLogged()) {
                CancelInvoke();
                //LoadUserFilmMetadataFromServer();
                LoadAllFilmMetadataFromServer();
        } else
                Invoke("OnTokenUpdated", 0.1f); // the user is set at once after the token: checked again soon
        }

        public void LoadAllFilmMetadataFromServer() {
            if (Data.Instance.userData.IsLogged()) {
                Events.OnLoading(true);
                ScenesManager.Instance.currentFDataID = "";
                userFilmsData = new List<FilmData>();
                filmsData = new List<FilmData>();
                FirebaseStoryMakerDBManager.Instance.LoadAllFilmDataFromServer(filmsData, OnAddAllFilmsData);
            }
        }

        public void LoadUserFilmMetadataFromServer() {
            if (Data.Instance.userData.IsLogged()) {
                ScenesManager.Instance.currentFDataID = "";
                userFilmsData = new List<FilmData>();
                FirebaseStoryMakerDBManager.Instance.LoadUserFilmDataFromServer(userFilmsData, OnAddFilmDataFromServer);
            }
            //SortUserFilmsDataByLikes();
        }        

        int lynaLikeCount = 0;
        int pageLimitFactor = 1;

        public void UpdateCurrentName(string name) {
            currentFilmData.name = name;
            ScenesManager.Instance.currentFilmData = currentFilmData;
        }

        public void RemoveFD(string id) {
            userFilmsData.RemoveAll(x => x.id == id);
            filmsData.RemoveAll(x => x.id == id);
        }

        public void OnAddAllFilmsData(List<FilmData> filmsData, Dictionary<string, ServerFilmData> sfds) {
            OnAddFilmDataFromServer(filmsData, sfds);

            foreach (var film in filmsData) {
                if (film.timestamp == null || film.timestamp == "")
                    film.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");
            }

            userFilmsData.AddRange(filmsData.FindAll(x => x.userID == Data.Instance.userData.userDataInDatabase.uid));            

            initTimeStamp = DateTime.UtcNow.ToString("o");

#if UNITY_WEBGL && !UNITY_EDITOR
            //Debug.Log("# AKA " + gameObject.name);
            streamListener = gameObject.AddComponent<StreamListener>();
            streamListener.OnDataReceived += (id, data, isPatch) => {
                //Debug.Log($"OnDataReceived  id: {id}, data: {data} isPatch:{isPatch}");
                FilmData cmd = filmsData.Find(x => x.id == id);
                if (cmd != null) {
                    // Updated in place: the list (and whoever holds it) keeps the same object
                    if (isPatch)
                        StreamPatch.ApplyTo(cmd, data);
                    else
                        StreamPatch.Replace(cmd, data, typeof(ServerFilmData));

                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.stories.ToString(), cmd.id, (tex) => {
                        cmd.thumb = tex;
                        Events.OnFilmMetadataUpdated(cmd);
                    }, userId: cmd.userID);

                    filmsData = filmsData.OrderByDescending(x => x.timestamp).ToList();
                    userFilmsData = userFilmsData.OrderByDescending(x => x.timestamp).ToList();

                    Data.Instance.cacheData.RemoveFilmCache(cmd.id);
                    
                } else {
                    // Some fields of an item that is not in the list: they are not a whole item
                    if (isPatch)
                        return;
                    cmd = Newtonsoft.Json.JsonConvert.DeserializeObject<FilmData>(data);
                    cmd.id = id;

                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.stories.ToString(), cmd.id, (tex) => {
                        cmd.thumb = tex;
                        Events.OnFilmMetadataAdded(cmd);
                    }, userId: cmd.userID);
                    filmsData.Insert(0, cmd);

                    if (cmd.userID == Data.Instance.userData.userDataInDatabase.uid)
                        userFilmsData.Insert(0, cmd);                    
                }
            };
            streamListener.OnRemoved += (id) => {
                FilmData cmd = filmsData.Find(x => x.id == id);
                if (cmd != null) {
                    filmsData.Remove(cmd);
                    userFilmsData.Remove(cmd);
                    Data.Instance.cacheData.RemoveFilmCache(cmd.id);
                    Events.OnFilmMetadataRemoved(cmd.id);
                }
            };

            streamListener.Init("/metadata/stories.json");
#else
            var filmMetadata = FirebaseDatabase.DefaultInstance.GetReference("metadata/stories/");
            filmMetadata.ChildAdded += OnFilmdAdded;
            filmMetadata.ChildChanged += OnFilmChanged;
            filmMetadata.ChildRemoved += OnFilmRemoved;
#endif
        }

        public void OnAddFilmDataFromServer(List<FilmData> filmsData, Dictionary<string, ServerFilmData> sfds) {
            if (sfds == null) return;

            //int count = 0;
            foreach (KeyValuePair<string, ServerFilmData> e in sfds.OrderByDescending(x => x.Value.likes).ToList()) {
                if (filmsData.Find(x => x.id == e.Key) == null) {
                    FilmData fd = new FilmData();
                    fd.id = e.Key;
                    fd.framecount = -1;
                    fd.likes = e.Value.likes;
                    fd.name = e.Value.name;
                    fd.userID = e.Value.userID;
                    fd.speed = e.Value.speed;
                    fd.isPublic = e.Value.isPublic;
                    fd.tags = e.Value.tags;
                    fd.creators = e.Value.creators;
                    if (e.Value.timestamp == null || e.Value.timestamp == "")
                        fd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");
                    else
                        fd.timestamp = e.Value.timestamp;

                    /*FirebaseStoryMakerDBManager.Instance.DownloadTexture((tex) => {
                        fd.thumb = tex;
                        count++;
                        Debug.Log("% " + count + " >= " + sfds.Count);
                        if (count >= sfds.Count)
                            Events.OnAllFilmMetadataLoadDone();
                    }, "stories", fd.id, fd.userID);*/

                    /*FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.stories.ToString(), fd.id, (tex) => {
                        fd.thumb = tex;
                        count++;
                        if(count>= sfds.Count)
                            Events.OnAllFilmMetadataLoadDone();
                    }, fd.userID);*/

                    //fd.thumb = new Texture2D(1, 1);
                    //fd.thumb.LoadImage(System.Convert.FromBase64String(e.Value.thumb));

                    /*if (count == 0) {
                        Debug.Log("% UploadTexture");
                        await FirebaseStoryMakerDBManager.Instance.UploadTexture(fd.thumb, "stories", fd.id, fd.userID);
                    }*/
                    filmsData.Add(fd);
                }
            }
            ScenesDataLoadedDone = true;
            Events.OnAllFilmMetadataLoadDone();
            //Events.OnUpdateFilmIcon();

        }

        public void OnAddFilmDataFromServer(Dictionary<string, ServerFilmData> usfds, int pageId) {
            if (usfds != null) {
                if (pageId == 0)
                    filmsData = new List<FilmData>();
                Debug.Log("Load Theme Film Data from Server");
                foreach (KeyValuePair<string, ServerFilmData> e in usfds) {
                    FilmData fd = new FilmData();
                    fd.id = e.Key;
                    fd.framecount = -1;
                    fd.likes = e.Value.likes;
                    fd.name = e.Value.name;
                    fd.userID = e.Value.userID;
                    fd.speed = e.Value.speed;
                    fd.creators = e.Value.creators;
                    fd.thumb = new Texture2D(1, 1);
                    //fd.thumb.LoadImage(System.Convert.FromBase64String(e.Value.thumb));
                    filmsData.Add(fd);
                }
                SortThemeFilmsDataByLikes(true);
                //Data.Instance.cache.AddToThemeFilmsDataToCache(Data.Instance.themesManager.selectedTheme.id, filmsData, showType, pageId);
                //Events.OnUpdateFilmIcon();
            }
            
        }

        void OnFilmdAdded(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }
            

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {

                ServerFilmData sfd = JsonUtility.FromJson<ServerFilmData>(snapshot.GetRawJsonValue());
                if (sfd.timestamp == null || sfd.timestamp == "" || String.Compare(sfd.timestamp,initTimeStamp)<0)
                    return;

                Debug.Log("% OnFilmdAdded: "+sfd.timestamp + " > " + initTimeStamp);
                FilmData fd = filmsData.Find(x => x.id == snapshot.Key);
                if (fd != null) {
                    SetFilmChanged(fd, sfd);
                } else {
                    fd = new FilmData();
                    fd.id = snapshot.Key;

                    fd.framecount = -1;
                    fd.likes = sfd.likes;
                    fd.name = sfd.name;
                    fd.userID = sfd.userID;
                    fd.speed = sfd.speed;
                    fd.isPublic = sfd.isPublic;
                    fd.tags = sfd.tags;
                    fd.creators = sfd.creators;
                    if (sfd.timestamp == null || sfd.timestamp == "")
                        fd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");
                    else
                        fd.timestamp = sfd.timestamp;

                    FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.stories.ToString(), fd.id, (tex) => {
                        fd.thumb = tex;
                        Events.OnFilmMetadataAdded(fd);
                    }, userId: fd.userID);
                    filmsData.Insert(0, fd);

                    if (sfd.userID == Data.Instance.userData.userDataInDatabase.uid)
                        userFilmsData.Insert(0, fd);

                    
                }
            }                
        }

        void OnFilmChanged(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }

            Debug.Log("% OnFilmChanged: " + args.Snapshot.GetRawJsonValue());

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {
                ServerFilmData sfd = JsonUtility.FromJson<ServerFilmData>(snapshot.GetRawJsonValue());                
                FilmData fd = filmsData.Find(x => x.id == snapshot.Key);
                if (fd == null) {
                    return;
                }

                SetFilmChanged(fd, sfd);
                /*if (sfd.userID == Data.Instance.userData.userDataInDatabase.uid)
                    userFilmsData.Insert(0, fd);*/
            }
        }

        void SetFilmChanged(FilmData fd, ServerFilmData sfd) {
            fd.name = sfd.name;
            fd.speed = sfd.speed;
            fd.isPublic = sfd.isPublic;
            fd.likes = sfd.likes;
            fd.tags = sfd.tags;
            fd.creators = sfd.creators;
            if (sfd.timestamp == null || sfd.timestamp == "")
                fd.timestamp = DateTime.MinValue.ToUniversalTime().ToString("o");
            else
                fd.timestamp = sfd.timestamp;

            FirebaseStoryMakerDBManager.Instance.DownloadTexture(MetadataTypes.stories.ToString(), fd.id, (tex) => {
                fd.thumb = tex;
                Events.OnFilmMetadataUpdated(fd);
            }, userId: fd.userID);
            
            filmsData = filmsData.OrderByDescending(x => x.likes).ToList();
            userFilmsData = userFilmsData.OrderByDescending(x => x.timestamp).ToList();

            Data.Instance.cacheData.RemoveFilmCache(fd.id);
        }

        void OnFilmRemoved(object sender, ChildChangedEventArgs args) {
            if (args.DatabaseError != null) {
                Debug.LogError(args.DatabaseError.Message);
                return;
            }

            Debug.Log("% OnFilmRemoved: " + args.Snapshot.GetRawJsonValue());

            DataSnapshot snapshot = args.Snapshot;
            if (snapshot.Exists) {
                FilmData fd = filmsData.Find(x => x.id == snapshot.Key);
                if (fd != null) {
                    filmsData.Remove(fd);
                    userFilmsData.Remove(fd);
                    Data.Instance.cacheData.RemoveFilmCache(fd.id);
                    Events.OnFilmMetadataRemoved(fd.id);
                }
            }
            Events.OnLoading(false);
        }

        public void SortThemeFilmsDataByLikes(bool moreLikes) {
            if (moreLikes)
                filmsData = filmsData.OrderByDescending(x => x.likes).ToList();
            else
                filmsData = filmsData.OrderBy(x => x.likes).ToList();
        }

        public void SortUserFilmsDataByLikes() {
            userFilmsData = userFilmsData.OrderByDescending(x => x.likes).ToList();
        }

        public void OnFilmDataFromServerCompleted() {
            ScenesManager.Instance.currentFDataID = "";
        }



        bool FilmExists() {
            bool exists = false;
            foreach (FilmData filmData in userFilmsData) {
                if (ScenesManager.Instance.currentFDataID == filmData.id)
                    exists = true;
            }
            return exists;
        }
        System.Action<bool, string> OnSaveDone;
        public void SaveFilm(System.Action<bool, string> OnSaveDone) {
            this.OnSaveDone = OnSaveDone;
            Debug.Log("# SaveFilm");
            //Data.Instance.firebaseAuthManager.SaveFilmToServer(ScenesManager.Instance.currentFDataID, scenes);
            if (Data.Instance.userData.IsLogged()) {
                if (!FilmExists()) {
                    //Debug.Log(ScenesManager.Instance.GetSerialized());
                    FirebaseStoryMakerDBManager.Instance.SaveFilmToServer(ScenesManager.Instance.GetSerialized(), OnFilmSavedToServer);
                } else
                    FirebaseStoryMakerDBManager.Instance.UpdateFilmToServer(ScenesManager.Instance.currentFDataID, ScenesManager.Instance.GetSerialized(), OnFilmSavedToServer);
            }
        }

        void OnFilmSavedToServer(bool succes, string id) {
            Debug.Log("& OnFilmSavedToServer");
            ScenesManager.Instance.currentFDataID = id;

            if (succes)
                SaveStoryAssets(id);

            if(Data.Instance.gamesManager.IsEditing())
            {
                Data.Instance.scenesData.currentFilmData.tags.Add("games");
                Data.Instance.gamesManager.AddStoryToGameEntry(id);
            }

            Data.Instance.cacheData.AddToFilmCache(ScenesManager.Instance.currentFDataID, ScenesManager.Instance.Scenes);
            SaveTexture();
            
            if(OnSaveDone != null)
                OnSaveDone(succes, id);
        }

        void SaveTexture() {
            Debug.Log("& SaveTexture");
            FilmData fd = userFilmsData.Find(x => x.id == ScenesManager.Instance.currentFDataID);
            if (fd == null) {
                fd = new FilmData();
                fd.id = ScenesManager.Instance.currentFDataID;
                fd.framecount = ScenesManager.Instance.Scenes.Count;
                fd.thumb = currentFilmData.thumb;
                fd.name = currentFilmData.name;
                fd.speed = currentFilmData.speed;
                fd.timestamp = currentFilmData.timestamp;
                fd.userID = currentFilmData.userID;
                // A new story: the creators of the one it comes from, if any (StoryEditorScreen.Save), plus the user
                fd.creators = WorkCreators.ModifiedBy(currentFilmData.creators, Data.Instance.userData.userDataInDatabase.uid);
                userFilmsData.Add(fd);
                Events.OnFilmMetadataAdded(fd);
            } else {
                fd.framecount = ScenesManager.Instance.Scenes.Count;
                fd.thumb = currentFilmData.thumb;
                fd.name = currentFilmData.name;
                fd.speed = currentFilmData.speed;
                fd.timestamp = currentFilmData.timestamp;
                fd.creators = WorkCreators.ModifiedBy(fd.creators, Data.Instance.userData.userDataInDatabase.uid, fd.userID);
            }

            userFilmsData = userFilmsData.OrderByDescending(x => x.timestamp).ToList();

            currentFilmData = fd;

            ScenesManager.Instance.currentFilmData = currentFilmData;

            // Made from the minigame editor: only the stories with this tag are offered there
            if (MiniGames.Editing.MiniGameCreation.IsCreating(MiniGames.Editing.MiniGameOptionKind.Story)) {
                fd.AddTag(MiniGames.Editing.MiniGameCreation.TagId);
                MiniGames.Editing.MiniGameCreation.OnCreated(fd.id);
            }

            if (Data.Instance.userData.IsLogged()) {
                FilmData tfd = filmsData.Find(x => x.id == fd.id);
                if (tfd == null)
                    filmsData.Add(fd);
                else
                    tfd = fd;

                SaveMetadata(fd);

                FirebaseStoryMakerDBManager.Instance.UploadTexture(fd.thumb, MetadataTypes.stories.ToString(), fd.id, fd.userID);

                filmsData = filmsData.OrderByDescending(x => x.likes).ToList();

                if (FirebaseAuthManager.Instance.IsAnonymousUser()) {
                    Events.ShowRegisterPopup();
                }
            }
            //Events.OnUpdateFilmIcon();

            AudioManager.Instance.musicManager.Play("work");
            Events.OnPopupTopSignalText("Historia salvada");
        }

        void SaveMetadata(FilmData fd, System.Action<bool, string> OnDone = null) {
            ServerFilmData sfd = new ServerFilmData();
            sfd.name = fd.name;
            sfd.speed = fd.speed;
            sfd.userID = Data.Instance.userData.userDataInDatabase.uid;
            sfd.isPublic = fd.isPublic;
            sfd.timestamp = fd.timestamp;
            if(fd.tags!=null)
                sfd.tags = fd.tags;
            sfd.creators = fd.creators;
            FirebaseStoryMakerDBManager.Instance.UpdateFilmDataToServer(fd.id, sfd, OnDone);
        }
    
        public void SaveInfo(string id, bool isPublic, List<string> selectedTagsID, System.Action<bool, string> OnDone) {
            FilmData md = filmsData.Find(x => x.id == id);
            md.isPublic = isPublic;
            if (selectedTagsID.Count > 0) {
                md.tags = new List<string>();
                foreach (string t in selectedTagsID) {
                    md.AddTag(t);
                    print("AddTag " + t);
                }
            }
            SaveMetadata(md, OnDone);
        }

        // Copies of the works of the story being edited, as it was loaded (StoryAssetsData). When it is saved,
        // the works that are no longer loaded (ex: deleted by their author) keep these copies
        StoryAssetsData loadedStoryAssets;
        string loadedStoryAssetsId;

        void LoadStoryAssets(FilmData fd) {
            loadedStoryAssets = null;
            loadedStoryAssetsId = fd.id;
            string userId = string.IsNullOrEmpty(fd.userID) ? Data.Instance.userData.userDataInDatabase.uid : fd.userID;
            FirebaseStoryMakerDBManager.Instance.LoadStoryAssetsFromServer(userId, fd.id, assets => {
                // Another story may have been opened meanwhile
                if (loadedStoryAssetsId == fd.id)
                    loadedStoryAssets = assets;
            });
        }

        // After saving the story: its copies are saved with what it shows now. Build copies only works that are loaded,
        // so first the ones that are not (ex: the objects inside a background, loaded only when it is drawn) are
        // loaded, like MiniGamesData.Save does
        void SaveStoryAssets(string filmId) {
            List<SceneData> scenes = ScenesManager.Instance.Scenes;
            StoryAssetsData previous = loadedStoryAssets;
            HashSet<string> characterIds = new HashSet<string>();
            HashSet<string> objectIds = new HashSet<string>();
            StoryAssets.CollectIds(scenes, characterIds, objectIds);

            // Saved once: when everything is loaded, or after StoryAssetsWaitSeconds with what could be loaded (a load
            // that never answers must not leave the story with the copies of what it showed before)
            bool saved = false;
            Coroutine timeout = null;
            // A pending write until it is sent: the web editor must not close meanwhile
            FirebaseRestHttp.BeginWrite();
            void Save(bool timedOut) {
                if (saved) return;
                saved = true;
                if (timedOut)
                    Debug.LogWarning("# SaveStoryAssets " + filmId + ": not everything loaded in " + StoryAssetsWaitSeconds + "s, saving what is loaded");
                else if (timeout != null)
                    StopCoroutine(timeout);
                try {
                    SaveStoryAssets(filmId, scenes, previous);
                } catch (Exception e) {
                    Debug.LogError("# SaveStoryAssets " + filmId + " failed: " + e);
                } finally {
                    FirebaseRestHttp.EndWrite();
                }
            }
            timeout = StartCoroutine(SaveStoryAssetsAfterTimeout(() => Save(true)));
            StoryAssets.LoadMissing(characterIds, objectIds, previous, () => Save(false));
        }

        const float StoryAssetsWaitSeconds = 10;

        System.Collections.IEnumerator SaveStoryAssetsAfterTimeout(Action save) {
            yield return new WaitForSeconds(StoryAssetsWaitSeconds);
            save();
        }

        void SaveStoryAssets(string filmId, List<SceneData> scenes, StoryAssetsData previous) {
            StoryAssetsData assets = StoryAssets.Build(scenes, previous);
            foreach (string id in StoryAssets.Missing(scenes, assets))
                Debug.LogWarning("# Story " + filmId + " has no copy of " + id);
            Debug.Log("# SaveStoryAssets " + filmId + ": " + StoryAssets.Describe(assets));
            FirebaseStoryMakerDBManager.Instance.SaveStoryAssetsToServer(filmId, assets);
            // Another story may have been opened while loading
            if (ScenesManager.Instance.currentFDataID == filmId) {
                loadedStoryAssets = assets;
                loadedStoryAssetsId = filmId;
            }
        }

        public void LoadFilm(string _id) {
                print("LoadFilm _id:" + _id + " loadedDone: " + loadedDone);
            loadedDone = false;
            IsNewStory = false;
            currentFilmData = filmsData.Find(x => x.id == _id);
            ScenesManager.Instance.currentFilmData = currentFilmData;
            if (currentFilmData != null) {
                LoadStoryAssets(currentFilmData);
                ScenesManager.Instance.currentFDataID = currentFilmData.id;
                ScenesManager.Instance.Scenes = new List<SceneData>();
                //Data.Instance.firebaseAuthManager.LoadFilmFromServer(ScenesManager.Instance.currentFDataID, 0);
                if (Data.Instance.cacheData.filmsCache.ContainsKey(ScenesManager.Instance.currentFDataID)) {
                    Debug.Log("Load From Cache");
                    ScenesManager.Instance.Scenes = Data.Instance.cacheData.GetCacheFilmData(ScenesManager.Instance.currentFDataID);
                    LoadSucces();
                } else
                    FirebaseStoryMakerDBManager.Instance.LoadFilmFromServer(currentFilmData, OnFilmLoadedFromServer);
            } else
                Debug.LogError("Cant find film Id "+_id);
        }

        public void LoadUserFilm(string _id) {
            print("____________LoadUserFilm" + loadedDone);
            loadedDone = false;
            IsNewStory = false;
            currentFilmData = userFilmsData.Find(x => x.id == _id);
            ScenesManager.Instance.currentFilmData = currentFilmData;
            if (currentFilmData != null) {
                LoadStoryAssets(currentFilmData);
                ScenesManager.Instance.currentFDataID = currentFilmData.id;
                ScenesManager.Instance.Scenes = new List<SceneData>();

                if (Data.Instance.userData.IsLogged()) {
                    //Data.Instance.firebaseAuthManager.LoadFilmFromServer(ScenesManager.Instance.currentFDataID, 0);
                    if (Data.Instance.cacheData.filmsCache.ContainsKey(ScenesManager.Instance.currentFDataID)) {
                        Debug.Log("Load From Cache");
                        ScenesManager.Instance.Scenes = Data.Instance.cacheData.GetCacheFilmData(ScenesManager.Instance.currentFDataID);
                        LoadSucces();
                    } else
                        FirebaseStoryMakerDBManager.Instance.LoadFilmFromServer(currentFilmData, OnFilmLoadedFromServer);
                } else {
                    Debug.Log("User not logged");
                }
            }
        }        

        void LoadSucces() {
            //Debug.Log("____________LoadSucces");
            if(ScenesManager.Instance.currentFilmData.userID != Data.Instance.userData.userDataInDatabase.uid) {
                GetAllFilmElements();
                return;
            }
            InitLoadedFilm();
        }

        void OnFilmLoadedFromServer(bool succes, List<SceneData> sds) {
            if (succes) {
                Debug.Log("& OnFilmLoadedFromServer "+ sds.Count);
                //ScenesManager.Instance.Scenes = sds.OfType<SceneData>().ToList();
                ScenesManager.Instance.Scenes = sds;
                Data.Instance.cacheData.AddToFilmCache(ScenesManager.Instance.currentFDataID, ScenesManager.Instance.Scenes);
                LoadSucces();
            }
        }


        public void InitLoadedFilm() {
            IsNewStory = false;
            if (ScenesManager.Instance.Scenes.Count > 0 && ScenesManager.Instance.Scenes.Count >= currentFilmData.framecount) {
                ScenesManager.Instance.currentSceneId = 1;
                ScenesManager.Instance.AddAllObjectsToScene();
                //Invoke(nameof(StoryMakerEvents.OnLoadFilm),Time.deltaTime);
                StoryMakerEvents.OnLoadFilm();
                loadedDone = true;
            } else {
                Invoke("InitLoadedFilm", 1);
            }
        }

        List<(string id, SceneElementType type)> elementsIds;
        void GetAllFilmElements() {
            elementsIds = new List<(string, SceneElementType)>();
            foreach (SceneData sdf in ScenesManager.Instance.Scenes) {
                elementsIds.AddRange(sdf.GetScenesElements().Where(p => p.type == SceneElementType.AVATAR || p.type == SceneElementType.PROP)
                    .Select(p => (p.data.id, p.type)).Distinct().ToList().Except(elementsIds));
                if (sdf.bgID!="" && !elementsIds.Contains((sdf.bgID, SceneElementType.PROP)))
                    elementsIds.Add((sdf.bgID, SceneElementType.PROP));
            }

            Debug.Log("& Count: "+elementsIds.Count);
            for(int i = elementsIds.Count-1; i > -1 ; i--) {            
                Debug.Log("& " + elementsIds[i].id + " "+ elementsIds[i].type);
                if (elementsIds[i].type == SceneElementType.AVATAR) {
                    Data.Instance.charactersData.LoadOthersCharacter(elementsIds[i].id, (sOPart) => {
                        if (sOPart == null) {
                            elementsIds.Remove(elementsIds[i]);
                            CheckAllElementsDone();
                        }
                        OnGetAllElements(sOPart);
                    });
                } else if (elementsIds[i].type == SceneElementType.PROP) {
                    Data.Instance.sObjectsData.LoadOthersObject(elementsIds[i].id, (sOPart) => {
                        if (sOPart == null) {
                            elementsIds.Remove(elementsIds[i]);
                            CheckAllElementsDone();
                        }
                        OnGetAllElements(sOPart);
                    });
                }
            }
        }

        void OnGetAllElements(BoardData.SOPartData sOPart) {
            if(sOPart==null)
                return;
            Debug.Log("& ElementsCount: " + elementsIds.Count + " Part: "+ sOPart +" ID: "+sOPart.id);
            SceneElementType type = SceneElementType.AVATAR;
            if (sOPart is BoardData.SObjectData)
                type = SceneElementType.PROP;

            if (type == SceneElementType.PROP) {
                SObjectData soD = sOPart as SObjectData;
                if(soD.type == SObjectData.types.background) {
                    DownLoadBGObjects(soD, 0);
                    return;
                }
            }
            elementsIds.Remove((sOPart.id,type));
            CheckAllElementsDone();
        }

        void DownLoadBGObjects(SObjectData bgData, int bgSoIndex) {            
            if (bgSoIndex < bgData.items.Count) {
            //    Debug.Log($"% DownLoadBGObjects {bgData.id} index: {bgSoIndex}");

                if (bgData.items[bgSoIndex].soID==null || bgData.items[bgSoIndex].soID == "") {
                    bgSoIndex++;
                    DownLoadBGObjects(bgData, bgSoIndex);
                    return;
                }

                Data.Instance.sObjectsData.LoadOthersObject(bgData.items[bgSoIndex].soID, (sOPart) => {
                //    Debug.Log($"% BG so downloaded  {sOPart.id} index: {bgSoIndex}");
                    bgSoIndex++;
                    DownLoadBGObjects(bgData, bgSoIndex);
                });
            } else {
                elementsIds.Remove((bgData.id, SceneElementType.PROP));
                CheckAllElementsDone();
                bgData = null;
                bgSoIndex = 0;
            }
        }

        void CheckAllElementsDone() {
            if (elementsIds.Count <= 0)
                InitLoadedFilm();
        }

        public FilmData GetMeta(string id) {
            return filmsData.Find(x => x.id == id);
        }

        public void ResetCurrentFilmData() {
            currentFilmData = new FilmData();
            ScenesManager.Instance.currentFilmData = currentFilmData;
            currentFilmData.tags = new List<string>();
            currentFilmData.tags.Add("games");
        }

    }           
}
