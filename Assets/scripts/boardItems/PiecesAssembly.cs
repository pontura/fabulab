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
    // StoryPlayer) or given one by one (Collect: the character and object editor, Items; the story editor).
    // Ticked every LateUpdate by its owner.
    //
    // The piece itself is never moved: what moves is what is inside it (the "asset" that draws it, or the pieces of
    // an object inside a work), around the pivot of the piece. Other scripts set the transform of the piece at any
    // time (its depth, its body part, a merge), and its own pose must never get mixed with the animation.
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
            public Transform transform; // of the piece (kept: the ItemInScene may be destroyed, ex: merged)
            public SpriteRenderer[] renderers;
            public bool hidden;
            public bool started;
            public bool done; // at its place, shown
            public float start, duration;
            public float spin;
            public float dropWorld;
            public Vector3 drop; // in the space of the piece, taken when it starts
            // What moves: its children, and their own pose (taken when it starts)
            public Transform[] parts;
            public Vector3[] partPos, partScale;
            public Quaternion[] partRot;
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
                    pieces[item] = new Piece { item = item, transform = item.transform, done = true };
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

        // Every piece at its place now, shown (ex: the story is left, a picture is taken)
        public void Finish()
        {
            foreach (Piece p in loading)
                SetHidden(p, false);
            foreach (Piece p in waiting)
                SetHidden(p, false);
            foreach (Piece p in active) {
                Restore(p);
                SetHidden(p, false);
            }
            foreach (Piece p in loading) p.done = true;
            foreach (Piece p in waiting) p.done = true;
            foreach (Piece p in active) p.done = true;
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
                Piece p = new Piece { item = item, transform = item.transform };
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
                    Gone(p);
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
                    Gone(p);
            waiting.RemoveAll(p => p.item == null);
            waiting.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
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
                p.dropWorld = dropWorld;
                lastStart = start;
                active.Add(p);
            }
            waiting.Clear();
        }

        // True: it is at its place (or gone)
        bool Animate(Piece p, float now)
        {
            if (p.item == null) {
                Gone(p);
                return true;
            }
            if (now < p.start)
                return false;
            if (!p.started) {
                p.started = true;
                TakeParts(p);
                SetHidden(p, false);
                PieceStarted?.Invoke(p.item);
            }
            float k = Mathf.Clamp01((now - p.start) / p.duration);
            if (k >= 1) {
                Restore(p);
                p.done = true;
                return true;
            }
            float e = EaseOutBack(k);
            Apply(p, p.drop * (1 - e), Quaternion.Euler(0, 0, p.spin * (1 - e)), Mathf.Lerp(StartScale, 1f, EaseOutCubic(k)));
            return false;
        }

        // Its ItemInScene is gone. Merged into the object that holds it (BoardItemManager.SetInteractableObject: the
        // object becomes one piece at the end of the frame its pieces are made): what it drew stays hidden and comes
        // in with that object, found here if it was not yet. Else (ex: deleted) whatever it drew is shown
        void Gone(Piece p)
        {
            Restore(p);
            p.done = true;
            ItemInScene holder = p.transform != null && p.transform.parent != null
                ? p.transform.parent.GetComponentInParent<ItemInScene>() : null;
            if (holder != null) {
                if (!pieces.TryGetValue(holder, out Piece holding)) {
                    holding = new Piece { item = holder, transform = holder.transform };
                    pieces[holder] = holding;
                    loading.Add(holding);
                }
                if (!holding.done)
                    return; // it shows them when it comes in (its renderers are all of theirs)
            }
            SetHidden(p, false);
        }

        // What moves (its children) and their pose now, and where it comes from (below, in the space of the piece:
        // its body part may be turned or flipped)
        static void TakeParts(Piece p)
        {
            Transform t = p.transform;
            int count = t.childCount;
            p.parts = new Transform[count];
            p.partPos = new Vector3[count];
            p.partRot = new Quaternion[count];
            p.partScale = new Vector3[count];
            for (int i = 0; i < count; i++) {
                Transform part = t.GetChild(i);
                p.parts[i] = part;
                p.partPos[i] = part.localPosition;
                p.partRot[i] = part.localRotation;
                p.partScale[i] = part.localScale;
            }
            Vector3 drop = t.InverseTransformVector(Vector3.down * p.dropWorld);
            drop.z = 0; // only in its plane: its depth stays
            p.drop = drop;
        }

        // Its children as if the piece were moved, turned and scaled by this around its pivot
        static void Apply(Piece p, Vector3 offset, Quaternion turn, float scale)
        {
            if (p.parts == null) return;
            for (int i = 0; i < p.parts.Length; i++) {
                Transform part = p.parts[i];
                if (part == null) continue;
                part.localPosition = offset + turn * (p.partPos[i] * scale);
                part.localRotation = turn * p.partRot[i];
                part.localScale = p.partScale[i] * scale;
            }
        }

        // Its children back at their own pose
        static void Restore(Piece p)
        {
            if (p.parts == null) return;
            for (int i = 0; i < p.parts.Length; i++) {
                Transform part = p.parts[i];
                if (part == null) continue;
                part.localPosition = p.partPos[i];
                part.localRotation = p.partRot[i];
                part.localScale = p.partScale[i];
            }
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
