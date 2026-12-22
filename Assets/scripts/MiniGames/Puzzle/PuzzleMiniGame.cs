using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Puzzle
{
    // Jigsaw: the picture is the background of the config with a character or an object in the middle. It is shown
    // whole for a while, then it is cut in pieces (2 x 2 to 5 x 5) that are mixed. Touching two pieces (or dragging one
    // onto another) swaps them. When every piece is in its place: a reward and the game is won; with a level time, it
    // is lost when the time is over. Score: each piece put in its place (MiniGameScoring.PiecePlaced) and the bonus of
    // solving it, more the faster
    public class PuzzleMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("The picture (a config replaces it)")]
        [Tooltip("In the middle of the picture: a character or an object. Empty: only the background")]
        [SerializeField] MiniGameObstacle figure = new MiniGameObstacle();

        public const int MinGrid = 2;
        public const int MaxGrid = 5;

        static int ClampGrid(int n) => Mathf.Clamp(n, MinGrid, MaxGrid);

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("Pieces per side: 2 to 5")]
        [SerializeField] int gridSize = 3;
        [Tooltip("Seconds the whole picture is shown before it is cut (0: just what it takes to load it)")]
        [SerializeField] float previewTime = 2.5f;

        [Header("Layout")]
        [Tooltip("Distance from the edges of the view to the board")]
        [SerializeField] float viewMargin = 0.4f;
        [Tooltip("Extra space at the top of the view (the score is shown there)")]
        [SerializeField] float topMargin = 1f;
        [Tooltip("Part of the board the figure takes")]
        [SerializeField] float figureFill = 0.7f;
        [Tooltip("Space between the pieces while they are mixed, part of a piece")]
        [SerializeField] float pieceGap = 0.04f;
        [Tooltip("Seconds a piece takes to go to its new place")]
        [SerializeField] float moveTime = 0.18f;
        [SerializeField] Color frameColor = new Color(0.15f, 0.15f, 0.2f, 0.85f);
        [SerializeField] Color selectedColor = new Color(1f, 0.9f, 0.5f);
        [SerializeField] int sortingOrder = 10;

        [Header("Loading")]
        [Tooltip("Seconds it waits at least for the picture to load before cutting it")]
        [SerializeField] float minLoadTime = 1.2f;
        [Tooltip("Seconds it waits at most")]
        [SerializeField] float maxLoadTime = 5f;

        [Header("Reward (every piece in its place)")]
        [SerializeField] float rewardTime = 2f;
        [SerializeField] int fireworks = 5;

        [Header("Level")]
        [Tooltip("Seconds to solve it. 0 = no time")]
        [SerializeField] float levelDuration = 0;

        bool defaultsKept;
        PuzzleDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;
        string charactersAnim;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new PuzzleDesign { gridSize = gridSize, previewTime = previewTime };
        }

        static PuzzleDesign Design(MiniGameConfig config) => config.puzzle ??= new PuzzleDesign();

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            PuzzleDesign d = Design(config);
            parts.Figure("Figura del rompecabezas",
                () => FigureId(d.figure),
                () => d.figure != null && d.figure.IsObject,
                (id, isObject) => {
                    if (string.IsNullOrEmpty(id)) { d.figure = null; return; }
                    MiniGameObstacle f = isObject ? new MiniGameObstacle { objectId = id } : new MiniGameObstacle { characterId = id };
                    if (isObject && d.figure != null && d.figure.IsObject) f.scale = d.figure.scale;
                    d.figure = f;
                });
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            PuzzleDesign d = Design(config);
            d.gridSize = ClampGrid(d.gridSize <= 0 ? defaults.gridSize : d.gridSize);
            if (d.previewTime == 0) d.previewTime = defaults.previewTime > 0 ? defaults.previewTime : -1;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.TileWin, MiniGameEffect.Explosion };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            PuzzleDesign d = Design(config);
            List<string> labels = new List<string>();
            List<string> values = new List<string>();
            for (int i = MinGrid; i <= MaxGrid; i++) {
                labels.Add(i + " x " + i + " (" + i * i + " piezas)");
                values.Add(i.ToString());
            }
            settings.Choice("Piezas", labels.ToArray(), values.ToArray(),
                () => ClampGrid(d.gridSize > 0 ? d.gridSize : gridSize).ToString(),
                v => { if (int.TryParse(v, out int n)) d.gridSize = ClampGrid(n); });
            // 0 is the default: no preview is saved as a negative number
            settings.Number("Segundos mostrando la imagen entera (0 = no se muestra)",
                () => Mathf.Max(0, d.previewTime), v => d.previewTime = v > 0 ? v : -1);
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            PuzzleDesign d = config.puzzle ?? new PuzzleDesign();
            gridSize = ClampGrid(d.gridSize > 0 ? d.gridSize : defaults.gridSize);
            previewTime = d.previewTime == 0 ? defaults.previewTime : Mathf.Max(0, d.previewTime);
            figure = d.figure != null
                ? new MiniGameObstacle { characterId = d.figure.characterId, objectId = d.figure.objectId, scale = d.figure.scale }
                : null;
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            charactersAnim = config.charactersAnim;
        }

        // Only the default animation (nothing crashes)
        public override bool UsesCrashAnim => false;
        protected override bool OneBackgroundByDefault => true;

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.levelDuration = levelDuration;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.charactersAnim = charactersAnim;
            config.puzzle = new PuzzleDesign {
                gridSize = ClampGrid(gridSize),
                previewTime = previewTime > 0 ? previewTime : -1,
                figure = HasFigure ? new MiniGameObstacle { characterId = figure.characterId, objectId = figure.objectId, scale = figure.scale } : null
            };
            config.Normalize();
            return config;
        }

        bool HasFigure => figure != null && !string.IsNullOrEmpty(FigureId(figure));

        // --- Play ---

        class Piece
        {
            public int index;            // its place in the picture
            public int slot;             // where it is now
            public Transform root;
            public SpriteRenderer sr;
            public Vector3 from;
            public float move = 1;       // 0..1 going to its slot
            public float jump;           // the reward
            public float glow;
        }

        enum Phase { Loading, Playing, Reward }

        readonly List<Piece> pieces = new List<Piece>();
        Phase phase;
        float phaseTime;
        MiniGameFigure picture;
        Transform board;
        Texture2D texture;
        readonly List<Sprite> sprites = new List<Sprite>();
        float boardSize;
        Vector2 boardCenter;
        int lastRendererCount;
        float stableSince;
        Piece selected;
        Piece pressed;
        Vector3 pressPoint;
        bool dragging;
        float playTime;
        int bonus;
        int fireworksLeft;
        float nextFirework;
        float joined;            // 0..1: the gaps close when it is solved

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            ReleasePicture();
            pieces.Clear();
            selected = pressed = null;
            dragging = false;

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);

            float half = stage.CameraSize;
            boardSize = Mathf.Min(half * 2 - viewMargin * 2, half * 2 - viewMargin * 2 - topMargin);
            boardCenter = new Vector2(0, -topMargin * 0.5f);

            picture = null;
            if (HasFigure) {
                picture = MiniGameFigure.Create(stage, figure, "PuzzleFigure", null, Color.white, 1, charactersScale,
                    objectsScale, sortingOrder);
                picture.pivot.localPosition = new Vector3(boardCenter.x, boardCenter.y, 0);
                picture.PlayAnim(charactersAnim);
            }
            phase = Phase.Loading;
            phaseTime = 0;
            lastRendererCount = -1;
            stableSince = 0;
            playTime = 0;
            bonus = 0;
            joined = 0;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            pieces.Clear();
            selected = pressed = null;
        }

        void OnDestroy()
        {
            ReleasePicture();
        }

        void ReleasePicture()
        {
            foreach (Sprite s in sprites)
                if (s != null) Destroy(s);
            sprites.Clear();
            if (texture != null) Destroy(texture);
            texture = null;
        }

        void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.deltaTime;
            phaseTime += dt;
            switch (phase) {
                case Phase.Loading:
                    UpdateLoading();
                    break;
                case Phase.Playing:
                    playTime += dt;
                    UpdateInput();
                    if (levelDuration > 0 && playTime >= levelDuration) {
                        Finish();
                        return;
                    }
                    break;
                case Phase.Reward:
                    UpdateReward(dt);
                    break;
            }
            foreach (Piece p in pieces) Animate(p, dt);
        }

        // --- The picture ---

        // The whole picture while it loads (and the preview): cut once nothing new appeared for a while
        void UpdateLoading()
        {
            if (picture != null) {
                picture.Fit(Vector2.one * boardSize * figureFill, picture.configScale);
                int count = picture.Renderers != null ? picture.Renderers.Length : 0;
                if (count != lastRendererCount) {
                    lastRendererCount = count;
                    stableSince = phaseTime;
                }
            }
            bool loaded = phaseTime - stableSince >= 0.6f || phaseTime >= maxLoadTime;
            if (phaseTime < Mathf.Max(minLoadTime, previewTime) || !loaded)
                return;
            if (Cut()) StartPlaying();
        }

        // Renders the stage and keeps the square of the board as the picture of the pieces
        bool Cut()
        {
            Camera cam = stage.Cam;
            RenderTexture rt = cam != null ? cam.targetTexture : null;
            if (rt == null) return false;
            cam.Render();
            Vector3 a = cam.WorldToViewportPoint(stage.Content.TransformPoint(new Vector3(boardCenter.x - boardSize * 0.5f, boardCenter.y - boardSize * 0.5f, 0)));
            Vector3 b = cam.WorldToViewportPoint(stage.Content.TransformPoint(new Vector3(boardCenter.x + boardSize * 0.5f, boardCenter.y + boardSize * 0.5f, 0)));
            int x0 = Mathf.Clamp(Mathf.RoundToInt(a.x * rt.width), 0, rt.width - 1);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(a.y * rt.height), 0, rt.height - 1);
            int size = Mathf.Min(Mathf.RoundToInt((b.x - a.x) * rt.width), rt.width - x0, rt.height - y0);
            int n = ClampGrid(gridSize);
            size -= size % n; // every piece the same pixels
            if (size < n) return false;

            ReleasePicture();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            texture = new Texture2D(size, size, TextureFormat.RGB24, false) { name = "PuzzlePicture", wrapMode = TextureWrapMode.Clamp };
            texture.ReadPixels(new Rect(x0, y0, size, size), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            return true;
        }

        void StartPlaying()
        {
            int n = ClampGrid(gridSize);
            if (picture != null) picture.SetActive(false);

            board = new GameObject("PuzzleBoard").transform;
            board.SetParent(stage.Content, false);
            board.localPosition = new Vector3(boardCenter.x, boardCenter.y, 0);
            SortingGroup group = board.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;
            float frame = boardSize * 0.04f;
            MiniGameShapes.Create(board, "Frame", stage.ContainerSprite, Vector3.zero, Vector2.one * (boardSize + frame * 2), frameColor, 0);

            int px = texture.width / n;
            float ppu = texture.width / boardSize;
            for (int i = 0; i < n * n; i++) {
                int col = i % n;
                int row = i / n;             // 0: the top row
                int texRow = n - 1 - row;    // the texture starts at the bottom
                Sprite sprite = Sprite.Create(texture, new Rect(col * px, texRow * px, px, px), new Vector2(0.5f, 0.5f), ppu);
                sprites.Add(sprite);
                Piece p = new Piece { index = i, slot = i };
                p.root = new GameObject("Piece_" + i).transform;
                p.root.SetParent(board, false);
                p.sr = p.root.gameObject.AddComponent<SpriteRenderer>();
                p.sr.sprite = sprite;
                p.sr.sortingOrder = 1;
                p.root.localPosition = SlotPosition(i);
                pieces.Add(p);
            }
            Mix();
            phase = Phase.Playing;
            phaseTime = 0;
        }

        // Mixed so that few pieces are in their place (never all)
        void Mix()
        {
            int count = pieces.Count;
            List<int> slots = new List<int>();
            for (int i = 0; i < count; i++) slots.Add(i);
            for (int tries = 0; tries < 50; tries++) {
                for (int i = count - 1; i > 0; i--) {
                    int j = Random.Range(0, i + 1);
                    (slots[i], slots[j]) = (slots[j], slots[i]);
                }
                int right = 0;
                for (int i = 0; i < count; i++) if (slots[i] == i) right++;
                if (right <= count / 4) break;
            }
            for (int i = 0; i < count; i++) {
                pieces[i].slot = slots[i];
                MoveTo(pieces[i], slots[i]);
            }
        }

        Vector3 SlotPosition(int slot)
        {
            int n = ClampGrid(gridSize);
            float cell = boardSize / n;
            int col = slot % n;
            int row = slot / n;
            return new Vector3((col - (n - 1) * 0.5f) * cell, ((n - 1) * 0.5f - row) * cell, 0);
        }

        void MoveTo(Piece p, int slot)
        {
            p.slot = slot;
            p.from = p.root.localPosition;
            p.move = 0;
        }

        // --- Touches: two touched pieces swap; one dragged onto another too ---

        void UpdateInput()
        {
            bool over = stage.ScreenToStage(Input.mousePosition, out Vector3 point);
            Vector3 local = point - new Vector3(boardCenter.x, boardCenter.y, 0);
            if (Input.GetMouseButtonDown(0) && over) {
                pressed = PieceAt(local);
                pressPoint = local;
                dragging = false;
            }
            if (pressed != null && Input.GetMouseButton(0) && over) {
                if (!dragging && (local - pressPoint).magnitude > boardSize / ClampGrid(gridSize) * 0.2f) {
                    dragging = true;
                    Select(null);
                }
                if (dragging) {
                    pressed.root.localPosition = new Vector3(local.x, local.y, 0);
                    pressed.move = 1;
                    pressed.sr.sortingOrder = 3;
                }
            }
            if (!Input.GetMouseButtonUp(0) || pressed == null) return;
            Piece released = pressed;
            pressed = null;
            released.sr.sortingOrder = 1;
            if (dragging) {
                dragging = false;
                Piece target = over ? PieceAt(local, released) : null;
                if (target != null) Swap(released, target);
                else MoveTo(released, released.slot);
                return;
            }
            if (selected == null) {
                Select(released);
            } else if (selected == released) {
                Select(null);
            } else {
                Piece other = selected;
                Select(null);
                Swap(other, released);
            }
        }

        Piece PieceAt(Vector3 local, Piece except = null)
        {
            float half = boardSize / ClampGrid(gridSize) * 0.5f;
            foreach (Piece p in pieces) {
                if (p == except) continue;
                Vector3 at = SlotPosition(p.slot);
                if (Mathf.Abs(local.x - at.x) <= half && Mathf.Abs(local.y - at.y) <= half)
                    return p;
            }
            return null;
        }

        void Select(Piece p)
        {
            if (selected != null) selected.sr.color = Color.white;
            selected = p;
            if (selected != null) selected.sr.color = selectedColor;
        }

        void Swap(Piece a, Piece b)
        {
            bool aWasRight = a.slot == a.index, bWasRight = b.slot == b.index;
            int slotA = a.slot;
            MoveTo(a, b.slot);
            MoveTo(b, slotA);
            foreach ((Piece p, bool wasRight) in new[] { (a, aWasRight), (b, bWasRight) }) {
                if (wasRight || p.slot != p.index) continue;
                Vector3 at = board.TransformPoint(SlotPosition(p.slot));
                bonus += MiniGameScoring.PiecePlaced;
                ReportPointsWon(MiniGameScoring.PiecePlaced, at);
                stage.PlayEffect(MiniGameEffect.TileWin, at, boardSize / ClampGrid(gridSize) * 0.5f);
                p.glow = 1;
            }
            SetScore(bonus);
            if (pieces.TrueForAll(p => p.slot == p.index))
                OnSolved();
        }

        // --- Solved ---

        void OnSolved()
        {
            // The faster (per piece), the more points
            int solved = MiniGameScoring.PairFound(playTime / Mathf.Max(1, pieces.Count), 0) * MiniGameScoring.SolvedFactor;
            bonus += solved;
            SetScore(bonus);
            ReportPointsWon(solved, board.position);
            phase = Phase.Reward;
            phaseTime = 0;
            fireworksLeft = Mathf.Max(0, fireworks);
            nextFirework = 0.4f;
            for (int i = 0; i < pieces.Count; i++) pieces[i].jump = -i * 0.05f;
        }

        void UpdateReward(float dt)
        {
            joined = Mathf.Min(1, joined + dt * 3);
            if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                fireworksLeft--;
                nextFirework += Mathf.Max(0.1f, (rewardTime - 0.6f) / Mathf.Max(1, fireworks));
                Vector3 local = new Vector3(Random.Range(-0.5f, 0.5f) * boardSize, Random.Range(-0.5f, 0.5f) * boardSize, 0);
                stage.PlayEffect(Random.value < 0.5f ? MiniGameEffect.Explosion : MiniGameEffect.TileWin,
                    board.TransformPoint(local), boardSize * 0.2f);
            }
            if (phaseTime >= rewardTime)
                Finish(true);
        }

        // --- Animation ---

        void Animate(Piece p, float dt)
        {
            float cell = boardSize / ClampGrid(gridSize);
            if (p.move < 1) {
                p.move = Mathf.Min(1, p.move + dt / Mathf.Max(0.01f, moveTime));
                float t = 1 - (1 - p.move) * (1 - p.move);
                p.root.localPosition = Vector3.Lerp(p.from, SlotPosition(p.slot), t);
            } else if (p != pressed || !dragging) {
                p.root.localPosition = SlotPosition(p.slot);
            }

            float jumpY = 0;
            if (phase == Phase.Reward) {
                // A wave: each piece jumps once, after the one before
                p.jump += dt * 2.5f;
                if (p.jump > 0 && p.jump < 1) {
                    jumpY = Mathf.Sin(p.jump * Mathf.PI) * cell * 0.15f;
                    p.glow = Mathf.Max(p.glow, 0.6f);
                }
            }
            if (jumpY != 0) p.root.localPosition += new Vector3(0, jumpY, 0);

            if (p.glow > 0) p.glow = Mathf.Max(0, p.glow - dt * 1.5f);
            if (p != selected) p.sr.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.7f), p.glow);

            float gapPart = Mathf.Clamp01(pieceGap) * (1 - joined);
            float lift = p == pressed && dragging ? 1.08f : p == selected ? 0.94f : 1;
            p.root.localScale = Vector3.one * (1 - gapPart) * lift;
        }
    }
}
