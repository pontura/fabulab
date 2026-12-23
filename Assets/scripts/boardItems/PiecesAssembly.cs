using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoardItems
{
    // Pieces that build themselves: each small piece of a character or an object (an ItemInScene that holds no other
    // one) comes up from below, spinning, with an ease that overshoots a bit, in a cascade from the lowest piece to
    // the highest. Everything there when a batch starts (StartClock / StartBatch) comes in within TotalTime; a piece
    // that arrives later (ex: from the server) still comes in, quicker.
    // The pieces are found by scanning a container every Tick (the scene of a story: MiniGameCutscene, the
    // StoryPlayer) or given one by one (Collect: the character and object editor, Items).
    // Ticked every LateUpdate by its owner, after the pieces were placed.
    public class PiecesAssembly
    {
        const float TotalTime = 2f;
        const float PieceTime = 0.45f;
        // Pieces that arrive when the time is over (late from the server) still cascade among themselves, quicker
        const float LatePieceTime = 0.35f;
        const float LateStagger = 0.02f;
        const float MaxStagger = 0.03f; // between the starts of two pieces (less when there are many)
        const float MinSpin = 40f, MaxSpin = 120f; // degrees it turns while it comes in
        const float DropFactor = 0.5f; // how far below it starts, times the half height of the camera view
        const float StartScale = 0.3f;

        class Piece
        {
            public ItemInScene item;
            public SpriteRenderer[] renderers;
            public bool hidden;
            public bool started;
            public float start, duration;
            public float spin;
            public Vector3 drop; // local offset it starts at
            // What was applied last frame on top of its own pose, and the pose it left. Its own pose is read back
            // from the transform every frame, so whatever another script sets meanwhile (its depth, a drag) is kept
            public Vector3 offset;
            public Quaternion turn = Quaternion.identity;
            public float scaleFactor = 1;
            public bool applied;
            public Vector3 lastPos, lastScale;
            public Quaternion lastRot;
        }

        // A piece starts coming in (ex: the editor plays its sound)
        public Action<ItemInScene> PieceStarted;

        readonly Dictionary<ItemInScene, Piece> pieces = new Dictionary<ItemInScene, Piece>();
        // Found, but with nothing to draw yet: their sprites still come from the server. They join when they have
        readonly List<Piece> loading = new List<Piece>();
        readonly List<Piece> waiting = new List<Piece>(); // ready before the clock started, or this frame
        readonly List<Piece> active = new List<Piece>();
        float clockStart = -1;
        float lastStart = float.MinValue;
        float lastChange; // when a piece was last found, or came to its place

        // From now on the pieces come in (ex: the story is on screen). The ones already found go first
        public void StartClock(float now)
        {
            if (clockStart >= 0)
                return;
            StartBatch(now);
        }

        // A new batch: the pieces found from now on get TotalTime again (ex: a work opened in the editor)
        public void StartBatch(float now)
        {
            clockStart = now;
            lastStart = Mathf.Max(lastStart, now);
            lastChange = now;
        }

        // Every piece found came to its place, and no new one turned up for quietTime seconds (the last one
        // arrived). The pieces with nothing to draw yet don't count: some never get it (ex: hidden on purpose)
        public bool IsDone(float now, float quietTime)
        {
            return clockStart >= 0 && waiting.Count == 0 && active.Count == 0 && now - lastChange >= quietTime;
        }

        // Its pieces there now never come in (ex: the rest of a character, when a preset of one part is set)
        public void Ignore(Transform root)
        {
            Prune();
            if (root == null) return;
            foreach (ItemInScene item in root.GetComponentsInChildren<ItemInScene>(true))
                if (!pieces.ContainsKey(item))
                    pieces[item] = new Piece { item = item };
        }

        // Its new pieces come in. Called right after they are made, so they are hidden before they are drawn
        public void Collect(Transform root)
        {
            if (root == null) return;
            Find(root);
            UpdateLoading();
        }

        // container: scanned for new pieces (null: only the collected ones)
        public void Tick(Transform container, Camera cam, float now)
        {
            if (container != null)
                Find(container);
            UpdateLoading();
            if (clockStart >= 0 && waiting.Count > 0) {
                lastChange = now;
                Schedule(cam, now);
            }
            for (int i = active.Count - 1; i >= 0; i--)
                if (Animate(active[i], now)) {
                    active.RemoveAt(i);
                    lastChange = now;
                }
        }

        // Every piece at its place now, shown (ex: the story is left)
        public void Finish()
        {
            foreach (Piece p in loading)
                SetHidden(p, false);
            foreach (Piece p in waiting)
                SetHidden(p, false);
            foreach (Piece p in active) {
                if (p.item == null) continue;
                Apply(p, Vector3.zero, Quaternion.identity, 1);
                SetHidden(p, false);
            }
            loading.Clear();
            waiting.Clear();
            active.Clear();
        }

        // Forgets the pieces that are gone
        void Prune()
        {
            List<ItemInScene> gone = null;
            foreach (ItemInScene item in pieces.Keys)
                if (item == null)
                    (gone ??= new List<ItemInScene>()).Add(item);
            if (gone != null)
                foreach (ItemInScene item in gone)
                    pieces.Remove(item);
        }

        void Find(Transform root)
        {
            foreach (ItemInScene item in root.GetComponentsInChildren<ItemInScene>()) {
                if (pieces.ContainsKey(item) || HoldsOtherItems(item))
                    continue;
                Piece p = new Piece { item = item };
                pieces[item] = p;
                loading.Add(p);
            }
        }

        // A piece joins the cascade once it has something to draw: animated before, it would come in unseen and
        // then pop up when its sprite arrives
        void UpdateLoading()
        {
            for (int i = loading.Count - 1; i >= 0; i--) {
                Piece p = loading[i];
                if (p.item == null) {
                    // Gone (ex: merged into the object that holds it): whatever it drew stays visible
                    SetHidden(p, false);
                    loading.RemoveAt(i);
                    continue;
                }
                // Looked for again: its renderers may be added as it loads. Kept hidden meanwhile
                ShowRenderers(p, true);
                p.renderers = p.item.GetComponentsInChildren<SpriteRenderer>(true);
                p.hidden = false;
                SetHidden(p, true);
                if (HoldsOtherItems(p.item)) {
                    // Its pieces came in later: they are the ones that come in, not it
                    SetHidden(p, false);
                    loading.RemoveAt(i);
                } else if (HasSomethingToDraw(p)) {
                    loading.RemoveAt(i);
                    waiting.Add(p);
                }
            }
        }

        static bool HasSomethingToDraw(Piece p)
        {
            foreach (SpriteRenderer sr in p.renderers)
                if (sr != null && sr.enabled && sr.sprite != null && sr.gameObject.activeInHierarchy)
                    return true;
            return false;
        }

        static void ShowRenderers(Piece p, bool show)
        {
            if (p.renderers == null) return;
            foreach (SpriteRenderer sr in p.renderers)
                if (sr != null) sr.forceRenderingOff = !show;
        }

        static bool HoldsOtherItems(ItemInScene item)
        {
            foreach (ItemInScene child in item.GetComponentsInChildren<ItemInScene>(true))
                if (child != item)
                    return true;
            return false;
        }

        // The waiting pieces, from the lowest to the highest, one after the other
        void Schedule(Camera cam, float now)
        {
            foreach (Piece p in waiting)
                if (p.item == null)
                    SetHidden(p, false);
            waiting.RemoveAll(p => p.item == null);
            waiting.Sort((a, b) => a.item.transform.position.y.CompareTo(b.item.transform.position.y));
            float deadline = clockStart + TotalTime;
            // The ones that fit in the time left share it: many pieces come closer together
            float room = Mathf.Max(0, deadline - PieceTime - Mathf.Max(now, lastStart));
            float stagger = room <= 0 ? LateStagger
                : waiting.Count > 1 ? Mathf.Min(MaxStagger, room / (waiting.Count - 1)) : MaxStagger;
            float dropWorld = (cam != null && cam.orthographic ? cam.orthographicSize : 5f) * DropFactor;

            foreach (Piece p in waiting) {
                float start = Mathf.Max(now, lastStart + stagger);
                // No time left for a whole one: quicker
                float duration = start + PieceTime <= deadline + 0.001f ? PieceTime : LatePieceTime;
                p.start = start;
                p.duration = duration;
                p.spin = UnityEngine.Random.Range(MinSpin, MaxSpin) * (UnityEngine.Random.value < 0.5f ? -1 : 1);
                Transform parent = p.item.transform.parent;
                p.drop = parent != null
                    ? parent.InverseTransformVector(Vector3.down * dropWorld)
                    : Vector3.down * dropWorld;
                lastStart = start;
                active.Add(p);
            }
            waiting.Clear();
        }

        // True: it is at its place (or gone)
        bool Animate(Piece p, float now)
        {
            if (p.item == null) {
                SetHidden(p, false);
                return true;
            }
            if (now < p.start)
                return false;
            if (!p.started) {
                p.started = true;
                SetHidden(p, false);
                PieceStarted?.Invoke(p.item);
            }
            float k = Mathf.Clamp01((now - p.start) / p.duration);
            if (k >= 1) {
                Apply(p, Vector3.zero, Quaternion.identity, 1);
                return true;
            }
            float e = EaseOutBack(k);
            Apply(p, p.drop * (1 - e), Quaternion.Euler(0, 0, p.spin * (1 - e)),
                Mathf.Lerp(StartScale, 1f, EaseOutCubic(k)));
            return false;
        }

        // Its own pose with this on top. Its own pose is the transform without what was applied last frame; or, when
        // another script wrote the transform since then (ex: the editor puts every piece of a part back at its saved
        // place, BodyPart.SetArrengedItems), what it wrote
        static void Apply(Piece p, Vector3 offset, Quaternion turn, float scaleFactor)
        {
            Transform t = p.item.transform;
            bool untouched = p.applied;
            Vector3 pos = untouched && t.localPosition == p.lastPos ? t.localPosition - p.offset : t.localPosition;
            Quaternion rot = untouched && t.localRotation == p.lastRot
                ? t.localRotation * Quaternion.Inverse(p.turn) : t.localRotation;
            Vector3 scale = untouched && t.localScale == p.lastScale ? t.localScale / p.scaleFactor : t.localScale;
            t.localPosition = pos + offset;
            t.localRotation = rot * turn;
            t.localScale = scale * scaleFactor;
            p.offset = offset;
            p.turn = turn;
            p.scaleFactor = scaleFactor;
            p.applied = true;
            p.lastPos = t.localPosition;
            p.lastRot = t.localRotation;
            p.lastScale = t.localScale;
        }

        // Turns its renderers off and on (not the GameObject: that would restart its animation, or its loading)
        static void SetHidden(Piece p, bool hidden)
        {
            if (p.hidden == hidden || p.renderers == null) return;
            p.hidden = hidden;
            foreach (SpriteRenderer sr in p.renderers)
                if (sr != null) sr.forceRenderingOff = hidden;
        }

        static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            float x = k - 1;
            return 1 + c3 * x * x * x + c1 * x * x;
        }

        static float EaseOutCubic(float k)
        {
            float x = 1 - k;
            return 1 - x * x * x;
        }
    }
}
