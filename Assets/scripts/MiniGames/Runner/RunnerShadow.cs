using System;
using UnityEngine;

namespace MiniGames.Runner
{
    // How the shadows look: a rectangle on the floor under each character and object of the lanes (the main one, the
    // obstacles and the grabbables; never the parallax), a bit wider than what it is under
    [Serializable]
    public class RunnerShadowStyle
    {
        [SerializeField] bool show = true;
        [SerializeField] Color color = new Color(0, 0, 0, 0.25f);
        [Tooltip("Width relative to the width of what it is under (1 = the same)")]
        [SerializeField] float widthFactor = 1.15f;
        [Tooltip("Height in world units, at the scale of the bottom lane (the lanes further away make it smaller)")]
        [SerializeField] float height = 0.3f;
        [Tooltip("Vertical offset relative to the floor (the bottom of what it is under), at the scale of the lane")]
        [SerializeField] float offsetY = 0;
        [Tooltip("How fast it follows the width of what it is under (the animations change it every frame)")]
        [SerializeField] float smoothing = 12;

        // Below what stands in its lane (the obstacles are one less than the main one), over the lanes behind
        const int OrderBelow = 5;

        // Null when the shadows are off
        public RunnerShadow Create(MiniGameStage stage, string name)
        {
            if (!show) return null;
            SpriteRenderer sr = stage.CreatePlaceholder(name, color, Vector3.zero, Vector3.zero);
            sr.enabled = false; // until there is something to measure
            return new RunnerShadow(sr, this);
        }

        internal Color Color => color;
        internal float WidthFactor => widthFactor;
        internal float Height => height;
        internal float OffsetY => offsetY;
        internal float Smoothing => smoothing;
        internal static int SortingOrder(int laneSortingOrder) => laneSortingOrder - OrderBelow;
    }

    public class RunnerShadow
    {
        readonly SpriteRenderer sr;
        readonly RunnerShadowStyle style;
        float width;
        float offsetX; // center of what it is under, from the pivot
        bool measured;

        public RunnerShadow(SpriteRenderer sr, RunnerShadowStyle style)
        {
            this.sr = sr;
            this.style = style;
        }

        public void SetActive(bool active)
        {
            if (sr == null) return;
            sr.gameObject.SetActive(active);
            if (!active) measured = false; // measured again when it comes back (it may be another size)
        }

        public void Destroy()
        {
            if (sr != null) UnityEngine.Object.Destroy(sr.gameObject);
        }

        // pivot: on the floor (the bottom of what it is under). renderers: what is measured for its width.
        // laneScale: the depth of its lane. laneSortingOrder: RunnerLanes.GetSortingOrder of its lane
        public void Place(Transform pivot, SpriteRenderer[] renderers, float laneScale, int laneSortingOrder)
        {
            if (sr == null || pivot == null) return;
            if (!Measure(renderers, out float minX, out float maxX)) {
                sr.enabled = false;
                return;
            }
            float targetWidth = (maxX - minX) * style.WidthFactor;
            float targetOffset = (minX + maxX) * 0.5f - pivot.position.x;
            if (!measured) {
                width = targetWidth;
                offsetX = targetOffset;
                measured = true;
            } else {
                float t = 1 - Mathf.Exp(-style.Smoothing * Time.deltaTime);
                width = Mathf.Lerp(width, targetWidth, t);
                offsetX = Mathf.Lerp(offsetX, targetOffset, t);
            }
            Vector3 pos = pivot.position;
            sr.transform.position = new Vector3(pos.x + offsetX, pos.y + style.OffsetY * laneScale, pos.z + 0.01f);
            sr.transform.localScale = new Vector3(width, style.Height * laneScale, 1);
            sr.sortingOrder = RunnerShadowStyle.SortingOrder(laneSortingOrder);
            sr.color = style.Color;
            sr.enabled = true;
        }

        // Left and right of what is drawn now (world X)
        static bool Measure(SpriteRenderer[] renderers, out float minX, out float maxX)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            if (renderers == null) return false;
            foreach (SpriteRenderer r in renderers) {
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r.sprite == null)
                    continue;
                Bounds b = r.bounds;
                minX = Mathf.Min(minX, b.min.x);
                maxX = Mathf.Max(maxX, b.max.x);
            }
            return maxX > minX;
        }
    }
}
