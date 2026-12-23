using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yaguar.StoryMaker.Editor
{
    // A character or object removed from the scene "explodes": a copy of each of its pieces (the sprites of its items)
    // flies out from its center, spinning and falling, and fades out after about a second. The object itself is
    // untouched (it is hidden or destroyed as always), so this only shows on screen.
    public class SceneObjectExplosion : MonoBehaviour
    {
        const float Duration = 1f;
        const float FadeTime = 0.35f; // the last part of the duration, when the pieces fade and shrink

        class Piece
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Color color;
            public Vector3 scale;
            public Vector3 velocity;
            public float spin;
        }

        readonly List<Piece> pieces = new List<Piece>();
        float time;
        float gravity;

        // Copies the visible pieces of the object and blows them up. False: it has none (nothing is shown)
        public static bool Play(SceneObject source)
        {
            if (source == null)
                return false;
            List<SpriteRenderer> renderers = new List<SpriteRenderer>();
            foreach (BoardItems.ItemInScene item in source.GetComponentsInChildren<BoardItems.ItemInScene>())
                foreach (SpriteRenderer sr in item.GetComponentsInChildren<SpriteRenderer>())
                    if (sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite != null && !renderers.Contains(sr))
                        renderers.Add(sr);
            if (renderers.Count == 0)
                return false;

            Bounds bounds = renderers[0].bounds;
            foreach (SpriteRenderer sr in renderers)
                bounds.Encapsulate(sr.bounds);

            // Next to the object, so it is drawn where the object was (same parent and depth)
            GameObject root = new GameObject("Explosion_" + source.name);
            root.transform.SetParent(source.transform.parent, false);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            if (root.transform.lossyScale != Vector3.one && root.transform.parent != null) {
                // The pieces take their world size: the root must not scale them again
                root.transform.SetParent(null, true);
                root.transform.localScale = Vector3.one;
            }
            SortingGroup sourceGroup = source.GetComponent<SortingGroup>();
            if (sourceGroup != null) {
                SortingGroup group = root.AddComponent<SortingGroup>();
                group.sortingLayerID = sourceGroup.sortingLayerID;
                group.sortingOrder = sourceGroup.sortingOrder;
            }

            SceneObjectExplosion explosion = root.AddComponent<SceneObjectExplosion>();
            float size = Mathf.Max(0.5f, bounds.extents.magnitude);
            explosion.gravity = size * 5f;
            Vector3 center = bounds.center;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (SpriteRenderer sr in renderers) {
                GameObject go = new GameObject(sr.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = sr.transform.position;
                go.transform.rotation = sr.transform.rotation;
                go.transform.localScale = sr.transform.lossyScale;

                SpriteRenderer copy = go.AddComponent<SpriteRenderer>();
                copy.sprite = sr.sprite;
                copy.sharedMaterial = sr.sharedMaterial;
                copy.color = sr.color;
                copy.flipX = sr.flipX;
                copy.flipY = sr.flipY;
                copy.drawMode = sr.drawMode;
                if (sr.drawMode != SpriteDrawMode.Simple)
                    copy.size = sr.size;
                copy.sortingLayerID = sr.sortingLayerID;
                copy.sortingOrder = sr.sortingOrder;
                sr.GetPropertyBlock(block);
                copy.SetPropertyBlock(block);

                // Out from the center (a random way if it is right at the center), a bit up, with some randomness
                Vector2 dir = sr.bounds.center - center;
                if (dir.sqrMagnitude < 0.0001f)
                    dir = Random.insideUnitCircle;
                dir = (Vector2)(Quaternion.Euler(0, 0, Random.Range(-25f, 25f)) * dir.normalized);
                Vector3 velocity = dir * size * Random.Range(2.5f, 5f) + Vector2.up * size * Random.Range(0.5f, 1.5f);

                explosion.pieces.Add(new Piece {
                    transform = go.transform,
                    renderer = copy,
                    color = copy.color,
                    scale = go.transform.localScale,
                    velocity = velocity,
                    spin = Random.Range(-540f, 540f)
                });
            }
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            float fade = Mathf.Clamp01((Duration - time) / FadeTime);
            foreach (Piece p in pieces) {
                p.velocity.y -= gravity * dt;
                p.transform.position += p.velocity * dt;
                p.transform.Rotate(0, 0, p.spin * dt);
                p.transform.localScale = p.scale * Mathf.Lerp(0.4f, 1f, fade);
                Color c = p.color;
                c.a *= fade;
                p.renderer.color = c;
            }
            if (time >= Duration)
                Destroy(gameObject);
        }
    }
}
