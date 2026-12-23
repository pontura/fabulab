using System.Collections.Generic;
using BoardItems;
using UnityEngine;

namespace MiniGames
{
    // Puts an object inside a parent used as pivot, at the lowest point of what it is made of (its items),
    // so placing the pivot on a line leaves the object standing on it.
    // Objects: what moves are the children of the content (container, dashed line), so the origin of the object
    // itself is at its base. Characters: the content itself moves (their animations move the body parts)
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

        // Moves so the lowest point of those sprites is on the pivot (moveChildren: the children of the content,
        // else the content). False when none of them is drawn yet: call it again later
        public static bool Align(Transform pivot, Transform content, SpriteRenderer[] renderers, bool moveChildren = false)
        {
            float minY = float.MaxValue;
            bool found = false;
            if (renderers != null)
                foreach (SpriteRenderer sr in renderers) {
                    if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                    minY = Mathf.Min(minY, VisibleMinY(sr));
                    found = true;
                }
            if (!found)
                return false;
            // In the space of the pivot
            float bottom = pivot.InverseTransformPoint(new Vector3(pivot.position.x, minY, pivot.position.z)).y;
            if (Mathf.Abs(bottom) < 0.0001f)
                return true;
            Vector3 worldDelta = pivot.TransformVector(new Vector3(0, -bottom, 0));
            if (moveChildren && content.childCount > 0) {
                Vector3 localDelta = content.InverseTransformVector(worldDelta);
                foreach (Transform child in content)
                    child.localPosition += localDelta;
            } else {
                content.position += worldDelta;
            }
            return true;
        }

        static readonly Dictionary<Sprite, Vector2[]> verticesCache = new Dictionary<Sprite, Vector2[]>();

        // Lowest point of what the sprite draws, in world space. Its bounds are the whole rectangle of the sprite,
        // with its transparent margins; the vertices of its mesh hug the drawing (tight mesh)
        public static float VisibleMinY(SpriteRenderer sr)
        {
            VisibleRangeY(sr, out float minY, out _);
            return minY;
        }

        // Lowest and highest points of what the sprite draws, in world space (see VisibleMinY)
        public static void VisibleRangeY(SpriteRenderer sr, out float minY, out float maxY)
        {
            minY = sr.bounds.min.y;
            maxY = sr.bounds.max.y;
            if (sr.drawMode != SpriteDrawMode.Simple)
                return;
            if (!verticesCache.TryGetValue(sr.sprite, out Vector2[] vertices)) {
                vertices = sr.sprite.vertices;
                verticesCache[sr.sprite] = vertices;
            }
            if (vertices == null || vertices.Length == 0)
                return;
            Transform t = sr.transform;
            float flipX = sr.flipX ? -1 : 1;
            float flipY = sr.flipY ? -1 : 1;
            minY = float.MaxValue;
            maxY = float.MinValue;
            foreach (Vector2 v in vertices) {
                float y = t.TransformPoint(new Vector3(v.x * flipX, v.y * flipY, 0)).y;
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }

        public static bool Align(Transform pivot, Transform content, bool itemsOnly = false)
        {
            return Align(pivot, content, GetRenderers(content, itemsOnly), itemsOnly);
        }
    }
}
