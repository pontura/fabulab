using System;
using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MiniGames.Tower
{
    // Tower game: on the left, a model tower; on the right, a machine that offers 2 or 3 pieces (left / right, or
    // left / center / right) over an empty tower. The model has to be copied from the bottom up: the key of a side
    // (or touching the piece) drops that piece. The right one is stacked (points by speed, times the streak); a wrong
    // one bounces off the tower and is lost with a life. A tower completed: a bonus, and the next one has one more
    // piece. Memory mode: the model is shown a few seconds at the start of each tower, then covered (each piece
    // stacked uncovers its place). The time of the level over: won. Without lives: lost.
    // The pieces are the obstacles of the config (characters or objects); with fewer than MinKinds, colored squares
    // are added. The wrong options are taken first from the pieces of the model, so they can't be told apart at sight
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
        public const int MaxPieces = 10;

        static int ClampPieces(int n) => Mathf.Clamp(n, MinPieces, MaxPieces);
        static int ClampChoices(int n) => n >= 3 ? 3 : 2;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("Options of the machine: 2 (left, right) or 3 (left, center, right)")]
        [SerializeField] int choices = 2;
        [Tooltip("Pieces of the first tower; each next one has one more (2 to 10)")]
        [SerializeField] int pieces = 3;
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
        [SerializeField] float machineHeight = 2f;
        [Tooltip("Width / height of the box each piece is fitted in")]
        [SerializeField] float pieceAspect = 1.6f;
        [Tooltip("The tallest a piece of a tower is (short towers)")]
        [SerializeField] float maxPieceHeight = 1.3f;
        [Tooltip("Seconds a chosen piece takes to fall")]
        [SerializeField] float dropTime = 0.35f;
        [SerializeField] Color machineColor = new Color(0.33f, 0.38f, 0.55f);
        [SerializeField] Color slotColor = new Color(0.92f, 0.94f, 1f);
        [SerializeField] Color groundColor = new Color(0.3f, 0.24f, 0.2f, 0.9f);
        [SerializeField] Color coverColor = new Color(0.45f, 0.5f, 0.72f);
        [Tooltip("Behind the piece of the model that comes next")]
        [SerializeField] Color nextColor = new Color(1f, 0.85f, 0.3f, 0.6f);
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
                pieces = ClampPieces(pieces),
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
            d.pieces = ClampPieces(d.pieces <= 0 ? defaults.pieces : d.pieces);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.memorySeconds <= 0) d.memorySeconds = defaults.memorySeconds;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.TileWin, MiniGameEffect.Crash, MiniGameEffect.Explosion };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            TowerDesign d = Design(config);
            settings.Choice("Piezas que ofrece la máquina", new[] { "Jugar con 2", "Jugar con 3" }, new[] { "2", "3" },
                () => ClampChoices(d.choices).ToString(), v => d.choices = v == "3" ? 3 : 2);
            settings.Range("Piezas de la primera torre", MinPieces, MaxPieces, 1, () => d.pieces,
                v => d.pieces = ClampPieces(Mathf.RoundToInt(v)));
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
            pieces = ClampPieces(d.pieces > 0 ? d.pieces : defaults.pieces);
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
                pieces = ClampPieces(pieces),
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
        SpriteRenderer nextMarker;
        SpriteRenderer timeBack, timeFill;
        Vector2 timeBarCenter;
        Vector2 timeBarSize;

        float modelX, stackX, groundY, pieceHeight, optionHeight;
        Phase phase;
        float phaseTime;
        float playTime;
        float choiceStart;
        float waitUntil;
        Action afterWait;
        int towerSize;
        int towersDone;
        int step;          // the next piece of the model to stack
        int streak;
        int livesLeft;
        int bonus;
        bool modelCovered;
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

        // The model on the left half, the machine and the tower being built on the right half, the grounds under both
        // towers and the bar of the time left at the bottom
        void CreateLayout()
        {
            float half = stage.CameraSize;
            float top = half - topMargin;
            float bottom = -half + bottomMargin;
            modelX = -half * 0.5f;
            stackX = half * 0.5f;
            groundY = bottom + 0.3f;
            float columnWidth = half - 0.4f;

            // The machine, with a slot per option
            float machineCenterY = top - machineHeight * 0.5f;
            Shape("Machine", new Vector2(stackX, machineCenterY), new Vector2(columnWidth, machineHeight), machineColor, sortingOrder);
            int n = ClampChoices(choices);
            const float gap = 0.25f;
            float slotWidth = (columnWidth - gap * (n + 1)) / n;
            float slotHeight = machineHeight - gap * 2;
            for (int i = 0; i < n; i++) {
                Slot s = new Slot {
                    center = new Vector2(stackX + (i - (n - 1) * 0.5f) * (slotWidth + gap), machineCenterY),
                    size = new Vector2(slotWidth, slotHeight)
                };
                s.shape = Shape("Slot_" + (i + 1), s.center, s.size, slotColor, sortingOrder + 1);
                slots.Add(s);
            }
            // The options keep the proportions of the pieces of the towers (same box, another size)
            optionHeight = Mathf.Min(slotHeight * 0.8f, slotWidth * 0.85f / pieceAspect);

            foreach (float x in new[] { modelX, stackX })
                Shape("Ground", new Vector2(x, groundY - 0.12f), new Vector2(columnWidth * 0.8f, 0.24f), groundColor, sortingOrder);

            nextMarker = Shape("Next", Vector2.zero, Vector2.one, nextColor, sortingOrder + 2);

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

        // Height of the pieces of a tower of towerSize pieces: as tall as fits under the machine (and in the column)
        float PieceHeightFor(int size)
        {
            float half = stage.CameraSize;
            float machineBottom = half - topMargin - machineHeight;
            float room = machineBottom - 0.4f - groundY;
            float byWidth = (half - 0.6f) / pieceAspect;
            return Mathf.Min(maxPieceHeight, byWidth, room / Mathf.Max(1, size));
        }

        Vector2 StackPosition(float x, int index) => new Vector2(x, groundY + pieceHeight * (index + 0.5f));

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

            towerSize = ClampPieces(pieces + towersDone);
            pieceHeight = PieceHeightFor(towerSize);
            CreateModel();
            step = 0;
            modelCovered = false;
            if (memory) {
                phase = Phase.Preview;
                phaseTime = 0;
                return;
            }
            BeginChoice();
        }

        // A random tower: never the same piece three times in a row. With enough kinds, at least as many different
        // ones as there are options (the wrong options are taken from them)
        void CreateModel()
        {
            model.Clear();
            int k = kinds.Count;
            int wanted = Mathf.Min(k, ClampChoices(choices), towerSize);
            for (int attempt = 0; attempt < 20; attempt++) {
                model.Clear();
                for (int i = 0; i < towerSize; i++) {
                    int next = Random.Range(0, k);
                    int c = model.Count;
                    if (c >= 2 && model[c - 1] == next && model[c - 2] == next)
                        next = (next + 1 + Random.Range(0, k - 1)) % k;
                    model.Add(next);
                }
                if (new HashSet<int>(model).Count >= wanted) break;
            }
            for (int i = 0; i < towerSize; i++) {
                Piece p = CreatePiece(model[i], sortingOrder + 10);
                p.position = StackPosition(modelX, i);
                p.size = pieceHeight;
                modelPieces.Add(p);
                SpriteRenderer cover = Shape("Cover_" + (i + 1), p.position,
                    new Vector2(pieceHeight * pieceAspect * 0.95f, pieceHeight * 0.92f), coverColor, sortingOrder + 40);
                cover.gameObject.SetActive(false);
                covers.Add(cover);
            }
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

        // The right piece in a random slot; the wrong ones are other pieces of the model first, then any other kind
        void BeginChoice()
        {
            ClearOptions();
            int right = model[step];
            List<int> wrong = new List<int>();
            foreach (int kind in Shuffled(new HashSet<int>(model)))
                if (kind != right) wrong.Add(kind);
            for (int kind = 0; kind < kinds.Count; kind++)
                if (kind != right && !wrong.Contains(kind)) wrong.Add(kind);
            int rightSlot = Random.Range(0, slots.Count);
            int w = 0;
            for (int i = 0; i < slots.Count; i++) {
                int kind = i == rightSlot ? right : wrong[Mathf.Min(w++, wrong.Count - 1)];
                Piece p = CreatePiece(kind, sortingOrder + 20);
                p.position = slots[i].center;
                p.size = optionHeight;
                slots[i].piece = p;
                slots[i].pulse = 1;
            }
            phase = Phase.Choosing;
            choiceStart = Time.time;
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
            ClearOptions();
            loose.Add(p);
            p.figure.SetSortingOrder(sortingOrder + 30);
            Vector2 target = StackPosition(stackX, step);
            if (p.kind == model[step]) {
                int points = MiniGameScoring.TowerPiece(Time.time - choiceStart, streak);
                streak++;
                bonus += points;
                SetScore(bonus);
                Drop(p, target, pieceHeight, () => OnStacked(p, points));
            } else {
                Drop(p, target, pieceHeight, () => OnRejected(p));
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

        // The right piece on the tower: points where it landed, and the next one (or the tower is done)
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
            BeginChoice();
        }

        // The wrong piece bounces off the top of the tower and leaves the view; a life is lost
        void OnRejected(Piece p)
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
                return;
            }
            // The same piece again, the options shuffled
            Wait(0.45f, BeginChoice);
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
            ReportPointsWon(points, board.TransformPoint(StackPosition(stackX, towerSize / 2)));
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
                    // The wrong piece is seen leaving before the end
                    if (phaseTime >= 0.9f) {
                        Finish();
                        return;
                    }
                    break;
            }

            foreach (Piece p in modelPieces) Animate(p, dt);
            foreach (Piece p in stacked) Animate(p, dt);
            foreach (Slot s in slots) AnimateSlot(s, dt);
            for (int i = loose.Count - 1; i >= 0; i--) Animate(loose[i], dt);
            UpdateNextMarker();
        }

        void CoverModel()
        {
            modelCovered = true;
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

        // Behind the piece of the model that comes next (pulsing). Hidden while there is nothing to choose
        void UpdateNextMarker()
        {
            if (nextMarker == null) return;
            bool show = (phase == Phase.Choosing || phase == Phase.Dropping || phase == Phase.Waiting) && step < towerSize;
            nextMarker.gameObject.SetActive(show);
            if (!show) return;
            Vector2 at = StackPosition(modelX, step);
            // Under the piece of the model; over its cover once the model is covered
            nextMarker.sortingOrder = modelCovered ? sortingOrder + 41 : sortingOrder + 2;
            float pulse = 1 + Mathf.Sin(Time.time * 6) * 0.04f;
            nextMarker.transform.localPosition = new Vector3(at.x, at.y, 0);
            nextMarker.transform.localScale = new Vector3(pieceHeight * pieceAspect * pulse, pieceHeight * 0.96f * pulse, 1);
        }

        void AnimateSlot(Slot s, float dt)
        {
            if (s.shape == null) return;
            s.pulse = Mathf.Max(0, s.pulse - dt * 4);
            float k = 1 + s.pulse * 0.06f;
            s.shape.transform.localScale = new Vector3(s.size.x * k, s.size.y * k, 1);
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
