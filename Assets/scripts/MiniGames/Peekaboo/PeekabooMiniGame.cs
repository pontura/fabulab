using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Peekaboo
{
    // Hide and seek: figures come out of hiding places (4, 6 or 9: bushes, or an object) for a while. The goods
    // (PeekabooDesign.goods) have to be touched before they hide: points. The bad ones (the obstacles of the config)
    // never: touching one takes a life. A good one that hides without being touched takes a life too. Without lives
    // the game is over; with a level time, it is won when it is over. Score: the goods touched, the faster the more
    // (MiniGameScoring.Peeked). A touched figure does its animation (hitAnim / badHitAnim) for touchedStay, then hides
    public class PeekabooMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("What comes out (a config replaces them)")]
        [Tooltip("To touch: a character or an object each one")]
        [SerializeField] List<MiniGameObstacle> goods = new List<MiniGameObstacle>();
        [Tooltip("Not to touch: a character or an object each one")]
        [SerializeField] List<MiniGameObstacle> bads = new List<MiniGameObstacle>();
        [Tooltip("Minigame editor: slots of each kind (to touch, not to touch)")]
        [SerializeField] int editorSlots = 4;
        [Tooltip("The hiding place: an object. Empty: a bush drawn by the game")]
        [SerializeField] string coverObjectId;

        static readonly int[] HoleCounts = { 4, 6, 9 };

        static int ClampHoles(int n)
        {
            int best = HoleCounts[0];
            foreach (int h in HoleCounts)
                if (Mathf.Abs(h - n) < Mathf.Abs(best - n)) best = h;
            return best;
        }

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("4, 6 or 9")]
        [SerializeField] int holes = 6;
        [SerializeField] int lives = 3;
        [Tooltip("Seconds a figure stays out")]
        [SerializeField] float upTime = 1.6f;
        [Tooltip("Seconds between one figure coming out and the next one")]
        [SerializeField] float spawnInterval = 1.1f;
        [Tooltip("Percentage of the figures that are not to touch")]
        [SerializeField] float badPercent = 25;
        [Tooltip("Difficulty at the end of the curve (1 = it doesn't grow). Difficulty 2: they come out twice as often and for half the time")]
        [SerializeField] float maxDifficulty = 2f;
        [SerializeField] float difficultyTime = 60;
        [Tooltip("Animation of the characters to touch when they are touched. Empty: idle")]
        [SerializeField] string hitAnim;
        [Tooltip("Animation of the characters not to touch when they are touched. Empty: idle")]
        [SerializeField] string badHitAnim;
        [Tooltip("Seconds a figure stays out after it is touched (doing its animation), before it hides")]
        [SerializeField] float touchedStay = 1;

        [Header("Layout")]
        [SerializeField] float viewMargin = 0.4f;
        [Tooltip("Extra space at the top of the view (the score and the lives are shown there)")]
        [SerializeField] float topMargin = 1.2f;
        [Tooltip("Height of the hiding place, part of the height of a cell")]
        [SerializeField] float coverHeight = 0.45f;
        [Tooltip("Size of the figures, part of the size of a cell")]
        [SerializeField] float figureFill = 0.7f;
        [Tooltip("Seconds a figure takes to come out, and to hide")]
        [SerializeField] float popTime = 0.2f;
        [SerializeField] Color bushColor = new Color(0.25f, 0.6f, 0.3f);
        [SerializeField] Color placeholderGoodColor = new Color(0.35f, 0.8f, 0.4f);
        [SerializeField] Color placeholderBadColor = new Color(0.9f, 0.35f, 0.3f);
        [SerializeField] int sortingOrder = 10;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        [Header("Level")]
        [Tooltip("Seconds of the level: when it is over the game is won. 0 = endless (it ends without lives)")]
        [SerializeField] float levelDuration = 0;

        bool defaultsKept;
        PeekabooDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;
        string charactersAnim;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new PeekabooDesign {
                holes = holes,
                lives = lives,
                upTime = upTime,
                spawnInterval = spawnInterval,
                badPercent = badPercent,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                coverObjectId = coverObjectId,
                hitAnim = hitAnim,
                badHitAnim = badHitAnim
            };
        }

        static PeekabooDesign Design(MiniGameConfig config)
        {
            PeekabooDesign d = config.peekaboo ??= new PeekabooDesign();
            d.goods ??= new List<MiniGameObstacle>();
            return d;
        }

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            PeekabooDesign d = Design(config);
            parts.Object("Escondite (vacío: un arbusto)", () => d.coverObjectId, id => d.coverObjectId = id);
            DescribeFigures(parts, "Para tocar", d.goods, editorSlots);
            DescribeFigures(parts, "No tocar", config.obstacles, editorSlots);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            PeekabooDesign d = Design(config);
            d.holes = ClampHoles(d.holes <= 0 ? defaults.holes : d.holes);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.upTime <= 0) d.upTime = defaults.upTime;
            if (d.spawnInterval <= 0) d.spawnInterval = defaults.spawnInterval;
            if (d.badPercent == 0) d.badPercent = defaults.badPercent;
            if (d.maxDifficulty <= 0) d.maxDifficulty = defaults.maxDifficulty;
            if (d.difficultyTime <= 0) d.difficultyTime = defaults.difficultyTime;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.Crash, MiniGameEffect.Grab };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            PeekabooDesign d = Design(config);
            string[] counts = { "4", "6", "9" };
            settings.Choice("Cantidad de escondites", counts, counts,
                () => ClampHoles(d.holes > 0 ? d.holes : holes).ToString(),
                v => { if (int.TryParse(v, out int n)) d.holes = ClampHoles(n); });
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Segundos que se quedan afuera", () => d.upTime, v => { if (v > 0) d.upTime = Mathf.Max(0.3f, v); });
            settings.Number("Segundos entre una y otra", () => d.spawnInterval, v => { if (v > 0) d.spawnInterval = Mathf.Max(0.2f, v); });
            settings.Range("Porcentaje de figuras para no tocar", 0, 100, 1,
                () => Mathf.Max(0, d.badPercent), v => d.badPercent = v > 0 ? Mathf.Min(100, v) : -1);
            settings.Number("Dificultad final (1 = no aumenta, 2 = el doble)", () => d.maxDifficulty, v => { if (v > 0) d.maxDifficulty = Mathf.Max(1, v); });
            settings.Number("Segundos hasta la dificultad final", () => d.difficultyTime, v => { if (v > 0) d.difficultyTime = v; });
            settings.Animation("Animación al tocar uno correcto", "Quieto", () => d.hitAnim, v => d.hitAnim = v);
            settings.Animation("Animación al tocar uno incorrecto", "Quieto", () => d.badHitAnim, v => d.badHitAnim = v);
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            PeekabooDesign d = config.peekaboo ?? new PeekabooDesign();
            holes = ClampHoles(d.holes > 0 ? d.holes : defaults.holes);
            lives = d.lives > 0 ? d.lives : defaults.lives;
            upTime = d.upTime > 0 ? d.upTime : defaults.upTime;
            spawnInterval = d.spawnInterval > 0 ? d.spawnInterval : defaults.spawnInterval;
            badPercent = d.badPercent == 0 ? defaults.badPercent : Mathf.Clamp(d.badPercent, 0, 100);
            maxDifficulty = d.maxDifficulty > 0 ? Mathf.Max(1, d.maxDifficulty) : defaults.maxDifficulty;
            difficultyTime = d.difficultyTime > 0 ? d.difficultyTime : defaults.difficultyTime;
            coverObjectId = d.coverObjectId;
            hitAnim = d.hitAnim;
            badHitAnim = d.badHitAnim;
            goods = CopyFigures(d.goods);
            bads = CopyFigures(config.obstacles);
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            charactersAnim = config.charactersAnim;
        }

        // Only the default animation: the ones of the touches are of its own (hitAnim, badHitAnim)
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
            config.peekaboo = new PeekabooDesign {
                goods = CopyFigures(goods),
                holes = ClampHoles(holes),
                lives = lives,
                upTime = upTime,
                spawnInterval = spawnInterval,
                badPercent = badPercent > 0 ? badPercent : -1,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                coverObjectId = coverObjectId,
                hitAnim = hitAnim,
                badHitAnim = badHitAnim
            };
            config.obstacles = CopyFigures(bads);
            config.Normalize();
            return config;
        }

        // --- Play ---

        enum State { Empty, Rising, Up, Hiding }

        class Hole
        {
            public Transform root;      // at the bottom center of the cell
            public Vector2 center;      // of the cell
            public Vector2 size;        // of the cell
            public MiniGameFigure cover;
            public MiniGameFigure figure;
            public bool good;
            public bool touched;
            public State state;
            public float t;             // 0..1 of rising / hiding; seconds while up
            public float stay;          // seconds it stays up
            public float shake;         // > 0: the cover shakes
            public float outTime;       // seconds since it began to come out (the score of a touch)
            public float window;        // seconds it is out if nobody touches it
        }

        class PooledFigure
        {
            public MiniGameFigure figure;
            public bool good;
        }

        readonly List<Hole> holeList = new List<Hole>();
        readonly List<PooledFigure> pool = new List<PooledFigure>();
        int livesLeft;
        float spawnTimer;
        float playTime;
        int bonus;
        int lastHole = -1;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            holeList.Clear();
            pool.Clear();

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);

            CreateHoles();
            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            spawnTimer = 0.8f;
            playTime = 0;
            bonus = 0;
            lastHole = -1;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            holeList.Clear();
            pool.Clear();
            hearts.Clear();
        }

        void CreateHoles()
        {
            int n = ClampHoles(holes);
            int cols = n == 4 ? 2 : 3;
            int rows = n / cols;
            float half = stage.CameraSize;
            Vector2 area = new Vector2(half * 2 - viewMargin * 2, half * 2 - viewMargin * 2 - topMargin);
            Vector2 cell = new Vector2(area.x / cols, area.y / rows);
            float bottom = -half + viewMargin;
            for (int row = 0; row < rows; row++) {
                for (int col = 0; col < cols; col++) {
                    Vector2 center = new Vector2((col - (cols - 1) * 0.5f) * cell.x, bottom + (rows - 1 - row + 0.5f) * cell.y);
                    // The lower rows in front
                    holeList.Add(CreateHole(center, cell, sortingOrder + row * 10));
                }
            }
        }

        Hole CreateHole(Vector2 center, Vector2 cell, int order)
        {
            Hole h = new Hole { center = center, size = cell };
            h.root = new GameObject("PeekabooHole").transform;
            h.root.SetParent(stage.Content, false);
            float coverH = cell.y * Mathf.Clamp(coverHeight, 0.2f, 0.8f);
            h.root.localPosition = new Vector3(center.x, center.y - cell.y * 0.5f + coverH * 0.5f, 0);
            SortingGroup group = h.root.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = order;

            float coverW = cell.x * 0.9f;
            if (!string.IsNullOrEmpty(coverObjectId)) {
                h.cover = MiniGameFigure.Create(stage, new MiniGameObstacle { objectId = coverObjectId }, "Cover", h.root,
                    bushColor, 1, 1, 1, 2);
                h.cover.pivot.localPosition = Vector3.zero;
            } else {
                Transform bush = new GameObject("Bush").transform;
                bush.SetParent(h.root, false);
                SortingGroup bushGroup = bush.gameObject.AddComponent<SortingGroup>();
                bushGroup.sortingOrder = 2;
                Color dark = Color.Lerp(bushColor, Color.black, 0.2f);
                float r = coverH;
                MiniGameShapes.Create(bush, "Left", MiniGameShapes.Circle, new Vector3(-coverW * 0.3f, -coverH * 0.1f, 0), new Vector2(coverW * 0.45f, r), dark, 0);
                MiniGameShapes.Create(bush, "Right", MiniGameShapes.Circle, new Vector3(coverW * 0.3f, -coverH * 0.1f, 0), new Vector2(coverW * 0.45f, r), dark, 0);
                MiniGameShapes.Create(bush, "Middle", MiniGameShapes.Circle, new Vector3(0, coverH * 0.1f, 0), new Vector2(coverW * 0.55f, r * 1.1f), bushColor, 1);
                MiniGameShapes.Create(bush, "Base", MiniGameShapes.RoundedSquare, new Vector3(0, -coverH * 0.3f, 0), new Vector2(coverW, coverH * 0.45f), bushColor, 1);
            }
            return h;
        }

        float CoverHeight(Hole h) => h.size.y * Mathf.Clamp(coverHeight, 0.2f, 0.8f);
        Vector2 FigureBox(Hole h) => new Vector2(h.size.x, h.size.y) * figureFill;

        void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.deltaTime;
            playTime += dt;
            hearts.Tick(dt);

            foreach (Hole h in holeList) {
                if (h.cover != null) h.cover.Fit(new Vector2(h.size.x * 0.9f, CoverHeight(h)));
                UpdateHole(h, dt);
                if (!IsPlaying) return;
            }
            Spawn(dt);
            Touch();
            if (!IsPlaying) return;

            SetScore(bonus);
            if (levelDuration > 0 && playTime >= levelDuration)
                Finish(true);
        }

        float Difficulty => Mathf.Lerp(1, Mathf.Max(1, maxDifficulty), difficultyTime > 0 ? playTime / difficultyTime : 1);

        void Spawn(float dt)
        {
            spawnTimer -= dt;
            if (spawnTimer > 0) return;
            spawnTimer = spawnInterval / Difficulty;

            List<int> free = new List<int>();
            for (int i = 0; i < holeList.Count; i++)
                if (holeList[i].state == State.Empty && i != lastHole) free.Add(i);
            if (free.Count == 0) return;
            int index = free[Random.Range(0, free.Count)];
            lastHole = index;

            bool hasGoods = goods.Count > 0, hasBads = bads.Count > 0;
            bool bad = hasBads && badPercent > 0 && (!hasGoods || Random.value * 100 < badPercent);
            MiniGameObstacle source = null;
            if (bad) source = bads[Random.Range(0, bads.Count)];
            else if (hasGoods) source = goods[Random.Range(0, goods.Count)];

            Hole h = holeList[index];
            h.figure = Get(source, !bad, h);
            h.good = !bad;
            h.touched = false;
            h.state = State.Rising;
            h.t = 0;
            h.stay = upTime / Difficulty;
            h.outTime = 0;
            h.window = popTime + h.stay;
            h.figure.SetActive(true);
            h.figure.PlayAnim(charactersAnim);
            h.shake = 1;
            PlaceFigure(h, 0);
        }

        MiniGameFigure Get(MiniGameObstacle source, bool good, Hole h)
        {
            string key = MiniGameFigure.KeyOf(source);
            PooledFigure free = pool.Find(p => !p.figure.active && p.figure.key == key && p.good == good);
            if (free == null) {
                free = new PooledFigure {
                    figure = MiniGameFigure.Create(stage, source, good ? "Good" : "Bad", h.root,
                        good ? placeholderGoodColor : placeholderBadColor, 1, charactersScale, objectsScale, 1),
                    good = good
                };
                pool.Add(free);
            }
            free.figure.pivot.SetParent(h.root, false);
            return free.figure;
        }

        void UpdateHole(Hole h, float dt)
        {
            if (h.shake > 0) h.shake = Mathf.Max(0, h.shake - dt * 4);
            Transform coverT = h.cover != null ? h.cover.pivot : h.root.Find("Bush");
            if (coverT != null)
                coverT.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(h.shake * Mathf.PI * 4) * 6 * h.shake);

            if (h.state == State.Empty || h.figure == null) return;
            if (!h.touched) h.outTime += dt;
            h.figure.Fit(FigureBox(h), h.figure.configScale);
            switch (h.state) {
                case State.Rising:
                    h.t = Mathf.Min(1, h.t + dt / Mathf.Max(0.01f, popTime));
                    PlaceFigure(h, EaseOut(h.t));
                    if (h.t >= 1) { h.state = State.Up; h.t = 0; }
                    break;
                case State.Up:
                    h.t += dt;
                    PlaceFigure(h, 1);
                    if (h.t >= h.stay) StartHiding(h);
                    break;
                case State.Hiding:
                    h.t = Mathf.Min(1, h.t + dt / Mathf.Max(0.01f, popTime));
                    PlaceFigure(h, 1 - h.t);
                    if (h.t >= 1) OnHidden(h);
                    break;
            }
        }

        static float EaseOut(float t) => 1 - (1 - t) * (1 - t);

        // out01: 0 = hidden behind the cover (small), 1 = out
        void PlaceFigure(Hole h, float out01)
        {
            MiniGameFigure f = h.figure;
            float coverH = CoverHeight(h);
            float boxH = FigureBox(h).y;
            // Out: its center over the cover, its lower part behind it
            float upY = coverH * 0.2f + boxH * 0.35f;
            float downY = -coverH * 0.2f;
            f.pivot.localPosition = new Vector3(0, Mathf.Lerp(downY, upY, out01), 0);
            float s = Mathf.Max(MiniGameFigure.MinScale, f.scale * Mathf.Lerp(0.3f, 1, out01));
            f.pivot.localScale = Vector3.one * s;
        }

        void StartHiding(Hole h)
        {
            h.state = State.Hiding;
            h.t = 0;
        }

        void OnHidden(Hole h)
        {
            bool escaped = h.good && !h.touched;
            h.figure.SetActive(false);
            h.figure = null;
            h.state = State.Empty;
            if (escaped) LoseLife(h.root.position);
        }

        void Touch()
        {
            if (!Input.GetMouseButtonDown(0) || !stage.ScreenToStage(Input.mousePosition, out Vector3 point))
                return;
            foreach (Hole h in holeList) {
                if (h.figure == null || h.touched || h.state == State.Hiding || h.state == State.Empty) continue;
                if (Mathf.Abs(point.x - h.center.x) > h.size.x * 0.5f || Mathf.Abs(point.y - h.center.y) > h.size.y * 0.5f)
                    continue;
                h.touched = true;
                Vector3 at = h.figure.pivot.position;
                // Out (all the way) doing its animation for a while, then it hides
                h.state = State.Up;
                h.t = 0;
                h.stay = Mathf.Max(0, touchedStay);
                h.shake = 1;
                if (h.good) {
                    stage.PlayEffect(MiniGameEffect.Grab, at, h.figure.scale);
                    // The faster, the more points
                    int points = MiniGameScoring.Peeked(h.outTime / Mathf.Max(0.01f, h.window));
                    bonus += points;
                    ReportPointsWon(points, at);
                    h.figure.PlayAnim(hitAnim);
                } else {
                    stage.PlayEffect(MiniGameEffect.Crash, at, h.figure.scale);
                    h.figure.PlayAnim(badHitAnim);
                    LoseLife(at);
                }
                return;
            }
        }

        void LoseLife(Vector3 at)
        {
            livesLeft--;
            hearts.Show(livesLeft);
            if (livesLeft <= 0)
                Finish();
        }
    }
}
