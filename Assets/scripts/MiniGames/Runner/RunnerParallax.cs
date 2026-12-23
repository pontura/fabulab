using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // Background layer at the top: the objects of the list are repeated in order (A, B, A, B...), one after the
    // other with the same gap between their edges, and move slower than the game, coming back at the right when they
    // leave the view by the left. Always drawn below the background
    [Serializable]
    public class RunnerParallax
    {
        [Tooltip("Ids of the objects that loop in the background")]
        [SerializeField] List<string> objectIds = new List<string>();
        [Tooltip("Speed relative to the game speed (1 = same speed as the obstacles)")]
        [SerializeField] float speedFactor = 0.5f;
        [Tooltip("Y of the line where the objects stand")]
        [SerializeField] float y = 2.5f;
        [SerializeField] float scale = 0.6f;
        [Tooltip("Horizontal distance between the edges of two objects (0 = touching)")]
        [SerializeField] float gap = 2;

        // Width an object is laid out with until it is measured (its items may still be loading), and the least one
        // (so objects with nothing drawn never pile up at the same place)
        const float EstimatedWidth = 2;
        const float MinWidth = 0.3f;
        // Most objects at the same time (in the view and waiting at its sides)
        const int MaxItems = 80;

        class Item
        {
            public string id;
            public Transform transform; // pivot: at the bottom of the object
            public Transform content;
            public bool pivotReady;
            public SpriteRenderer[] renderers; // all of them (turned on and off)
            public SpriteRenderer[] itemRenderers; // the ones of its items (measured)
            public float leftOffset; // from the pivot to the left edge of the object
            public float width;
            // It was not completely over the loop backgrounds: hidden until it loops (so it never appears coming out
            // of the start or of the end background)
            public bool blocked;
            public bool visible = true;

            public float Left => transform.localPosition.x + leftOffset;
            public float Right => Left + width;
            public bool Measured => pivotReady && width > 0;
        }

        // Y of the line where every object stands (they are put on it when the game starts)
        public float Y {
            get => y;
            set => y = value;
        }

        // Horizontal distance between the edges of two objects (0 = touching)
        public float Gap {
            get => gap;
            set => gap = Mathf.Max(0, value);
        }

        public List<string> ObjectIds {
            get => objectIds;
            set => objectIds = value != null ? new List<string>(value) : new List<string>();
        }

        // The ones in line, from left to right
        readonly List<Item> items = new List<Item>();
        // The ones that left the view by the left, hidden until their id is the next one again
        readonly List<Item> pool = new List<Item>();
        readonly List<string> ids = new List<string>();
        MiniGameStage stage;
        int sortingOrder;
        int nextId; // index in ids of the next object to put at the right
        float headLeft; // left edge of the first one in line
        float halfWidth;

        // backgroundSortingOrder: the one of the background. The objects are always drawn below it (seen through
        // its transparent parts)
        public void Init(MiniGameStage stage, int backgroundSortingOrder)
        {
            this.stage = stage;
            sortingOrder = backgroundSortingOrder - 1;
            items.Clear();
            pool.Clear();
            ids.Clear();
            ids.AddRange(objectIds.FindAll(id => !string.IsNullOrEmpty(id)));
            nextId = 0;
            halfWidth = stage.CameraSize;
            headLeft = -halfWidth;
            if (ids.Count > 0)
                FillRight();
        }

        public void Clear()
        {
            items.Clear(); // the stage destroys the GameObjects
            pool.Clear();
            ids.Clear();
            stage = null;
        }

        // loopLeft / loopRight: where the loop backgrounds are now (RunnerBackground.LoopLeft / LoopRight). The objects
        // are only shown over them, never over the start nor the end background
        public void Tick(float gameDistance, float loopLeft = float.MinValue, float loopRight = float.MaxValue)
        {
            if (items.Count == 0)
                return;

            foreach (Item item in items) {
                if (!item.pivotReady)
                    PrepareItem(item);
                else {
                    // Its items are looked for every frame: the ones of other users load later (until then only
                    // the container is found). Always on the floor
                    item.itemRenderers = BottomPivot.GetRenderers(item.content, itemsOnly: true);
                    BottomPivot.Align(item.transform, item.content, item.itemRenderers, moveChildren: true);
                }
            }

            headLeft -= gameDistance * speedFactor;
            // The first one left the view by the left: it waits in the pool until its id comes again at the right
            while (items.Count > 1 && headLeft + LayoutWidth(items[0]) < -halfWidth) {
                Item gone = items[0];
                items.RemoveAt(0);
                headLeft += LayoutWidth(gone) + gap;
                SetVisible(gone, false);
                pool.Add(gone);
            }
            FillRight();

            // In line, each one at gap from the right edge of the one before
            float x = headLeft;
            foreach (Item item in items) {
                Vector3 pos = item.transform.localPosition;
                pos.x = x - item.leftOffset;
                item.transform.localPosition = pos;
                x += LayoutWidth(item) + gap;

                if (item.Left < loopLeft || item.Right > loopRight)
                    item.blocked = true;
                SetVisible(item, !item.blocked);
            }
        }

        // Adds objects at the right (in the order of the list) until the line goes past the view
        void FillRight()
        {
            if (stage == null || ids.Count == 0)
                return;
            float right = headLeft;
            foreach (Item item in items)
                right += LayoutWidth(item) + gap;
            while (right < halfWidth + EstimatedWidth && items.Count < MaxItems) {
                Item item = TakeItem(ids[nextId]);
                nextId = (nextId + 1) % ids.Count;
                item.transform.localPosition = new Vector3(right - item.leftOffset, y, 2);
                items.Add(item);
                right += LayoutWidth(item) + gap;
            }
        }

        // One from the pool with that id, or a new one. It starts unblocked: it comes in by the right
        Item TakeItem(string id)
        {
            int index = pool.FindIndex(i => i.id == id);
            if (index >= 0) {
                Item item = pool[index];
                pool.RemoveAt(index);
                item.blocked = false;
                return item;
            }
            Transform content = stage.SpawnObject(id, Vector3.zero).transform;
            Transform pivot = BottomPivot.Wrap(content, "Parallax_" + id);
            pivot.localPosition = new Vector3(0, y, 2);
            pivot.localScale = Vector3.one * scale;
            SortingGroup sorting = DepthSortedGroup.AddTo(pivot.gameObject);
            sorting.sortingOrder = sortingOrder;
            return new Item { id = id, transform = pivot, content = content };
        }

        static float LayoutWidth(Item item) => item.Measured ? Mathf.Max(MinWidth, item.width) : EstimatedWidth;

        // Runs from the first frame (so the bounds include the pose of its animator) until it has something drawn
        // (its items may still be loading)
        static void PrepareItem(Item item)
        {
            // Its items have not loaded yet: measuring now would take the container
            if (item.content.GetComponentInChildren<BoardItems.ItemInScene>() == null)
                return;
            item.renderers = item.content.GetComponentsInChildren<SpriteRenderer>(true);
            // Measured with its items only: never the container nor the dashed line of the object
            item.itemRenderers = BottomPivot.GetRenderers(item.content, itemsOnly: true);
            item.pivotReady = BottomPivot.Align(item.transform, item.content, item.itemRenderers, moveChildren: true);
            if (!item.pivotReady)
                return;
            bool found = false;
            Bounds bounds = default;
            foreach (SpriteRenderer sr in item.itemRenderers) {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                if (!found) {
                    bounds = sr.bounds;
                    found = true;
                } else
                    bounds.Encapsulate(sr.bounds);
            }
            item.leftOffset = found ? bounds.min.x - item.transform.position.x : 0;
            item.width = found ? bounds.size.x : 0;
        }

        // Turns its renderers on and off (not the GameObject: that would restart its animation)
        static void SetVisible(Item item, bool visible)
        {
            if (item.visible == visible || item.renderers == null) return;
            item.visible = visible;
            foreach (SpriteRenderer sr in item.renderers)
                if (sr != null) sr.forceRenderingOff = !visible;
        }
    }
}
