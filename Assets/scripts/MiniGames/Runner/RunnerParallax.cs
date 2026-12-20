using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // Background layer at the top: the objects of the list are repeated in order (A, B, A, B...)
    // and move slower than the game, looping when they leave the view. Always drawn below the background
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
        [Tooltip("Horizontal distance between objects")]
        [SerializeField] float spacing = 5;

        class Item
        {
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
        }

        // Y of the line where every object stands (they are put on it when the game starts)
        public float Y {
            get => y;
            set => y = value;
        }

        public List<string> ObjectIds {
            get => objectIds;
            set => objectIds = value != null ? new List<string>(value) : new List<string>();
        }

        readonly List<Item> items = new List<Item>();
        float halfWidth;

        // backgroundSortingOrder: the one of the background. The objects are always drawn below it (seen through
        // its transparent parts)
        public void Init(MiniGameStage stage, int backgroundSortingOrder)
        {
            int sortingOrder = backgroundSortingOrder - 1;
            items.Clear();
            List<string> ids = objectIds.FindAll(id => !string.IsNullOrEmpty(id));
            if (ids.Count == 0 || spacing <= 0)
                return;

            halfWidth = stage.CameraSize;
            // Enough items to cover the view plus one outside at each side
            int count = Mathf.CeilToInt(stage.CameraSize * 2 / spacing) + 2;
            // Multiple of the ids count, so the order is kept when they loop
            count = Mathf.CeilToInt((float)count / ids.Count) * ids.Count;
            float startX = -halfWidth - spacing * 0.5f;
            for (int i = 0; i < count; i++) {
                string id = ids[i % ids.Count];
                Transform content = stage.SpawnObject(id, Vector3.zero).transform;
                Transform pivot = BottomPivot.Wrap(content, "Parallax_" + id);
                pivot.localPosition = new Vector3(startX + i * spacing, y, 2);
                pivot.localScale = Vector3.one * scale;
                SortingGroup sorting = DepthSortedGroup.AddTo(pivot.gameObject);
                sorting.sortingOrder = sortingOrder;
                items.Add(new Item { transform = pivot, content = content });
            }
        }

        public void Clear()
        {
            items.Clear(); // the stage destroys the GameObjects
        }

        // loopLeft / loopRight: where the loop backgrounds are now (RunnerBackground.LoopLeft / LoopRight). The objects
        // are only shown over them, never over the start nor the end background
        public void Tick(float gameDistance, float loopLeft = float.MinValue, float loopRight = float.MaxValue)
        {
            if (items.Count == 0)
                return;

            float step = gameDistance * speedFactor;
            float loopWidth = items.Count * spacing;
            foreach (Item item in items) {
                if (!item.pivotReady)
                    PrepareItem(item);
                else {
                    // Its items are looked for every frame: the ones of other users load later (until then only
                    // the container is found). Always on the floor
                    item.itemRenderers = BottomPivot.GetRenderers(item.content, itemsOnly: true);
                    BottomPivot.Align(item.transform, item.content, item.itemRenderers, moveChildren: true);
                }
                Vector3 pos = item.transform.localPosition;
                pos.x -= step;
                // When it leaves the view by the left, it goes after the last one (keeps the A, B order)
                if (pos.x < -halfWidth - spacing) {
                    pos.x += loopWidth;
                    item.blocked = false;
                }
                item.transform.localPosition = pos;

                if (item.Left < loopLeft || item.Right > loopRight)
                    item.blocked = true;
                SetVisible(item, !item.blocked);
            }
        }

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
