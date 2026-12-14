using UnityEngine;
using UnityEngine.UI;

// How near a thumb is to the visible area of its list
public enum ThumbVisibility { Hidden, Near, Visible }

// Shows the thumbnail of a work in an Image: it asks ThumbnailService for it while the thumb is visible (or near),
// and releases it when it is far. An answer that arrives after the source changed, or after the Image was
// destroyed, is ignored.
public class ThumbBinding
{
    readonly Image image;
    readonly GameObject loading;
    readonly Sprite placeholder;

    string folder, id, timestamp, userId;
    bool hasSource;
    ThumbVisibility visibility = ThumbVisibility.Hidden;
    ThumbnailService.Request request;
    Sprite shown;
    int generation;

    public bool HasSource => hasSource;

    public ThumbBinding(Image image, GameObject loading) {
        this.image = image;
        this.loading = loading;
        placeholder = image != null ? image.sprite : null;
    }

    public void SetSource(string folder, string id, string timestamp, string userId) {
        if (hasSource && this.folder == folder && this.id == id && this.timestamp == timestamp && this.userId == userId) {
            // Same image: shown again (the button could have changed its sprite)
            if (shown != null && image != null)
                image.sprite = shown;
            return;
        }
        Release();
        this.folder = folder;
        this.id = id;
        this.timestamp = timestamp;
        this.userId = userId;
        hasSource = !string.IsNullOrEmpty(folder) && !string.IsNullOrEmpty(id);
        SetLoading(hasSource);
        if (hasSource && visibility != ThumbVisibility.Hidden)
            Ask();
    }

    public void ClearSource() {
        Release();
        hasSource = false;
        SetLoading(false);
    }

    public void SetVisibility(ThumbVisibility v) {
        if (visibility == v)
            return;
        visibility = v;
        if (!hasSource)
            return;
        if (v == ThumbVisibility.Hidden) {
            Release();
            return;
        }
        if (request == null)
            Ask();
        else
            ThumbnailService.Instance.SetPriority(request, Priority());
    }

    // The image is not held anymore (it stays in the service cache for a while)
    public void Release() {
        generation++;
        if (request != null) {
            ThumbnailService.Instance.Release(request);
            request = null;
        }
        if (shown != null) {
            shown = null;
            // Far from the view (or destroyed): its texture can be freed, so it does not show it anymore
            if (image != null)
                image.sprite = placeholder;
            SetLoading(hasSource);
        }
    }

    ThumbnailService.Priority Priority() {
        return visibility == ThumbVisibility.Visible ? ThumbnailService.Priority.Visible : ThumbnailService.Priority.Prefetch;
    }

    void Ask() {
        int gen = ++generation;
        SetLoading(true);
        // It can answer at once (already loaded): request is set after, so the answer checks the generation
        request = ThumbnailService.Instance.Load(folder, id, timestamp, userId, r => OnLoaded(gen, r), Priority());
    }

    void OnLoaded(int gen, ThumbnailService.Request r) {
        if (gen != generation || image == null)
            return;
        Sprite sprite = r.Sprite;
        if (sprite != null) {
            image.sprite = sprite;
            shown = sprite;
        }
        // A failed one keeps the empty thumb: it is asked again when it is shown again
        SetLoading(false);
    }

    void SetLoading(bool on) {
        if (loading != null)
            loading.SetActive(on);
    }
}
