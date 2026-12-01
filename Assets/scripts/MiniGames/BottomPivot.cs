using System.Collections.Generic;
using BoardItems;
using UnityEngine;

namespace MiniGames
{
    // Puts an object inside a parent used as pivot, at the lowest point of what it is made of (its items),
    // so placing the pivot on a line leaves the object standing on it.
    // pivot > offset > content: the correction goes in the offset, never in the content (it may have an animator
    // that moves its own transform)
    public static class BottomPivot
    {
        const string OffsetName = "BottomOffset";

        public static Transform Wrap(Transform content, string name)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(content.parent, false);
            Transform offset = new GameObject(OffsetName).transform;
            offset.SetParent(pivot, false);
            content.SetParent(offset, false);
            content.localPosition = Vector3.zero;
            return pivot;
        }

        // The sprites that are measured: the ones of its items (itemsOnly: objects, what they are made of, never
        // the container nor the dashed line of the object), or all of them (characters: part of their body is not
        // made of items). Empty while nothing is loaded
        public static SpriteRenderer[] GetRenderers(Transform content, bool itemsOnly)
        {
            if (!itemsOnly)
                return content.GetComponentsInChildren<SpriteRenderer>();
            List<SpriteRenderer> list = new List<SpriteRenderer>();
            foreach (ItemInScene item in content.GetComponentsInChildren<ItemInScene>())
                list.AddRange(item.GetComponentsInChildren<SpriteRenderer>());
            // Without items (ex: a placeholder): all its sprites
            return list.Count > 0 ? list.ToArray() : content.GetComponentsInChildren<SpriteRenderer>();
        }

        // Moves the content so the lowest point of those sprites is on the pivot.
        // False when none of them is drawn yet: call it again later
        public static bool Align(Transform pivot, Transform content, SpriteRenderer[] renderers)
        {
            float minY = float.MaxValue;
            bool found = false;
            if (renderers != null)
                foreach (SpriteRenderer sr in renderers) {
                    if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                    minY = Mathf.Min(minY, sr.bounds.min.y);
                    found = true;
                }
            if (!found)
                return false;
            Transform mover = content.parent != null && content.parent != pivot ? content.parent : content;
            // In the space of the pivot: the offset is a direct child of it, without scale
            float bottom = pivot.InverseTransformPoint(new Vector3(pivot.position.x, minY, pivot.position.z)).y;
            if (Mathf.Abs(bottom) < 0.0001f)
                return true;
            Vector3 pos = mover.localPosition;
            pos.y -= bottom;
            mover.localPosition = pos;
            return true;
        }

        public static bool Align(Transform pivot, Transform content, bool itemsOnly = false)
        {
            return Align(pivot, content, GetRenderers(content, itemsOnly));
        }
    }
}
