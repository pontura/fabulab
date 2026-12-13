using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.Auth;

namespace UI.MainApp.Home.User
{
    // A scrollable list of works. The thumbnails are loaded by the buttons themselves (ItemSelectorBtn.SetThumb,
    // through ThumbnailService): this list only tells each button how near it is to the visible area, measured
    // with the real rects of the buttons against the viewport (so grids, titles, the "+" button, horizontal or
    // inverted lists need nothing special).
    public class ThumbsScreen : MonoBehaviour
    {
        public GameButton gameButton;
        public TitleLine titleLine;

        [SerializeField] protected ItemSelectorBtn workBtn_prefab;
        [SerializeField] protected Transform worksContainer;
        [SerializeField] protected ScrollRect scrollRect;

        // How much of the list is preloaded around the visible area, in viewport sizes
        [SerializeField] protected float prefetchViewports = 1f;

        protected bool firstLoadDone;
        public bool isActive;

        const float PeriodicRefresh = 0.3f;

        readonly List<ItemSelectorBtn> buttons = new List<ItemSelectorBtn>();
        readonly Vector3[] corners = new Vector3[4];
        bool buttonsDirty = true;
        int refreshUntilFrame = -1;
        float nextRefresh;
        int lastChildCount = -1;
        bool scrollListened;

        protected virtual void Start() {
            FirebaseAuthManager.Instance.OnSignedOut += OnSignedOut;
            ListenScroll();
        }

        protected virtual void OnDestroy() {
            if (FirebaseAuthManager.Instance != null)
                FirebaseAuthManager.Instance.OnSignedOut -= OnSignedOut;
            if (scrollRect != null)
                scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }

        protected virtual void OnSignedOut() {
            firstLoadDone = false;
        }

        // A hidden list holds no image (they stay a while in the cache of ThumbnailService). When it is shown again
        // the first LateUpdate measures them at once
        protected virtual void OnDisable() {
            SetAllHidden();
            nextRefresh = 0;
            buttonsDirty = true;
        }

        public virtual void Show(bool isOn)
        {
            isActive = isOn;
            gameObject.SetActive(isOn);
            if (isOn && !firstLoadDone) {
                Init();
            }
        }

        protected virtual void Init() {
            if (firstLoadDone)
                return;

            if(Data.Instance.scenesData.filmsData.Count > 0) {
                firstLoadDone = true;

                foreach (Transform child in worksContainer) {
                    if (child.tag != "Persistent")
                        Destroy(child.gameObject);
                }
                LoadNext();
            }
        }

        protected virtual void LoadNext() {
            OnLoadedDone();
        }

        // The buttons are added: the thumbs that are seen are asked for
        protected virtual void OnLoadedDone()
        {
            ListenScroll();
            RefreshThumbs();
            Events.OnLoading(false);
        }

        public virtual void OpenWork(string id) {

        }

        // The buttons changed (added, removed, moved) or the list moved: their visibility is measured again during
        // the next frames (destroyed buttons are gone and the layout is rebuilt by then)
        protected void RefreshThumbs() {
            buttonsDirty = true;
            refreshUntilFrame = Time.frameCount + 2;
        }

        void ListenScroll() {
            if (scrollListened || scrollRect == null)
                return;
            scrollListened = true;
            scrollRect.onValueChanged.AddListener(OnScrollChanged);
        }

        void OnScrollChanged(Vector2 pos) {
            refreshUntilFrame = Mathf.Max(refreshUntilFrame, Time.frameCount);
        }

        protected virtual void LateUpdate() {
            if (worksContainer == null)
                return;
            if (worksContainer.childCount != lastChildCount) {
                lastChildCount = worksContainer.childCount;
                RefreshThumbs();
            }
            float now = Time.unscaledTime;
            // Also from time to time: the layout can move the buttons without telling
            if (Time.frameCount > refreshUntilFrame && now < nextRefresh)
                return;
            nextRefresh = now + PeriodicRefresh;
            UpdateVisibility();
        }

        void CollectButtons() {
            buttonsDirty = false;
            buttons.Clear();
            foreach (Transform child in worksContainer) {
                ItemSelectorBtn btn = child.GetComponent<ItemSelectorBtn>();
                if (btn != null)
                    buttons.Add(btn);
            }
        }

        void UpdateVisibility() {
            if (buttonsDirty)
                CollectButtons();
            if (buttons.Count == 0)
                return;

            RectTransform viewport = GetViewport();
            if (viewport == null) {
                // Without a scroll everything is seen
                foreach (ItemSelectorBtn btn in buttons) {
                    if (btn != null)
                        btn.SetThumbVisibility(ThumbVisibility.Visible);
                }
                return;
            }

            Rect view = WorldRect(viewport);
            Rect near = view;
            near.xMin -= view.width * prefetchViewports;
            near.xMax += view.width * prefetchViewports;
            near.yMin -= view.height * prefetchViewports;
            near.yMax += view.height * prefetchViewports;

            foreach (ItemSelectorBtn btn in buttons) {
                if (btn == null || !btn.HasThumbSource)
                    continue;
                ThumbVisibility v = ThumbVisibility.Hidden;
                if (btn.gameObject.activeInHierarchy) {
                    Rect r = WorldRect((RectTransform)btn.transform);
                    if (r.Overlaps(view))
                        v = ThumbVisibility.Visible;
                    else if (r.Overlaps(near))
                        v = ThumbVisibility.Near;
                }
                btn.SetThumbVisibility(v);
            }
        }

        void SetAllHidden() {
            if (worksContainer == null)
                return;
            foreach (Transform child in worksContainer) {
                ItemSelectorBtn btn = child.GetComponent<ItemSelectorBtn>();
                if (btn != null)
                    btn.SetThumbVisibility(ThumbVisibility.Hidden);
            }
        }

        RectTransform GetViewport() {
            if (scrollRect == null)
                return null;
            return scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
        }

        Rect WorldRect(RectTransform rt) {
            rt.GetWorldCorners(corners);
            float xMin = corners[0].x, xMax = corners[0].x, yMin = corners[0].y, yMax = corners[0].y;
            for (int i = 1; i < 4; i++) {
                xMin = Mathf.Min(xMin, corners[i].x);
                xMax = Mathf.Max(xMax, corners[i].x);
                yMin = Mathf.Min(yMin, corners[i].y);
                yMax = Mathf.Max(yMax, corners[i].y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }
    }

}
