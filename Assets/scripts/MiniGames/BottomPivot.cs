using System.Collections.Generic;
using BoardItems;
using UnityEngine;

namespace MiniGames
{
    // Puts an object inside a parent used as pivot, at the lowest point of what it is made of (its items),
    // so placing the pivot on a line leaves the object standing on it
    public static class BottomPivot
    {
        public static Transform Wrap(Transform content, string name)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(content.parent, false);
            content.SetParent(pivot, false);
            content.localPosition = Vector3.zero;
            return pivot;
        }

        // Moves the content so its lowest point is on the pivot. Call it once the object shows its
        // final pose (ex: one frame after activating it, so the animator has been applied).
        // False when there is nothing drawn yet (ex: its items are still loading): call it again later.
        // itemsOnly: measures only its items (objects: what they are made of), not other sprites they may have.
        // Not for the characters: part of their body is not made of items
        public static bool Align(Transform pivot, Transform content, bool itemsOnly = false)
        {
            if (!GetLowestY(content, itemsOnly, out float minY))
                return false;
            float bottom = pivot.InverseTransformPoint(new Vector3(pivot.position.x, minY, pivot.position.z)).y;
            Vector3 pos = content.localPosition;
            pos.y -= bottom;
            content.localPosition = pos;
            return true;
        }

        // The lowest point in Y (world) of its sprites, or (itemsOnly) of the ones of its items. Without items
        // (ex: a placeholder), the one of all its sprites
        static bool GetLowestY(Transform content, bool itemsOnly, out float minY)
        {
            minY = float.MaxValue;
            bool found = false;
            ItemInScene[] items = itemsOnly ? content.GetComponentsInChildren<ItemInScene>() : new ItemInScene[0];
            IEnumerable<SpriteRenderer> renderers = items.Length > 0
                ? ItemRenderers(items)
                : content.GetComponentsInChildren<SpriteRenderer>();
            foreach (SpriteRenderer sr in renderers) {
                if (!sr.enabled || sr.sprite == null) continue;
                minY = Mathf.Min(minY, sr.bounds.min.y);
                found = true;
            }
            return found;
        }

        static IEnumerable<SpriteRenderer> ItemRenderers(ItemInScene[] items)
        {
            foreach (ItemInScene item in items)
                foreach (SpriteRenderer sr in item.GetComponentsInChildren<SpriteRenderer>())
                    yield return sr;
        }
    }
}
