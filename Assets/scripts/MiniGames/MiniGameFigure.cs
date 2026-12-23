using BoardItems.Characters;
using MiniGames.Shooter;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames
{
    // A character, an object or a colored square (no source) on the stage, inside a pivot at the center of what it
    // draws: its pieces are measured (HitShape) and it can be fitted inside a box. Its pieces load later (the ones of
    // other users), so Measure and Fit are called again while they appear
    public class MiniGameFigure
    {
        // Never a scale of 0 on what holds a figure: its loading moves pieces keeping their place in the world
        // (Items.AddSceneObjectTo), which breaks them under a scale of 0
        public const float MinScale = 0.05f;

        public string key;
        public Transform pivot;
        public Transform content;
        public CharacterManager character;   // null: an object or the square
        public bool isObject;
        public bool active;
        public readonly HitShape shape = new HitShape();
        // The scale that fits it (Fit), or the one it was created with: the games multiply it (bounces...)
        public float scale = 1;
        // The scale of the config for it (charactersScale, or the one of the object): the games that fit it in a box
        // give it to Fit as extra
        public float configScale = 1;

        // A copy of this picture (CreateCopy). Null: a whole figure
        MiniGameFigurePicture picture;
        SpriteRenderer[] renderers;
        bool centered;
        int fittedRenderers = -1;
        int frame;

        // What it draws, measured by Fit (tight to the drawing, without the transparent margins of the sprites): its
        // lowest and highest points, in the space of the pivot at the scale 1. The real height of the figure is
        // (VisibleTop - VisibleBottom) times the scale of the pivot. Not measured yet: HasVisibleHeight false
        public float VisibleBottom { get; private set; }
        public float VisibleTop { get; private set; }
        public bool HasVisibleHeight => VisibleTop > VisibleBottom;

        public SpriteRenderer[] Renderers => renderers;
        public Vector3 Center => shape.IsEmpty ? pivot.position : shape.Center;

        public static string KeyOf(MiniGameObstacle source) =>
            source == null || (string.IsNullOrEmpty(source.characterId) && string.IsNullOrEmpty(source.objectId)) ? "square"
            : source.IsObject ? "o:" + source.objectId : "c:" + source.characterId;

        // objectsScale / charactersScale: the general ones of the config (an object may have its own)
        public static MiniGameFigure Create(MiniGameStage stage, MiniGameObstacle source, string name, Transform parent,
            Color squareColor, float baseScale, float charactersScale, float objectsScale, int sortingOrder)
        {
            MiniGameFigure f = new MiniGameFigure { key = KeyOf(source) };
            if (f.key == "square") {
                f.content = stage.CreatePlaceholder("Square", squareColor, Vector3.zero, Vector3.one).transform;
                f.isObject = true;
                f.scale = baseScale;
            } else if (source.IsObject) {
                f.content = stage.SpawnObject(source.objectId, Vector3.zero).transform;
                f.isObject = true;
                f.configScale = source.GetScale(objectsScale);
                f.scale = baseScale * f.configScale;
            } else {
                f.character = stage.SpawnCharacter(source.characterId, Vector3.zero);
                f.content = f.character.transform;
                f.configScale = charactersScale;
                f.scale = baseScale * f.configScale;
            }
            f.pivot = BottomPivot.Wrap(f.content, name);
            if (parent != null) f.pivot.SetParent(parent, false);
            f.pivot.localScale = Vector3.one * Mathf.Max(MinScale, f.scale);
            SortingGroup sorting = DepthSortedGroup.AddTo(f.pivot.gameObject);
            sorting.sortingOrder = sortingOrder;
            return f;
        }

        // A copy of an object drawn once (MiniGameFigurePicture.IsReady): a single sprite, already fitted in the box of
        // the picture
        public static MiniGameFigure CreateCopy(MiniGameStage stage, MiniGameFigurePicture picture, string name)
        {
            SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(stage.Content, false);
            sr.sprite = picture.Sprite;
            return new MiniGameFigure {
                key = picture.Key,
                isObject = true,
                picture = picture,
                pivot = sr.transform,
                content = sr.transform,
                renderers = new[] { sr }
            };
        }

        public void SetSortingOrder(int order)
        {
            if (picture != null) {
                renderers[0].sortingOrder = order;
                return;
            }
            SortingGroup sorting = pivot.GetComponent<SortingGroup>();
            if (sorting != null) sorting.sortingOrder = order;
        }

        public void SetActive(bool value)
        {
            active = value;
            pivot.gameObject.SetActive(value);
            if (!value) shape.Clear();
        }

        // Centered on its pivot (an object every time: its items load later) and its pieces measured
        // align false: not centered again (ex: rotated: centering the box of the rotated drawing would move it, a
        // jump; Fit centers it straight)
        public void Measure(float hitFactor = 0.9f, bool align = true)
        {
            if (picture != null) {
                shape.CopyFrom(picture.Shape, pivot.position);
                return;
            }
            if (isObject || renderers == null || renderers.Length == 0)
                renderers = BottomPivot.GetRenderers(content, itemsOnly: isObject && character == null && key != "square");
            if (align && (!centered || isObject))
                centered = CenterPivot.Align(pivot, content, renderers, moveChildren: isObject && key != "square") && !isObject;
            shape.Measure(renderers, hitFactor);
        }

        // Like Measure, with the exact shape of what it draws (HitShape.MeasureExact, for HitShape.OverlapsExact).
        // Not centered again: Fit does it (without its rotation)
        public void MeasureExact()
        {
            Measure(1, align: false);
            shape.MeasureExact(renderers);
        }

        // Its scale (this.scale) so what it draws fits in that box (local units of the parent of the pivot), times
        // extra. Measured again (every few calls) while more pieces appear. The pivot gets the scale here; the games
        // that animate it set it again from this.scale
        public void Fit(Vector2 box, float extra = 1)
        {
            if (picture != null) return;
            if (fittedRenderers >= 0 && frame++ % 10 != 0)
                return;
            SpriteRenderer[] all = BottomPivot.GetRenderers(content, itemsOnly: isObject && character == null && key != "square");
            int count = 0;
            foreach (SpriteRenderer sr in all)
                if (sr != null && sr.enabled && sr.sprite != null) count++;
            if (count == 0 || count == fittedRenderers)
                return;
            // Measured at the scale 1 of the pivot and without its rotation, then fitted
            Vector3 before = pivot.localScale;
            Quaternion rotation = pivot.localRotation;
            pivot.localScale = Vector3.one;
            pivot.localRotation = Quaternion.identity;
            renderers = all;
            centered = false;
            bool aligned = CenterPivot.Align(pivot, content, all, moveChildren: isObject && key != "square");
            bool measured = CenterPivot.GetBounds(all, out Bounds bounds);
            if (measured) MeasureVisibleHeight(all);
            pivot.localRotation = rotation;
            if (!aligned || !measured) {
                pivot.localScale = before;
                return;
            }
            centered = !isObject;
            Vector3 lossy = pivot.lossyScale;
            float w = bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            float h = bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
            scale = Mathf.Min(box.x / Mathf.Max(0.01f, w), box.y / Mathf.Max(0.01f, h)) * Mathf.Max(0.01f, extra);
            pivot.localScale = Vector3.one * Mathf.Max(MinScale, scale);
            fittedRenderers = count;
        }

        // VisibleBottom and VisibleTop, with the pivot at the scale 1 and without its rotation (called by Fit)
        void MeasureVisibleHeight(SpriteRenderer[] all)
        {
            float bottom = float.MaxValue, top = float.MinValue;
            foreach (SpriteRenderer sr in all) {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                BottomPivot.VisibleRangeY(sr, out float minY, out float maxY);
                bottom = Mathf.Min(bottom, minY);
                top = Mathf.Max(top, maxY);
            }
            if (top <= bottom) return;
            Vector3 p = pivot.position;
            VisibleBottom = pivot.InverseTransformPoint(new Vector3(p.x, bottom, p.z)).y;
            VisibleTop = pivot.InverseTransformPoint(new Vector3(p.x, top, p.z)).y;
        }

        // Plays the state if the animator of the character has it, else idle (null state: idle)
        public void PlayAnim(string state)
        {
            PlayAnim(character, state);
        }

        public static void PlayAnim(CharacterManager c, string state)
        {
            if (c == null) return;
            string idle = Data.Instance.characterAnimsManager.defaultIdle.name;
            Animator animator = c.GetComponent<Animator>();
            foreach (string name in new[] { state, idle }) {
                if (string.IsNullOrEmpty(name)) continue;
                if (animator == null || animator.HasState(0, Animator.StringToHash(name))) {
                    c.SetAnim(name);
                    return;
                }
            }
        }

        // Hidden (ex: blinking) without stopping it
        public void SetVisible(bool visible)
        {
            foreach (SpriteRenderer sr in renderers ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = !visible;
        }
    }
}
