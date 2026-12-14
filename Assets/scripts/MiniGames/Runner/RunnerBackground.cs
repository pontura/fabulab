using BoardItems.BoardData;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // The backgrounds of the user side by side in X (or stacked in Y: vertical, ex: the shooter), moving slower than
    // the game:
    // - start: shown once at the start of the level (optional)
    // - loop: repeated after it during the whole level
    // - end: shown once the level is over (ShowEnd), after the last loop one. The game ends when the character
    //   reaches its center (ReachedEnd)
    // Positions along the scroll (LoopLeft, LoopRight, ReachedEnd) are X, or Y when vertical
    [Serializable]
    public class RunnerBackground
    {
        [Tooltip("Stacked in Y and scrolling down (the next one comes from the top), each one fitted to the width of " +
                 "the view (times Scale). Off: side by side in X, scrolling to the left")]
        [SerializeField] bool vertical;
        [Tooltip("Side by side in X: each one fitted to the height of the view (times Scale), centered in Y (Y is not " +
                 "used). Off: its own size times Scale")]
        [SerializeField] bool fitHeight;
        [Tooltip("Fitted to the view (vertical, or Fit Height): by the frame of the background (what its thumbnail " +
                 "shows). Off: by what it draws")]
        [SerializeField] bool useFrame = true;
        [Tooltip("To calibrate the frame against the thumbnails: its size (1 = the container of the editor, 7) and its " +
                 "center in Y. Debug Frame draws it in the Scene view while playing")]
        [SerializeField] float frameSizeFactor = 1;
        [SerializeField] float frameOffsetY = 0;
        [SerializeField] bool debugFrame;
        [Tooltip("Id of the background that loops during the level. Empty = no background")]
        [SerializeField] string backgroundId;
        [Tooltip("Id of the background shown once at the start of the level. Empty = starts with the loop one")]
        [SerializeField] string startBackgroundId;
        [Tooltip("Id of the background shown once at the end of the level. Empty = the level ends when its time is over")]
        [SerializeField] string endBackgroundId;
        [Tooltip("Speed relative to the game speed (1 = same speed as the obstacles)")]
        [SerializeField] float speedFactor = 0.2f;
        [SerializeField] float y = 0;
        [SerializeField] float scale = 1;
        [Tooltip("Drawn behind everything")]
        [SerializeField] int sortingOrder = -300;
        public int SortingOrder => sortingOrder;
        [Tooltip("Uses the color of the background as the color of the stage")]
        [SerializeField] bool useBackgroundColor = true;

        public RunnerBackground() { }

        // Other defaults for the inspector (ex: the shooter: vertical, as fast as the game)
        public RunnerBackground(bool vertical, float speedFactor, bool fitHeight = false)
        {
            this.vertical = vertical;
            this.speedFactor = speedFactor;
            this.fitHeight = fitHeight;
        }

        bool FitsHeight => fitHeight && !vertical;

        // How much the backgrounds move per distance of the game
        public float SpeedFactor => speedFactor;

        public bool Vertical {
            get => vertical;
            set => vertical = value;
        }

        public string BackgroundId {
            get => backgroundId;
            set => backgroundId = value;
        }
        public string StartBackgroundId {
            get => startBackgroundId;
            set => startBackgroundId = value;
        }
        public string EndBackgroundId {
            get => endBackgroundId;
            set => endBackgroundId = value;
        }

        // Left, Right, width... are along the scroll: X, or Y when vertical (then Left is the bottom)
        class Tile
        {
            public Transform transform;
            public bool vertical;
            public float width;
            public float leftOffset; // from the tile position to its left edge
            public float crossX; // vertical: X of the tile position, so it is centered in the view
            public float crossOffset; // horizontal: added to its Y (fitted to the height: centered in the view)
            public bool loops;
            public Transform frameSpace;   // fitted by its frame (debugFrame draws it)

            float Position => vertical ? transform.localPosition.y : transform.localPosition.x;
            public float Left => Position + leftOffset;
            public float Right => Left + width;
            public float Center => Left + width * 0.5f;

            // cross: Y of a horizontal one (a vertical one is centered in X)
            public void SetLeft(float left, float cross) {
                transform.localPosition = vertical ? new Vector3(crossX, left - leftOffset, 3) : new Vector3(left - leftOffset, cross + crossOffset, 3);
            }

            public void Move(float step) {
                Vector3 pos = transform.localPosition;
                if (vertical) pos.y -= step;
                else pos.x -= step;
                transform.localPosition = pos;
            }
        }

        readonly List<Tile> tiles = new List<Tile>();
        MiniGameStage stage;
        Tile startTile;
        Tile endTile;
        bool ending;
        float halfWidth;

        // The end background was shown (ShowEnd)
        public bool IsEnding => ending;

        // Size of one background along the scroll (the loop one; else the view): ex: the teleport of the shooter goes
        // up a whole background
        public float TileSize {
            get {
                foreach (Tile t in tiles)
                    if (t.loops && t.width > 0) return t.width;
                return halfWidth * 2;
            }
        }

        // Where the loop backgrounds are now, in X of the stage: from the right edge of the start background (while it
        // is there) to the left edge of the end background (once it is there)
        public float LoopLeft => startTile != null ? startTile.Right : float.MinValue;
        public float LoopRight => endTile != null ? endTile.Left : float.MaxValue;

        public void Init(MiniGameStage stage)
        {
            this.stage = stage;
            tiles.Clear();
            startTile = null;
            endTile = null;
            ending = false;
            halfWidth = stage.CameraSize;

            if (useBackgroundColor)
                SetColor(FirstId(backgroundId, startBackgroundId, endBackgroundId));

            // The first one starts at the left edge of the view
            float left = -halfWidth;
            if (!string.IsNullOrEmpty(startBackgroundId)) {
                startTile = CreateTile(startBackgroundId, false);
                startTile.SetLeft(left, y);
                tiles.Add(startTile);
                left = startTile.Right;
            }
            if (!string.IsNullOrEmpty(backgroundId)) {
                Tile first = CreateTile(backgroundId, true);
                // Enough tiles to cover the view plus one more, so there is never a hole while they loop. A background
                // that doesn't move (ex: the simon) is only one
                int count = speedFactor == 0 ? 1 : Mathf.CeilToInt(halfWidth * 2 / first.width) + 1;
                for (int i = 0; i < count; i++) {
                    Tile tile = i == 0 ? first : CreateTile(backgroundId, true);
                    tile.SetLeft(left, y);
                    tiles.Add(tile);
                    left = tile.Right;
                }
            }
        }

        public void Clear()
        {
            tiles.Clear(); // the stage destroys the GameObjects
            startTile = null;
            endTile = null;
            ending = false;
        }

        public void Tick(float gameDistance)
        {
            float step = gameDistance * speedFactor;
            foreach (Tile t in tiles)
                t.Move(step);
            if (debugFrame) DrawFrames();

            // When one is completely out of the view by the left: a loop one goes after the last one (until the end
            // is shown), the others are removed
            for (int i = tiles.Count - 1; i >= 0; i--) {
                Tile t = tiles[i];
                if (t.Right >= -halfWidth || t == endTile)
                    continue;
                if (t.loops && !ending) {
                    t.SetLeft(RightEdge(t), y);
                } else {
                    tiles.RemoveAt(i);
                    if (t == startTile) startTile = null;
                    UnityEngine.Object.Destroy(t.transform.gameObject);
                }
            }
        }

        // The level is over: the loop stops and the end background comes after the last one.
        // False when there is no end background
        public bool ShowEnd()
        {
            if (ending)
                return endTile != null;
            ending = true;
            if (string.IsNullOrEmpty(endBackgroundId) || stage == null)
                return false;
            endTile = CreateTile(endBackgroundId, false);
            // Never inside the view: it comes in from the right
            endTile.SetLeft(Mathf.Max(RightEdge(endTile), halfWidth), y);
            tiles.Add(endTile);
            return true;
        }

        // The center of the end background reached that X (or there is no end background to reach)
        public bool ReachedEnd(float x)
        {
            return ending && (endTile == null || endTile.Center <= x);
        }

        // The right edge of the last tile, without that one
        float RightEdge(Tile except)
        {
            float right = float.MinValue;
            foreach (Tile t in tiles) {
                if (t != except && t.Right > right)
                    right = t.Right;
            }
            return right == float.MinValue ? halfWidth : right;
        }

        Tile CreateTile(string id, bool loops)
        {
            Transform root = stage.SpawnBackground(id, new Vector3(0, y, 3), scale, out Transform frameSpace);
            SortingGroup sorting = DepthSortedGroup.AddTo(root.gameObject);
            sorting.sortingOrder = sortingOrder;

            Tile tile = new Tile { transform = root, loops = loops, vertical = vertical };
            // Fitted to the view: by its frame (what its thumbnail shows), not by what it draws (it may go out of it)
            if ((vertical || FitsHeight) && frameSpace != null && useFrame) {
                FitFrame(tile, root, frameSpace);
                return tile;
            }
            bool hasBounds = GetBounds(root, out Bounds bounds);
            // Vertical: fitted to the width of the view (the backgrounds are wider than it: scaled down, or up when
            // narrower), times its scale, centered in X. Its sides are never scrolled into the view as in the runner
            if (vertical && hasBounds && bounds.size.x > 0.01f) {
                root.localScale *= halfWidth * 2 * Mathf.Max(scale, 0.01f) / bounds.size.x;
                hasBounds = GetBounds(root, out bounds);
            }
            if (vertical && hasBounds)
                tile.crossX = root.localPosition.x - (bounds.center.x - root.position.x);
            // Fitted to the height of the view, times its scale, centered in Y
            if (FitsHeight && hasBounds && bounds.size.y > 0.01f) {
                root.localScale *= halfWidth * 2 * Mathf.Max(scale, 0.01f) / bounds.size.y;
                hasBounds = GetBounds(root, out bounds);
                tile.crossOffset = -(bounds.center.y - root.position.y) - y;
            }
            float size = vertical ? bounds.size.y : bounds.size.x;
            if (hasBounds && size > 0.01f) {
                tile.width = size;
                tile.leftOffset = vertical ? bounds.min.y - root.position.y : bounds.min.x - root.position.x;
            } else {
                // Nothing drawn (only its color): it takes the size of the view
                tile.width = halfWidth * 2;
                tile.leftOffset = -halfWidth;
            }
            return tile;
        }

        // Its frame (MiniGameStage.BackgroundFrame) fitted to the width of the view (vertical) or to its height
        // (FitsHeight), times the scale, and centered across
        void FitFrame(Tile tile, Transform root, Transform frameSpace)
        {
            Transform parent = root.parent;
            Rect frame = MiniGameStage.BackgroundFrame(frameSpace, parent, frameSizeFactor, frameOffsetY);
            float across = vertical ? frame.width : frame.height;
            if (across > 0.01f) {
                root.localScale *= halfWidth * 2 * Mathf.Max(scale, 0.01f) / across;
                frame = MiniGameStage.BackgroundFrame(frameSpace, parent, frameSizeFactor, frameOffsetY);
            }
            tile.frameSpace = frameSpace;
            Vector3 pos = root.localPosition;
            if (vertical) {
                tile.crossX = pos.x - frame.center.x;
                tile.width = frame.height;
                tile.leftOffset = frame.yMin - pos.y;
            } else {
                tile.crossOffset = -(frame.center.y - pos.y) - y;
                tile.width = frame.width;
                tile.leftOffset = frame.xMin - pos.x;
            }
        }

        // The frames in the Scene view (to compare them with the thumbnails)
        void DrawFrames()
        {
            foreach (Tile t in tiles) {
                if (t.frameSpace == null) continue;
                Transform space = t.frameSpace;
                float half = MiniGameStage.EditorFrameSize * 0.5f * Mathf.Max(0.01f, frameSizeFactor);
                Vector3 a = space.TransformPoint(new Vector3(-half, frameOffsetY - half, 0));
                Vector3 b = space.TransformPoint(new Vector3(half, frameOffsetY - half, 0));
                Vector3 c = space.TransformPoint(new Vector3(half, frameOffsetY + half, 0));
                Vector3 d = space.TransformPoint(new Vector3(-half, frameOffsetY + half, 0));
                Debug.DrawLine(a, b, Color.magenta);
                Debug.DrawLine(b, c, Color.magenta);
                Debug.DrawLine(c, d, Color.magenta);
                Debug.DrawLine(d, a, Color.magenta);
            }
        }

        void SetColor(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;
            // The copy of the minigame, or the original if it has none (the color only: the background loads anyway)
            SObjectData bgData = stage.FindWork(id) as SObjectData
                ?? Data.Instance.sObjectsData.GetSO(id) ?? Data.Instance.sObjectsData.GetOthersSO(id);
            if (bgData == null) {
                Debug.LogWarning("RunnerBackground: background not loaded yet, without its color: " + id);
                return;
            }
            List<Color> colors = Data.Instance.palettesManager.GetColorsByName(bgData.bg);
            if (colors != null && colors.Count > 0)
                stage.SetBackgroundColor(colors[0]);
        }

        static string FirstId(params string[] ids)
        {
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id)) return id;
            return null;
        }

        static bool GetBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>()) {
                if (!sr.enabled || sr.sprite == null) continue;
                if (!found) {
                    bounds = sr.bounds;
                    found = true;
                } else
                    bounds.Encapsulate(sr.bounds);
            }
            return found;
        }
    }
}
