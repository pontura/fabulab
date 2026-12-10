using System.Collections.Generic;
using UnityEngine;

namespace MiniGames
{
    // What something of a minigame can be hit with: the pieces it is made of (each sprite of the items of an object,
    // each body part of a character), as a box per piece hugging what it draws, in world space.
    // Two things touch when a piece of one touches a piece of the other: the holes between the pieces and their
    // transparent margins never count. Measured every frame (the pieces animate, and the ones of other users load later)
    public class HitShape
    {
        readonly List<Rect> boxes = new List<Rect>();
        Rect bounds;

        // Nothing drawn yet: it touches nothing
        public bool IsEmpty => boxes.Count == 0;
        // The box of all the pieces (ex: where the effects are shown)
        public Rect Bounds => bounds;
        public Vector3 Center => bounds.center;

        public void Clear()
        {
            boxes.Clear();
            bounds = default;
        }

        // factor: the part of each piece that counts, around its center (1 = all of it; less forgives the edges)
        public void Measure(SpriteRenderer[] renderers, float factor = 1)
        {
            Clear();
            if (renderers == null)
                return;
            factor = Mathf.Clamp(factor, 0.05f, 1);
            foreach (SpriteRenderer sr in renderers) {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null || sr.color.a <= 0.01f)
                    continue;
                Rect box = PieceBox(sr);
                if (box.width <= 0 || box.height <= 0)
                    continue;
                bounds = boxes.Count == 0 ? box : Union(bounds, box);
                if (factor < 1)
                    box = Shrink(box, factor);
                boxes.Add(box);
            }
        }

        public bool Overlaps(HitShape other)
        {
            if (other == null || IsEmpty || other.IsEmpty || !bounds.Overlaps(other.bounds))
                return false;
            foreach (Rect a in boxes) {
                if (!a.Overlaps(other.bounds)) continue;
                foreach (Rect b in other.boxes)
                    if (a.Overlaps(b))
                        return true;
            }
            return false;
        }

        // A box in world space (ex: a shot)
        public bool Overlaps(Rect rect)
        {
            if (IsEmpty || !bounds.Overlaps(rect))
                return false;
            foreach (Rect a in boxes)
                if (a.Overlaps(rect))
                    return true;
            return false;
        }

        // The box of what a sprite draws, in world space: the box of the vertices of its mesh (it hugs the drawing,
        // without the transparent margins of the image), moved with its transform (rotated pieces: the box around it)
        public static Rect PieceBox(SpriteRenderer sr)
        {
            if (sr.drawMode != SpriteDrawMode.Simple)
                return ToRect(sr.bounds);
            Rect local = LocalBox(sr.sprite);
            if (sr.flipX) local.x = -local.xMax;
            if (sr.flipY) local.y = -local.yMax;
            Transform t = sr.transform;
            Vector3 p0 = t.TransformPoint(new Vector3(local.xMin, local.yMin, 0));
            Vector3 p1 = t.TransformPoint(new Vector3(local.xMax, local.yMin, 0));
            Vector3 p2 = t.TransformPoint(new Vector3(local.xMin, local.yMax, 0));
            Vector3 p3 = t.TransformPoint(new Vector3(local.xMax, local.yMax, 0));
            float minX = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
            float maxX = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
            float minY = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
            float maxY = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        public static Rect ToRect(Bounds b)
        {
            return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        }

        static readonly Dictionary<Sprite, Rect> localBoxes = new Dictionary<Sprite, Rect>();

        // The box of the vertices of the sprite, in its own space (the same for every renderer that uses it)
        static Rect LocalBox(Sprite sprite)
        {
            if (localBoxes.TryGetValue(sprite, out Rect box))
                return box;
            Vector2[] vertices = sprite.vertices;
            if (vertices == null || vertices.Length == 0) {
                Bounds b = sprite.bounds;
                box = Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
            } else {
                Vector2 min = vertices[0], max = vertices[0];
                foreach (Vector2 v in vertices) {
                    min = Vector2.Min(min, v);
                    max = Vector2.Max(max, v);
                }
                box = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            localBoxes[sprite] = box;
            return box;
        }

        static Rect Shrink(Rect r, float factor)
        {
            Vector2 size = r.size * factor;
            return new Rect(r.center - size * 0.5f, size);
        }

        static Rect Union(Rect a, Rect b)
        {
            return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
        }
    }
}
