using System;
using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MiniGames.Tower
{
    // Tower game: a model tower on the left of the center, an empty one on the right, and over it a machine that
    // offers 2 or 3 pieces (left / right, or left / center / right): the next pieces of the model, shuffled. The model
    // has to be copied from the bottom up: the key of a side (or touching the piece) drops that piece. The right one is
    // stacked (points by speed, times the streak); a wrong one bounces off the tower and is lost with a life, and the
    // same piece comes back to its slot. Only when every piece of the machine has been stacked, it offers the next
    // ones. Each piece stands on the one below by the real height of what it draws. A tower completed: a bonus, and
    // the next one has one more piece. Memory mode: the model is shown a few seconds at the start of each tower, then
    // covered (each piece stacked uncovers its place). The time of the level over: won. Without lives: lost.
    // The pieces are the obstacles of the config (characters or objects); with fewer than MinKinds, colored squares
    // are added
    public class TowerMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("Pieces (a config replaces them)")]
        [Tooltip("Characters or objects. With fewer than 4 (MinKinds), colored squares are added")]
        [SerializeField] List<MiniGameObstacle> figures = new List<MiniGameObstacle>();

        // Slots of pieces in the editor
        public const int MaxKinds = 6;
        // Kinds of pieces the game always has (colored squares fill the missing ones)
        const int MinKinds = 4;
        public const int MinPieces = 2;
        // Range of the most pieces a tower can have (TowerDesign.maxPieces)
        public const int MinMaxPieces = 10;
        public const int MaxMaxPieces = 30;

        static int ClampMaxPieces(int n) => Mathf.Clamp(n, MinMaxPieces, MaxMaxPieces);
        static int ClampPieces(int n, int max) => Mathf.Clamp(n, MinPieces, ClampMaxPieces(max));
        static int ClampChoices(int n) => n >= 3 ? 3 : 2;
        // Width of the frame around each container of the machine
        const float SlotBorder = 0.12f;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("Options of the machine: 2 (left, right) or 3 (left, center, right)")]
        [SerializeField] int choices = 2;
        [Tooltip("Pieces of the first tower; each next one has one more, up to Max Pieces")]
        [SerializeField] int pieces = 3;
        [Tooltip("The most pieces a tower can have (10 to 30)")]
        [SerializeField] int maxPieces = 10;
        [SerializeField] int lives = 3;
        [Tooltip("The model is covered after Memory Seconds, at the start of each tower")]
        [SerializeField] bool memory;
        [SerializeField] float memorySeconds = 3;
        [Tooltip("Animation of the characters when they are stacked. Empty: a jump only")]
        [SerializeField] string stackAnim;
        [Tooltip("Seconds of the level (a config replaces it with its length of the level). 0: endless, it ends only " +
                 "without lives")]
        [SerializeField] float levelDuration = 60;

        [Header("Layout (local units of the stage: the view is 2 x CameraSize)")]
        [Tooltip("Extra space at the top of the view (the score and the lives are shown there)")]
        [SerializeField] float topMargin = 1.3f;
        [Tooltip("Space at the bottom of the view (the time left is shown there)")]
        [SerializeField] float bottomMargin = 0.9f;
        [Tooltip("Distance of each tower from the center of the view, as a part of half the view")]
        [SerializeField] float towerSpread = 0.3f;
        [Tooltip("Height of the band of the machine at the top (the containers of the pieces are fitted in it)")]
        [SerializeField] float machineHeight = 2f;
        [Tooltip("Space between the containers of the pieces of the machine")]
        [SerializeField] float slotGap = 0.6f;
        [Tooltip("With 3 options: how much higher the middle container is (part of the height of a container): a triangle")]
        [SerializeField] float middleRise = 0.45f;
        [Tooltip("Width / height of the box each piece is fitted in")]
        [SerializeField] float pieceAspect = 1.6f;
        [Tooltip("The tallest a piece of a tower is (short towers)")]
        [SerializeField] float maxPieceHeight = 1.3f;
        [Tooltip("The smallest a piece of a tower is (tall towers). A tower that doesn't fit under the machine goes " +
                 "down, out of the bottom of the view")]
        [SerializeField] float minPieceHeight = 0.6f;
        [Tooltip("How fast the towers go down to leave room for the next piece")]
        [SerializeField] float lowerSpeed = 4f;
        [Tooltip("Seconds a chosen piece takes to fall")]
        [SerializeField] float dropTime = 0.35f;
        [SerializeField] Color machineColor = new Color(0.33f, 0.38f, 0.55f);
        [SerializeField] Color slotColor = new Color(0.92f, 0.94f, 1f);
        [SerializeField] Color coverColor = new Color(0.45f, 0.5f, 0.72f);
        [SerializeField] Color timeColor = new Color(1f, 0.8f, 0.25f);
        [SerializeField] Color timeBackColor = new Color(0f, 0f, 0f, 0.35f);
        [Tooltip("The colored squares used when there are not enough pieces")]
        [SerializeField] Color[] squareColors = {
            new Color(0.95f, 0.35f, 0.35f), new Color(0.3f, 0.65f, 0.95f), new Color(0.35f, 0.8f, 0.4f),
            new Color(1f, 0.8f, 0.25f), new Color(0.7f, 0.45f, 0.9f), new Color(1f, 0.55f, 0.2f)
        };
        [SerializeField] int sortingOrder = 10;

        [Header("Rewards")]
        [Tooltip("Seconds of the celebration of a tower completed, before the next one")]
        [SerializeField] float towerDoneTime = 1.3f;
        [Tooltip("Seconds of the celebration when the time of the level is over")]
        [SerializeField] float rewardTime = 1.8f;
        [Tooltip("Seconds the pieces of the exploded towers are seen flying away when the game is lost")]
        [SerializeField] float loseTime = 1.8f;
        [SerializeField] int fireworks = 4;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        bool defaultsKept;
        TowerDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new TowerDesign {
                choices = ClampChoices(choices),
                pieces = ClampPieces(pieces, maxPieces),
                maxPieces = ClampMaxPieces(maxPieces),
                lives = lives,
                memory = memory,
                memorySeconds = memorySeconds,
                stackAnim = stackAnim
            };
        }

        static TowerDesign Design(MiniGameConfig config) => config.tower ??= new TowerDesign();

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            DescribeFigures(parts, "Pieza", config.obstacles, MaxKinds);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            TowerDesign d = Design(config);
            d.choices = ClampChoices(d.choices <= 0 ? defaults.choices : d.choices);
            d.maxPieces = ClampMaxPieces(d.maxPieces <= 0 ? defaults.maxPieces : d.maxPieces);
            d.pieces = ClampPieces(d.pieces <= 0 ? defaults.pieces : d.pieces, d.maxPieces);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.memorySeconds <= 0) d.memorySeconds = defaults.memorySeconds;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.TileWin, MiniGameEffect.Crash, MiniGameEffect.Explosion };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            TowerDesign d = Design(config);
            settings.Choice("Piezas que ofrece la máquina", new[] { "Jugar con 2", "Jugar con 3" }, new[] { "2", "3" },
                () => ClampChoices(d.choices).ToString(), v => d.choices = v == "3" ? 3 : 2);
            settings.Range("Piezas de la primera torre", MinPieces, MaxMaxPieces, 1, () => d.pieces,
                v => d.pieces = ClampPieces(Mathf.RoundToInt(v), d.maxPieces));
            // Lowering the most: the first tower is never bigger
            settings.Range("Máximo de piezas de una torre", MinMaxPieces, MaxMaxPieces, 1,
                () => ClampMaxPieces(d.maxPieces), v => {
                    d.maxPieces = ClampMaxPieces(Mathf.RoundToInt(v));
                    d.pieces = ClampPieces(d.pieces, d.maxPieces);
                });
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Choice("Modo memoria", new[] { "No: el modelo se ve siempre", "Sí: el modelo se tapa" },
                new[] { "no", "si" }, () => d.memory ? "si" : "no", v => d.memory = v == "si");
            settings.Number("Segundos para memorizar (modo memoria)", () => d.memorySeconds,
                v => { if (v > 0) d.memorySeconds = Mathf.Max(0.5f, v); });
            settings.Animation("Animación de los personajes al apilarse", "Solo un salto", () => d.stackAnim, v => d.stackAnim = v);
        }

        public override bool UsesCharacterAnims => false;
        protected override bool OneBackgroundByDefault => true;

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            TowerDesign d = config.tower ?? new TowerDesign();
            choices = ClampChoices(d.choices > 0 ? d.choices : defaults.choices);
            maxPieces = ClampMaxPieces(d.maxPieces > 0 ? d.maxPieces : defaults.maxPieces);
            pieces = ClampPieces(d.pieces > 0 ? d.pieces : defaults.pieces, maxPieces);
            lives = d.lives > 0 ? d.lives : defaults.lives;
            memory = d.memory;
            memorySeconds = d.memorySeconds > 0 ? d.memorySeconds : defaults.memorySeconds;
            stackAnim = d.stackAnim;
            levelDuration = Mathf.Max(0, config.levelDuration);
            figures = CopyFigures(config.obstacles);
            background.BackgroundId = config.backgroundId;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
        }

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.levelDuration = levelDuration;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.tower = new TowerDesign {
                choices = ClampChoices(choices),
                pieces = ClampPieces(pieces, maxPieces),
                maxPieces = ClampMaxPieces(maxPieces),
                lives = lives,
                memory = memory,
                memorySeconds = memorySeconds,
                stackAnim = stackAnim
            };
            config.obstacles = CopyFigures(figures);
            config.Normalize();
            return config;
        }

        // --- Play ---

        // A kind of piece: a figure of the config, or a colored square (source null)
        class Kind
        {
            public MiniGameObstacle source;
            public Color color;
        }

        // A piece drawn: in the model, offered by the machine, falling, or stacked
        class Piece
        {
            public int kind;
            public MiniGameFigure figure;
            public Vector2 position;
            // Height of its box (the box is pieceAspect times wider)
            public float size;
            public float jump;            // > 0: it jumps
            // Falling from the machine
            public bool moving;
            public Vector2 from, to;
            public float fromSize, toSize;
            public float t;
            public Action onLanded;
            // A wrong one, bouncing off the tower and leaving the view
            public bool rejected;
            public Vector2 velocity;
            public float angle, spin;
        }

        class Slot
        {
            public Vector2 center;
            public Vector2 size;
            public SpriteRenderer shape;
            public SpriteRenderer frame;
            public Piece piece;
            public float pulse;
        }

        enum Phase { Preview, Choosing, Dropping, Waiting, TowerDone, Reward, Ending }

        // The box the figures are fitted in, before their size (Piece.size)
        Vector2 UnitBox => new Vector2(pieceAspect, 1);

        readonly List<Kind> kinds = new List<Kind>();
        readonly List<int> model = new List<int>();
        readonly List<Piece> modelPieces = new List<Piece>();
        readonly List<Piece> stacked = new List<Piece>();
        readonly List<Piece> loose = new List<Piece>();   // falling or bouncing away
        readonly List<SpriteRenderer> covers = new List<SpriteRenderer>();
        readonly List<Slot> slots = new List<Slot>();

        Transform board;
        SpriteRenderer timeBack, timeFill;
        Vector2 timeBarCenter;
        Vector2 timeBarSize;

        float modelX, stackX, machineX, machineBottom, groundY, pieceHeight;
        Phase phase;
        float phaseTime;
        float playTime;
        float choiceStart;
        float waitUntil;
        Action afterWait;
        int towerSize;
        // How much both towers went down, so the place of the next piece stays under the machine
        float towerShift;
        int towersDone;
        int step;          // the next piece of the model to stack
        int streak;
        int livesLeft;
        int bonus;
        int fireworksLeft;
        float nextFirework;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            ClearLists();

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);

            board = new GameObject("TowerBoard").transform;
            board.SetParent(stage.Content, false);
            CreateKinds();
            CreateLayout();

            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            bonus = 0;
            streak = 0;
            towersDone = 0;
            playTime = 0;
            ResetScore();
            StartTower();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            ClearLists();
            hearts.Clear();
        }

        void ClearLists()
        {
            kinds.Clear();
            model.Clear();
            modelPieces.Clear();
            stacked.Clear();
            loose.Clear();
            covers.Clear();
            slots.Clear();
        }

        // The figures of the config, then colored squares up to MinKinds
        void CreateKinds()
        {
            foreach (MiniGameObstacle f in figures)
                if (f != null && !string.IsNullOrEmpty(FigureId(f)) && kinds.Count < MaxKinds)
                    kinds.Add(new Kind { source = f });
            for (int i = 0; kinds.Count < MinKinds; i++)
                kinds.Add(new Kind {
                    color = squareColors != null && squareColors.Length > 0
                        ? squareColors[i % squareColors.Length] : Color.HSVToRGB(i / 6f, 0.6f, 0.95f)
                });
        }

        // The model left of the center and the tower being built right of it (nothing drawn under them), the machine
        // centered over the tower being built (its slots at the same distance from it, so every piece falls the same
        // way) and the bar of the time left at the bottom
        void CreateLayout()
        {
            float half = stage.CameraSize;
            float top = half - topMargin;
            float bottom = -half + bottomMargin;
            modelX = -half * TowerSpread;
            stackX = half * TowerSpread;
            machineX = stackX;
            groundY = bottom + 0.15f;

            // The machine: a container (frame and inside) per option, side by side at the same distance from the
            // center of the tower being built; with 3, the middle one higher (a triangle)
            int n = ClampChoices(choices);
            const float border = SlotBorder;
            float gap = Mathf.Max(0.1f, slotGap);
            float slotHeight = machineHeight - 0.5f;
            // As wide as fits between the center of the tower and the right side of the view
            float room = half - 0.2f - machineX - border;
            float fitting = n == 3 ? (room - gap) / 1.5f : room - gap * 0.5f;
            float slotWidth = Mathf.Max(0.5f, Mathf.Min(slotHeight * pieceAspect * 0.9f, fitting));
            float rowY = top - 0.25f - slotHeight * 0.5f;
            float rise = n == 3 ? slotHeight * Mathf.Clamp(middleRise, 0, 1) : 0;
            float sideX = n == 3 ? slotWidth + gap : (slotWidth + gap) * 0.5f;
            List<Vector2> centers = n == 3
                ? new List<Vector2> { new Vector2(machineX - sideX, rowY - rise), new Vector2(machineX, rowY),
                                      new Vector2(machineX + sideX, rowY - rise) }
                : new List<Vector2> { new Vector2(machineX - sideX, rowY), new Vector2(machineX + sideX, rowY) };
            machineBottom = rowY - rise - slotHeight * 0.5f - border;
            for (int i = 0; i < n; i++) {
                Slot s = new Slot { center = centers[i], size = new Vector2(slotWidth, slotHeight) };
                s.frame = Shape("SlotFrame_" + (i + 1), s.center, s.size + Vector2.one * border * 2, machineColor, sortingOrder);
                s.shape = Shape("Slot_" + (i + 1), s.center, s.size, slotColor, sortingOrder + 1);
                slots.Add(s);
            }


            timeBarSize = new Vector2(half * 2 - 1.2f, 0.26f);
            timeBarCenter = new Vector2(0, -half + bottomMargin * 0.45f);
            timeBack = Shape("TimeBack", timeBarCenter, timeBarSize, timeBackColor, sortingOrder + 60);
            timeFill = Shape("TimeLeft", timeBarCenter, timeBarSize, timeColor, sortingOrder + 61);
            bool timed = levelDuration > 0;
            timeBack.gameObject.SetActive(timed);
            timeFill.gameObject.SetActive(timed);
        }

        SpriteRenderer Shape(string name, Vector2 center, Vector2 size, Color color, int order)
        {
            return MiniGameShapes.Create(board, name, stage.ContainerSprite, new Vector3(center.x, center.y, 0), size, color, order);
        }

        float TowerSpread => Mathf.Clamp(towerSpread, 0.1f, 0.6f);

        // The highest a tower reaches before it goes down: a little under the machine
        float TowerTop => machineBottom - 0.4f;

        // Height of the box of the pieces of a tower of towerSize pieces: as tall as fits under the machine (even if
        // every piece filled its whole box), but never smaller than minPieceHeight (then the tower goes down as it
        // grows), and as wide as fits between the two towers
        float PieceHeightFor(int size)
        {
            float half = stage.CameraSize;
            float room = TowerTop - groundY;
            float byWidth = Mathf.Min(half - 0.6f, half * TowerSpread * 2 - 0.3f) / pieceAspect;
            float fitting = Mathf.Max(Mathf.Min(minPieceHeight, maxPieceHeight), room / Mathf.Max(1, size));
            return Mathf.Min(maxPieceHeight, byWidth, fitting);
        }

        // Both towers go down (smoothly) while the next piece wouldn't fit under the machine: the next place, with
        // the height of its piece, stays in view
        void LowerTowers(float dt)
        {
            int upTo = Mathf.Min(step + 1, modelPieces.Count);
            float top = groundY;
            for (int i = 0; i < upTo; i++)
                top += DrawnHeight(modelPieces[i], pieceHeight);
            float target = Mathf.Max(0, top - TowerTop);
            towerShift = Mathf.MoveTowards(towerShift, target,
                Mathf.Max(0.5f, Mathf.Abs(target - towerShift) * lowerSpeed) * dt);
        }

        // Real height of what the piece draws at that size (its box while nothing is drawn yet)
        static float DrawnHeight(Piece p, float size)
        {
            MiniGameFigure f = p.figure;
            if (f == null || !f.HasVisibleHeight) return size;
            return (f.VisibleTop - f.VisibleBottom) * Mathf.Max(MiniGameFigure.MinScale, f.scale * size);
        }

        // From the lowest point of what the piece draws up to its pivot, at that size
        static float BottomToPivot(Piece p, float size)
        {
            MiniGameFigure f = p.figure;
            if (f == null || !f.HasVisibleHeight) return size * 0.5f;
            return -f.VisibleBottom * Mathf.Max(MiniGameFigure.MinScale, f.scale * size);
        }

        // Where the piece of that place of a tower stands: on top of the real heights of the pieces below. Both towers
        // use the heights of the model, so they always match
        float BaseY(int index)
        {
            float y = groundY - towerShift;
            for (int i = 0; i < index && i < modelPieces.Count; i++)
                y += DrawnHeight(modelPieces[i], pieceHeight);
            return y;
        }

        Vector2 StackPosition(Piece p, float x, int index) =>
            new Vector2(x, BaseY(index) + BottomToPivot(p, pieceHeight));

        // --- Towers ---

        void StartTower()
        {
            foreach (Piece p in modelPieces) DestroyPiece(p);
            foreach (Piece p in stacked) DestroyPiece(p);
            foreach (SpriteRenderer c in covers) if (c != null) Destroy(c.gameObject);
            modelPieces.Clear();
            stacked.Clear();
            covers.Clear();
            ClearOptions();

            towerSize = ClampPieces(pieces + towersDone, maxPieces);
            towerShift = 0;
            pieceHeight = PieceHeightFor(towerSize);
            CreateModel();
            step = 0;
            if (memory) {
                phase = Phase.Preview;
                phaseTime = 0;
                return;
            }
            BeginChoice();
        }

        // A random tower: never the same piece three times in a row
        void CreateModel()
        {
            model.Clear();
            int k = kinds.Count;
            for (int i = 0; i < towerSize; i++) {
                int next = Random.Range(0, k);
                int c = model.Count;
                if (c >= 2 && model[c - 1] == next && model[c - 2] == next)
                    next = (next + 1 + Random.Range(0, k - 1)) % k;
                model.Add(next);
            }
            for (int i = 0; i < towerSize; i++) {
                Piece p = CreatePiece(model[i], sortingOrder + 10);
                p.size = pieceHeight;
                modelPieces.Add(p);
                p.position = StackPosition(p, modelX, i);
                SpriteRenderer cover = Shape("Cover_" + (i + 1), p.position, Vector2.one, coverColor, sortingOrder + 40);
                cover.gameObject.SetActive(false);
                covers.Add(cover);
            }
            PlaceTowers();
        }

        // The pieces of both towers (and the covers of the model) on top of each other, by the real heights of the
        // pieces: they change while their drawings load
        void PlaceTowers()
        {
            for (int i = 0; i < modelPieces.Count; i++) {
                Piece p = modelPieces[i];
                float bottom = BaseY(i);
                p.position = new Vector2(modelX, bottom + BottomToPivot(p, pieceHeight));
                if (i < covers.Count && covers[i] != null) {
                    float h = DrawnHeight(p, pieceHeight);
                    covers[i].transform.localPosition = new Vector3(modelX, bottom + h * 0.5f, 0);
                    covers[i].transform.localScale = new Vector3(pieceHeight * pieceAspect * 0.95f, Mathf.Max(0.05f, h * 0.96f), 1);
                }
            }
            for (int i = 0; i < stacked.Count; i++)
                stacked[i].position = StackPosition(stacked[i], stackX, i);
        }

        Piece CreatePiece(int kind, int order)
        {
            Kind k = kinds[kind];
            Piece p = new Piece { kind = kind };
            p.figure = MiniGameFigure.Create(stage, k.source, "Piece", board, k.color, 1, charactersScale, objectsScale, order);
            p.figure.PlayAnim(null);
            return p;
        }

        void DestroyPiece(Piece p)
        {
            if (p?.figure?.pivot != null) Destroy(p.figure.pivot.gameObject);
        }

        // --- The machine offers the options ---

        // The machine is filled with the next pieces of the model (as many as it has slots, or the ones left),
        // shuffled. It is filled again only once every one of them was stacked
        void BeginChoice()
        {
            ClearOptions();
            int count = Mathf.Min(slots.Count, towerSize - step);
            List<int> next = new List<int>();
            for (int i = 0; i < count; i++) next.Add(model[step + i]);
            next = Shuffled(next);
            // Fewer pieces than slots (the end of a tower): in random slots
            List<int> slotOrder = Shuffled(new List<int> { 0, 1, 2 }.GetRange(0, slots.Count));
            for (int i = 0; i < count; i++)
                FillSlot(slotOrder[i], next[i]);
            Choose();
        }

        void FillSlot(int index, int kind)
        {
            Slot s = slots[index];
            DestroyPiece(s.piece);
            Piece p = CreatePiece(kind, sortingOrder + 20);
            p.position = s.center;
            // The same size as the pieces of the towers
            p.size = pieceHeight;
            s.piece = p;
            s.pulse = 1;
        }

        // The next pick (its points count the time from now)
        void Choose()
        {
            phase = Phase.Choosing;
            choiceStart = Time.time;
        }

        bool MachineEmpty()
        {
            foreach (Slot s in slots)
                if (s.piece != null) return false;
            return true;
        }

        static List<int> Shuffled(IEnumerable<int> values)
        {
            List<int> list = new List<int>(values);
            for (int i = list.Count - 1; i > 0; i--) {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        void ClearOptions()
        {
            foreach (Slot s in slots) {
                DestroyPiece(s.piece);
                s.piece = null;
            }
        }

        // The key of a side, or touching an option. -1: none
        int PickedSlot()
        {
            int n = slots.Count;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) return 0;
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) return n - 1;
            if (n == 3 && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))) return 1;
            if (!Input.GetMouseButtonDown(0) || !stage.ScreenToStage(Input.mousePosition, out Vector3 point)) return -1;
            for (int i = 0; i < n; i++) {
                Slot s = slots[i];
                if (Mathf.Abs(point.x - s.center.x) <= s.size.x * 0.5f && Mathf.Abs(point.y - s.center.y) <= s.size.y * 0.5f)
                    return i;
            }
            return -1;
        }

        void Pick(int index)
        {
            Slot slot = slots[index];
            Piece p = slot.piece;
            if (p == null) return;
            slot.piece = null;
            loose.Add(p);
            p.figure.SetSortingOrder(sortingOrder + 30);
            // On top of the tower being built
            Vector2 target = StackPosition(p, stackX, step);
            if (p.kind == model[step]) {
                int points = MiniGameScoring.TowerPiece(Time.time - choiceStart, streak);
                streak++;
                bonus += points;
                SetScore(bonus);
                Drop(p, target, pieceHeight, () => OnStacked(p, points));
            } else {
                Drop(p, target, pieceHeight, () => OnRejected(p, index));
            }
            phase = Phase.Dropping;
        }

        void Drop(Piece p, Vector2 to, float size, Action onLanded)
        {
            p.moving = true;
            p.t = 0;
            p.from = p.position;
            p.to = to;
            p.fromSize = p.size;
            p.toSize = size;
            p.onLanded = onLanded;
        }

        // The right piece on the tower: points where it landed, and the next pick (the machine filled again once it
        // is empty, or the tower is done)
        void OnStacked(Piece p, int points)
        {
            // Landed after the time was over: it only stays on the tower
            bool goesOn = phase == Phase.Dropping;
            loose.Remove(p);
            stacked.Add(p);
            p.figure.SetSortingOrder(sortingOrder + 10);
            p.jump = 1;
            if (!string.IsNullOrEmpty(stackAnim)) p.figure.PlayAnim(stackAnim);
            Vector3 at = p.figure.pivot.position;
            stage.PlayEffect(MiniGameEffect.TileWin, at, p.size);
            ReportPointsWon(points, at);
            // Its place in the model is uncovered
            if (step < covers.Count && covers[step] != null) covers[step].gameObject.SetActive(false);
            if (step < modelPieces.Count) modelPieces[step].jump = 1;
            step++;
            if (!goesOn) return;
            if (step >= towerSize) {
                StartTowerDone();
                return;
            }
            if (MachineEmpty()) BeginChoice();
            else Choose();
        }

        // The wrong piece bounces off the top of the tower and leaves the view; a life is lost, and the same piece
        // comes back to its slot of the machine
        void OnRejected(Piece p, int slot)
        {
            p.rejected = true;
            float side = Random.value < 0.5f ? -1 : 1;
            p.velocity = new Vector2(side * Random.Range(2.5f, 4f), Random.Range(4f, 6f));
            p.spin = -side * Random.Range(300f, 500f);
            stage.PlayEffect(MiniGameEffect.Crash, p.figure.pivot.position, p.size);
            // Landed after the time was over: no life is lost
            if (phase != Phase.Dropping) return;
            streak = 0;
            livesLeft--;
            hearts.Show(livesLeft);
            if (livesLeft <= 0) {
                phase = Phase.Ending;
                phaseTime = 0;
                ExplodeTowers();
                return;
            }
            int kind = p.kind;
            Wait(0.45f, () => {
                FillSlot(slot, kind);
                Choose();
            });
        }

        void Wait(float seconds, Action then)
        {
            phase = Phase.Waiting;
            waitUntil = Time.time + seconds;
            afterWait = then;
        }

        // --- Celebrations ---

        void StartTowerDone()
        {
            phase = Phase.TowerDone;
            phaseTime = 0;
            int points = MiniGameScoring.TowerDonePerPiece * towerSize;
            bonus += points;
            SetScore(bonus);
            ReportPointsWon(points, board.TransformPoint(new Vector3(stackX, (BaseY(0) + BaseY(towerSize)) * 0.5f, 0)));
            for (int i = 0; i < stacked.Count; i++) {
                stacked[i].jump = 1 + i * 0.08f;
                if (!string.IsNullOrEmpty(stackAnim)) stacked[i].figure.PlayAnim(stackAnim);
            }
            foreach (Piece p in modelPieces) p.jump = 1;
            foreach (SpriteRenderer c in covers) if (c != null) c.gameObject.SetActive(false);
            fireworksLeft = Mathf.Max(1, fireworks / 2);
            nextFirework = 0.1f;
        }

        void StartReward()
        {
            ClearOptions();
            phase = Phase.Reward;
            phaseTime = 0;
            fireworksLeft = Mathf.Max(0, fireworks);
            nextFirework = 0.15f;
            foreach (Piece p in stacked) p.jump = 1;
        }

        // A burst over a random piece of the towers
        void Firework(MiniGameEffect effect)
        {
            List<Piece> all = new List<Piece>(stacked);
            all.AddRange(modelPieces);
            if (all.Count == 0) return;
            Piece p = all[Random.Range(0, all.Count)];
            stage.PlayEffect(effect, p.figure.pivot.position, p.size);
        }

        // --- Update ---

        void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.deltaTime;
            phaseTime += dt;
            hearts.Tick(dt);

            bool timeRuns = phase == Phase.Preview || phase == Phase.Choosing || phase == Phase.Dropping || phase == Phase.Waiting;
            if (timeRuns) {
                playTime += dt;
                if (levelDuration > 0 && playTime >= levelDuration) {
                    StartReward();
                    return;
                }
            }
            UpdateTimeBar();

            switch (phase) {
                case Phase.Preview:
                    if (phaseTime >= memorySeconds) {
                        CoverModel();
                        BeginChoice();
                    }
                    break;
                case Phase.Choosing:
                    int picked = PickedSlot();
                    if (picked >= 0) Pick(picked);
                    break;
                case Phase.Waiting:
                    if (Time.time >= waitUntil) {
                        Action then = afterWait;
                        afterWait = null;
                        then?.Invoke();
                    }
                    break;
                case Phase.TowerDone:
                    if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                        fireworksLeft--;
                        nextFirework += 0.25f;
                        Firework(MiniGameEffect.TileWin);
                    }
                    if (phaseTime >= towerDoneTime) {
                        towersDone++;
                        StartTower();
                    }
                    break;
                case Phase.Reward:
                    if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                        fireworksLeft--;
                        nextFirework += Mathf.Max(0.1f, (rewardTime - 0.5f) / Mathf.Max(1, fireworks));
                        Firework(Random.value < 0.5f ? MiniGameEffect.Explosion : MiniGameEffect.TileWin);
                    }
                    if (phaseTime >= rewardTime) {
                        Finish(true);
                        return;
                    }
                    break;
                case Phase.Ending:
                    // The pieces of the towers are seen flying away before the end
                    if (phaseTime >= loseTime) {
                        Finish();
                        return;
                    }
                    break;
            }

            // Once the towers exploded, their pieces fly on their own
            if (phase != Phase.Ending) {
                LowerTowers(dt);
                PlaceTowers();
            }
            foreach (Piece p in modelPieces) Animate(p, dt);
            foreach (Piece p in stacked) Animate(p, dt);
            foreach (Slot s in slots) AnimateSlot(s, dt);
            for (int i = loose.Count - 1; i >= 0; i--) Animate(loose[i], dt);
        }

        // Game lost: every piece of both towers explodes and flies away to any side, spinning
        void ExplodeTowers()
        {
            foreach (SpriteRenderer c in covers) if (c != null) c.gameObject.SetActive(false);
            List<Piece> all = new List<Piece>(modelPieces);
            all.AddRange(stacked);
            int effects = 0;
            foreach (Piece p in Shuffled(all)) {
                if (p.figure == null || p.figure.pivot == null) continue;
                p.jump = 0;
                p.rejected = true;
                // Any direction, more often up (it falls back with the gravity of Animate)
                float angle = Random.Range(-40f, 220f) * Mathf.Deg2Rad;
                p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(5f, 10f);
                p.spin = Random.Range(-700f, 700f);
                if (effects++ < 12) stage.PlayEffect(MiniGameEffect.Explosion, p.figure.pivot.position, p.size);
            }
        }

        static List<Piece> Shuffled(List<Piece> list)
        {
            for (int i = list.Count - 1; i > 0; i--) {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        void CoverModel()
        {
            for (int i = step; i < covers.Count; i++)
                if (covers[i] != null) covers[i].gameObject.SetActive(true);
        }

        void UpdateTimeBar()
        {
            if (levelDuration <= 0 || timeFill == null) return;
            float left = Mathf.Clamp01(1 - playTime / levelDuration);
            float width = timeBarSize.x * left;
            timeFill.transform.localScale = new Vector3(Mathf.Max(0.001f, width), timeBarSize.y, 1);
            timeFill.transform.localPosition = new Vector3(timeBarCenter.x - (timeBarSize.x - width) * 0.5f, timeBarCenter.y, 0);
        }

        void AnimateSlot(Slot s, float dt)
        {
            if (s.shape == null) return;
            s.pulse = Mathf.Max(0, s.pulse - dt * 4);
            float k = 1 + s.pulse * 0.06f;
            s.shape.transform.localScale = new Vector3(s.size.x * k, s.size.y * k, 1);
            if (s.frame != null) {
                Vector2 framed = s.size + Vector2.one * SlotBorder * 2;
                s.frame.transform.localScale = new Vector3(framed.x * k, framed.y * k, 1);
            }
            if (s.piece != null) Animate(s.piece, dt);
        }

        void Animate(Piece p, float dt)
        {
            if (p.figure == null || p.figure.pivot == null) return;
            if (p.moving) {
                p.t = Mathf.Min(1, p.t + dt / Mathf.Max(0.05f, dropTime));
                // Sideways at once, down faster and faster (it falls)
                float side = 1 - (1 - p.t) * (1 - p.t);
                p.position = new Vector2(Mathf.Lerp(p.from.x, p.to.x, side), Mathf.Lerp(p.from.y, p.to.y, p.t * p.t));
                p.size = Mathf.Lerp(p.fromSize, p.toSize, p.t);
                if (p.t >= 1) {
                    p.moving = false;
                    Action landed = p.onLanded;
                    p.onLanded = null;
                    landed?.Invoke();
                }
            } else if (p.rejected) {
                p.velocity.y -= 18 * dt;
                p.position += p.velocity * dt;
                p.angle += p.spin * dt;
                if (p.position.y < -stage.CameraSize - 3) {
                    loose.Remove(p);
                    DestroyPiece(p);
                    return;
                }
            }

            p.figure.Fit(UnitBox, p.figure.configScale);
            p.figure.pivot.localScale = Vector3.one * Mathf.Max(MiniGameFigure.MinScale, p.figure.scale * p.size);
            float jumpY = 0;
            if (p.jump > 0) {
                float before = p.jump;
                p.jump = Mathf.Max(0, p.jump - dt * 3);
                // A jump starts once it gets under 1 (more than 1: it waits, the waves of the celebrations)
                if (p.jump < 1) jumpY = Mathf.Sin((1 - p.jump) * Mathf.PI) * p.size * 0.25f;
                if (before > 0 && p.jump <= 0 && !string.IsNullOrEmpty(stackAnim)) p.figure.PlayAnim(null);
            }
            p.figure.pivot.localPosition = new Vector3(p.position.x, p.position.y + jumpY, 0);
            p.figure.pivot.localRotation = Quaternion.Euler(0, 0, p.angle);
        }
    }
}
