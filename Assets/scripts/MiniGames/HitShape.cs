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
        // MeasureExact: the triangles of the meshes of the pieces, in world space (3 points each)
        readonly List<Vector2> triangles = new List<Vector2>();
        Rect bounds;

        // Nothing drawn yet: it touches nothing
        public bool IsEmpty => boxes.Count == 0;
        // The box of all the pieces (ex: where the effects are shown)
        public Rect Bounds => bounds;
        public Vector3 Center => bounds.center;

        public void Clear()
        {
            boxes.Clear();
            triangles.Clear();
            bounds = default;
        }

        // The boxes of another one, moved (ex: the copies of a picture: MiniGameFigurePicture)
        public void CopyFrom(HitShape other, Vector2 offset)
        {
            Clear();
            foreach (Rect box in other.boxes)
                boxes.Add(new Rect(box.position + offset, box.size));
            bounds = new Rect(other.bounds.position + offset, other.bounds.size);
        }

        // Like Measure, plus the exact shape of each piece: the triangles of its mesh, which hug the drawing (tight
        // meshes), rotated with it. OverlapsExact uses them
        public void MeasureExact(SpriteRenderer[] renderers)
        {
            Measure(renderers, 1);
            if (renderers == null)
                return;
            foreach (SpriteRenderer sr in renderers) {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null || sr.color.a <= 0.01f)
                    continue;
                if (sr.drawMode != SpriteDrawMode.Simple) {
                    AddBoxTriangles(ToRect(sr.bounds));
                    continue;
                }
                Mesh2D mesh = MeshOf(sr.sprite);
                if (mesh.triangles.Length == 0) {
                    AddBoxTriangles(PieceBox(sr));
                    continue;
                }
                Transform t = sr.transform;
                float fx = sr.flipX ? -1 : 1, fy = sr.flipY ? -1 : 1;
                foreach (ushort index in mesh.triangles) {
                    Vector2 v = mesh.vertices[index];
                    triangles.Add(t.TransformPoint(new Vector3(v.x * fx, v.y * fy, 0)));
                }
            }
        }

        // This one measured with MeasureExact (else as Overlaps): one of its triangles touches a box of the other
        public bool OverlapsExact(HitShape other)
        {
            if (triangles.Count == 0)
                return Overlaps(other);
            if (other == null || IsEmpty || other.IsEmpty || !bounds.Overlaps(other.bounds))
                return false;
            foreach (Rect box in other.boxes) {
                if (!box.Overlaps(bounds)) continue;
                for (int i = 0; i + 2 < triangles.Count; i += 3)
                    if (TriangleOverlapsBox(triangles[i], triangles[i + 1], triangles[i + 2], box))
                        return true;
            }
            return false;
        }

        void AddBoxTriangles(Rect r)
        {
            Vector2 a = new Vector2(r.xMin, r.yMin), b = new Vector2(r.xMax, r.yMin);
            Vector2 c = new Vector2(r.xMax, r.yMax), d = new Vector2(r.xMin, r.yMax);
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        // Separating axes: the ones of the box (x, y) and the normals of the edges of the triangle
        static bool TriangleOverlapsBox(Vector2 a, Vector2 b, Vector2 c, Rect box)
        {
            if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < box.xMin || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > box.xMax
                || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < box.yMin || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > box.yMax)
                return false;
            return !Separates(a, b, c, box) && !Separates(b, c, a, box) && !Separates(c, a, b, box);
        }

        // The line of the edge p-q leaves the box on the other side of r
        static bool Separates(Vector2 p, Vector2 q, Vector2 r, Rect box)
        {
            Vector2 n = new Vector2(q.y - p.y, p.x - q.x);
            float edge = Vector2.Dot(n, p);
            float side = Vector2.Dot(n, r) - edge;
            if (Mathf.Abs(side) < 0.0000001f) return false; // degenerate triangle
            float c0 = Vector2.Dot(n, new Vector2(box.xMin, box.yMin)) - edge;
            float c1 = Vector2.Dot(n, new Vector2(box.xMax, box.yMin)) - edge;
            float c2 = Vector2.Dot(n, new Vector2(box.xMax, box.yMax)) - edge;
            float c3 = Vector2.Dot(n, new Vector2(box.xMin, box.yMax)) - edge;
            if (side > 0) return c0 < 0 && c1 < 0 && c2 < 0 && c3 < 0;
            return c0 > 0 && c1 > 0 && c2 > 0 && c3 > 0;
        }

        struct Mesh2D
        {
            public Vector2[] vertices;
            public ushort[] triangles;
        }

        static readonly Dictionary<Sprite, Mesh2D> meshes = new Dictionary<Sprite, Mesh2D>();

        static Mesh2D MeshOf(Sprite sprite)
        {
            if (meshes.TryGetValue(sprite, out Mesh2D mesh))
                return mesh;
            mesh = new Mesh2D { vertices = sprite.vertices ?? new Vector2[0], triangles = sprite.triangles ?? new ushort[0] };
            meshes[sprite] = mesh;
            return mesh;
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
