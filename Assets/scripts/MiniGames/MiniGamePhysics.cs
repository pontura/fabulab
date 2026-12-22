using System.Collections.Generic;
using MiniGames.Shooter;
using UnityEngine;

namespace MiniGames
{
    // What the minigames with physics share (the demolition, the balance tower): the figures become bodies of the
    // physics with the shape of what they draw
    public static class MiniGamePhysics
    {
        // The pieces of a figure have physics of the editor: off (the game adds its own)
        public static void TurnOffOwnPhysics(MiniGameFigure f)
        {
            foreach (Rigidbody2D rb in f.content.GetComponentsInChildren<Rigidbody2D>(true))
                rb.simulated = false;
            foreach (Collider2D c in f.content.GetComponentsInChildren<Collider2D>(true))
                c.enabled = false;
        }

        // The pieces it draws now (they load later): the same count for a while means it is complete
        public static int DrawnPieces(MiniGameFigure f)
        {
            int count = 0;
            foreach (SpriteRenderer sr in BottomPivot.GetRenderers(f.content, f.isObject && f.character == null && f.key != "square"))
                if (sr != null && sr.enabled && sr.sprite != null) count++;
            return count;
        }

        // What it draws, in local units of the stage (not turned). fallback: nothing drawn
        public static Vector2 SizeOf(MiniGameStage stage, MiniGameFigure f, Vector2 fallback)
        {
            if (!CenterPivot.GetBounds(f.Renderers, out Bounds b)) return fallback;
            float s = Mathf.Max(0.0001f, Mathf.Abs(stage.Content.lossyScale.x));
            return new Vector2(Mathf.Max(0.1f, b.size.x / s), Mathf.Max(0.1f, b.size.y / s));
        }

        // One path per piece: its physics shape (Generate Physics Shape of its sprite) or its box. Added to go (the
        // body). Null: nothing drawn
        public static PolygonCollider2D PieceShapes(MiniGameFigure f, GameObject go)
        {
            List<Vector2[]> paths = new List<Vector2[]>();
            List<Vector2> points = new List<Vector2>();
            const int MaxPaths = 32;
            foreach (SpriteRenderer sr in f.Renderers ?? new SpriteRenderer[0]) {
                if (sr == null || !sr.enabled || sr.sprite == null || paths.Count >= MaxPaths) continue;
                Sprite sprite = sr.sprite;
                int shapes = sprite.GetPhysicsShapeCount();
                if (shapes > 0) {
                    for (int i = 0; i < shapes && paths.Count < MaxPaths; i++) {
                        points.Clear();
                        sprite.GetPhysicsShape(i, points);
                        if (points.Count >= 3) paths.Add(ToBody(points, sr, go.transform));
                    }
                } else {
                    Bounds b = sprite.bounds;
                    points.Clear();
                    points.Add(new Vector2(b.min.x, b.min.y));
                    points.Add(new Vector2(b.min.x, b.max.y));
                    points.Add(new Vector2(b.max.x, b.max.y));
                    points.Add(new Vector2(b.max.x, b.min.y));
                    paths.Add(ToBody(points, sr, go.transform));
                }
            }
            if (paths.Count == 0) return null;
            PolygonCollider2D poly = go.AddComponent<PolygonCollider2D>();
            poly.pathCount = paths.Count;
            for (int i = 0; i < paths.Count; i++) poly.SetPath(i, paths[i]);
            return poly;
        }

        static Vector2[] ToBody(List<Vector2> points, SpriteRenderer sr, Transform body)
        {
            Vector2[] result = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++) {
                Vector3 p = new Vector3(sr.flipX ? -points[i].x : points[i].x, sr.flipY ? -points[i].y : points[i].y, 0);
                result[i] = body.InverseTransformPoint(sr.transform.TransformPoint(p));
            }
            return result;
        }
    }
}
