using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Simon
{
    // Sequence game: 3 to 6 figures on colored pads. They show a sequence (each one jumps and its pad lights up) and it
    // has to be repeated touching them; each round it is one longer. A mistake takes a life and the same sequence is
    // shown again; without lives the game is over. Reaching the length that wins: a reward and the game is won.
    // Score: each right touch, by its speed (MiniGameScoring.SequenceTap), and each sequence repeated right, much more
    // (MiniGameScoring.SequenceStep per step)
    public class SimonMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("Figures (a config replaces them)")]
        [Tooltip("Pad 1, 2... a character or an object each one. A pad without one shows only its color")]
        [SerializeField] List<MiniGameObstacle> figures = new List<MiniGameObstacle>();

        public const int MinButtons = 3;
        public const int MaxButtons = 6;

        static int ClampButtons(int n) => Mathf.Clamp(n, MinButtons, MaxButtons);

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("3 to 6")]
        [SerializeField] int buttonCount = 4;
        [SerializeField] int lives = 3;
        [Tooltip("Seconds each step of the sequence is shown")]
        [SerializeField] float showTime = 0.7f;
        [Tooltip("Length of the sequence that wins the game (0 = endless)")]
        [SerializeField] int winLength = 8;
        [Tooltip("Animation of the characters when they are shown or touched. Empty: a jump only")]
        [SerializeField] string showAnim;

        [Header("Pads")]
        [SerializeField] Color[] padColors = {
            new Color(0.95f, 0.35f, 0.35f), new Color(0.3f, 0.65f, 0.95f), new Color(0.35f, 0.8f, 0.4f),
            new Color(1f, 0.8f, 0.25f), new Color(0.7f, 0.45f, 0.9f), new Color(1f, 0.55f, 0.2f)
        };
        [Tooltip("How dark a pad is while it is off (0: its color, 1: black)")]
        [SerializeField] float offDarken = 0.45f;
        [Tooltip("Distance from the edges of the view to the pads")]
        [SerializeField] float viewMargin = 0.5f;
        [Tooltip("Extra space at the top of the view (the score and the lives are shown there)")]
        [SerializeField] float topMargin = 1.2f;
        [Tooltip("Space between the pads, part of the size of a pad")]
        [SerializeField] float gap = 0.15f;
        [Tooltip("Part of the pad the figure takes (1: all of it)")]
        [SerializeField] float figureFill = 0.75f;
        [Tooltip("Seconds between the end of a sequence and the next one")]
        [SerializeField] float roundPause = 0.8f;
        [Tooltip("Seconds a pad stays lit when it is touched")]
        [SerializeField] float touchLight = 0.25f;
        [SerializeField] int sortingOrder = 10;

        [Header("Reward (the length that wins reached)")]
        [SerializeField] float rewardTime = 1.8f;
        [SerializeField] int fireworks = 4;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        bool defaultsKept;
        SimonDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new SimonDesign {
                buttonCount = buttonCount,
                lives = lives,
                showTime = showTime,
                winLength = winLength,
                showAnim = showAnim
            };
        }

        static SimonDesign Design(MiniGameConfig config) => config.simon ??= new SimonDesign();

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            // Always the most pads there can be: the game uses the first ones
            DescribeFigures(parts, "Figura", config.obstacles, MaxButtons);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            SimonDesign d = Design(config);
            d.buttonCount = ClampButtons(d.buttonCount <= 0 ? defaults.buttonCount : d.buttonCount);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.showTime <= 0) d.showTime = defaults.showTime;
            if (d.winLength == 0) d.winLength = defaults.winLength > 0 ? defaults.winLength : -1;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.Crash, MiniGameEffect.Explosion, MiniGameEffect.TileWin };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            SimonDesign d = Design(config);
            List<string> counts = new List<string>();
            for (int i = MinButtons; i <= MaxButtons; i++) counts.Add(i.ToString());
            settings.Choice("Cantidad de figuras", counts.ToArray(), counts.ToArray(),
                () => ClampButtons(d.buttonCount > 0 ? d.buttonCount : buttonCount).ToString(),
                v => { if (int.TryParse(v, out int n)) d.buttonCount = ClampButtons(n); });
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Segundos que se muestra cada paso", () => d.showTime, v => { if (v > 0) d.showTime = Mathf.Max(0.2f, v); });
            // 0 is the default: endless is saved as a negative number
            settings.Number("Largo de la secuencia para ganar (0 = sin fin)",
                () => Mathf.Max(0, d.winLength), v => d.winLength = v >= 1 ? Mathf.RoundToInt(v) : -1);
            settings.Animation("Animación de los personajes al mostrarse", "Solo un salto", () => d.showAnim, v => d.showAnim = v);
        }

        public override bool UsesCharacterAnims => false;
        protected override bool OneBackgroundByDefault => true;

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            SimonDesign d = config.simon ?? new SimonDesign();
            buttonCount = ClampButtons(d.buttonCount > 0 ? d.buttonCount : defaults.buttonCount);
            lives = d.lives > 0 ? d.lives : defaults.lives;
            showTime = d.showTime > 0 ? d.showTime : defaults.showTime;
            winLength = d.winLength == 0 ? defaults.winLength : Mathf.Max(0, d.winLength);
            showAnim = d.showAnim;
            figures = CopyFigures(config.obstacles);
            background.BackgroundId = config.backgroundId;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
        }

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.simon = new SimonDesign {
                buttonCount = ClampButtons(buttonCount),
                lives = lives,
                showTime = showTime,
                winLength = winLength > 0 ? winLength : -1,
                showAnim = showAnim
            };
            config.obstacles = CopyFigures(figures);
            config.Normalize();
            return config;
        }

        // --- Play ---

        class Pad
        {
            public Transform root;
            public SpriteRenderer shape;
            public MiniGameFigure figure;
            public Color color;
            public Vector2 center;
            public float size;
            public float light;      // > 0: lit (1 = fully)
            public float lightUntil;
            public float jump;       // > 0: the figure jumps
        }

        enum Phase { Waiting, Showing, Input, Reward }

        readonly List<Pad> pads = new List<Pad>();
        readonly List<int> sequence = new List<int>();
        Phase phase;
        float phaseTime;
        int step;            // showing: the step lit now; input: the next one to touch
        bool stepLit;
        float nextAt;
        int livesLeft;
        int bonus;
        // When the last right touch was (or when the sequence ended being shown): the score of the next one
        float lastTapAt;
        int fireworksLeft;
        float nextFirework;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            pads.Clear();
            sequence.Clear();

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);

            CreatePads();
            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            bonus = 0;
            ResetScore();
            AddStep();
            Wait(1f);
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            pads.Clear();
            hearts.Clear();
        }

        void CreatePads()
        {
            int n = ClampButtons(buttonCount);
            // 3: a row; 4: 2 x 2; 5 and 6: 3 per row
            int cols = n == 4 ? 2 : 3;
            int rows = Mathf.CeilToInt(n / (float)cols);
            float half = stage.CameraSize;
            float width = half * 2 - viewMargin * 2;
            float height = half * 2 - viewMargin * 2 - topMargin;
            float centerY = -topMargin * 0.5f;
            float size = Mathf.Min(width / (cols + (cols - 1) * gap), height / (rows + (rows - 1) * gap));
            float stepSize = size * (1 + gap);
            for (int i = 0; i < n; i++) {
                int row = i / cols;
                int col = i % cols;
                int inRow = row == rows - 1 ? n - row * cols : cols;
                Vector2 center = new Vector2((col - (inRow - 1) * 0.5f) * stepSize, centerY + ((rows - 1) * 0.5f - row) * stepSize);
                pads.Add(CreatePad(i, center, size));
            }
        }

        Pad CreatePad(int index, Vector2 center, float size)
        {
            Pad p = new Pad { center = center, size = size };
            p.color = padColors != null && padColors.Length > 0 ? padColors[index % padColors.Length] : Color.HSVToRGB(index / 6f, 0.6f, 0.95f);
            p.root = new GameObject("SimonPad_" + (index + 1)).transform;
            p.root.SetParent(stage.Content, false);
            p.root.localPosition = new Vector3(center.x, center.y, 0);
            SortingGroup group = p.root.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;
            p.shape = MiniGameShapes.Create(p.root, "Pad", stage.ContainerSprite, Vector3.zero, Vector2.one * size, OffColor(p), 0);

            List<MiniGameObstacle> valid = figures.FindAll(f => f != null && !string.IsNullOrEmpty(FigureId(f)));
            if (index < valid.Count) {
                p.figure = MiniGameFigure.Create(stage, valid[index], "Figure", p.root, Color.white, 1, charactersScale,
                    objectsScale, 1);
                p.figure.pivot.localPosition = Vector3.zero;
                p.figure.PlayAnim(null);
            }
            return p;
        }

        Color OffColor(Pad p) => Color.Lerp(p.color, Color.black, Mathf.Clamp01(offDarken));

        void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.deltaTime;
            phaseTime += dt;
            foreach (Pad p in pads) Animate(p, dt);
            hearts.Tick(dt);

            switch (phase) {
                case Phase.Waiting:
                    if (Time.time >= nextAt) StartShowing();
                    break;
                case Phase.Showing:
                    UpdateShowing();
                    break;
                case Phase.Input:
                    UpdateInput();
                    break;
                case Phase.Reward:
                    UpdateReward();
                    break;
            }
        }

        void Wait(float seconds)
        {
            phase = Phase.Waiting;
            nextAt = Time.time + seconds;
        }

        // One more step: never the same pad three times in a row
        void AddStep()
        {
            int n = pads.Count;
            int next = Random.Range(0, n);
            int c = sequence.Count;
            if (c >= 2 && sequence[c - 1] == next && sequence[c - 2] == next)
                next = (next + 1 + Random.Range(0, n - 1)) % n;
            sequence.Add(next);
        }

        // --- The sequence shown ---

        void StartShowing()
        {
            phase = Phase.Showing;
            step = 0;
            stepLit = false;
            nextAt = Time.time;
        }

        void UpdateShowing()
        {
            if (Time.time < nextAt) return;
            if (stepLit) {
                // The gap between two steps
                stepLit = false;
                step++;
                nextAt = Time.time + showTime * 0.3f;
                return;
            }
            if (step >= sequence.Count) {
                phase = Phase.Input;
                step = 0;
                lastTapAt = Time.time;
                return;
            }
            Light(pads[sequence[step]], showTime * 0.7f);
            stepLit = true;
            nextAt = Time.time + showTime * 0.7f;
        }

        void Light(Pad p, float seconds)
        {
            p.light = 1;
            p.lightUntil = Time.time + seconds;
            p.jump = 1;
            if (p.figure != null && !string.IsNullOrEmpty(showAnim))
                p.figure.PlayAnim(showAnim);
        }

        // --- The player repeats it ---

        void UpdateInput()
        {
            if (!Input.GetMouseButtonDown(0) || !stage.ScreenToStage(Input.mousePosition, out Vector3 point))
                return;
            Pad touched = PadAt(point);
            if (touched == null) return;
            Light(touched, touchLight);
            if (pads.IndexOf(touched) == sequence[step]) {
                // By speed: the faster after the touch before, the more points
                int points = MiniGameScoring.SequenceTap(Time.time - lastTapAt);
                lastTapAt = Time.time;
                bonus += points;
                SetScore(bonus);
                ReportPointsWon(points, touched.root.position);
                step++;
                if (step >= sequence.Count) OnSequenceDone();
            } else {
                OnMistake(touched);
            }
        }

        Pad PadAt(Vector3 point)
        {
            foreach (Pad p in pads)
                if (Mathf.Abs(point.x - p.center.x) <= p.size * 0.5f && Mathf.Abs(point.y - p.center.y) <= p.size * 0.5f)
                    return p;
            return null;
        }

        void OnSequenceDone()
        {
            int points = MiniGameScoring.SequenceStep * sequence.Count;
            bonus += points;
            SetScore(bonus);
            // In the middle of the pads: the last one already shows the points of its touch
            Vector3 middle = Vector3.zero;
            foreach (Pad p in pads) middle += p.root.position;
            ReportPointsWon(points, middle / Mathf.Max(1, pads.Count));
            foreach (Pad p in pads)
                stage.PlayEffect(MiniGameEffect.TileWin, p.root.position, p.size * 0.5f);
            if (winLength > 0 && sequence.Count >= winLength) {
                StartReward();
                return;
            }
            AddStep();
            Wait(roundPause + touchLight);
        }

        void OnMistake(Pad touched)
        {
            stage.PlayEffect(MiniGameEffect.Crash, touched.root.position, touched.size * 0.5f);
            livesLeft--;
            hearts.Show(livesLeft);
            if (livesLeft <= 0) {
                Finish();
                return;
            }
            // The same sequence again
            Wait(roundPause + touchLight + 0.4f);
        }

        // --- Reward ---

        void StartReward()
        {
            phase = Phase.Reward;
            phaseTime = 0;
            fireworksLeft = Mathf.Max(0, fireworks);
            nextFirework = 0.15f;
        }

        void UpdateReward()
        {
            // The pads light up one after the other, round and round
            int index = Mathf.FloorToInt(phaseTime / 0.12f) % pads.Count;
            Pad p = pads[index];
            if (p.light < 0.5f) Light(p, 0.1f);
            if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                fireworksLeft--;
                nextFirework += Mathf.Max(0.1f, (rewardTime - 0.5f) / Mathf.Max(1, fireworks));
                Pad at = pads[Random.Range(0, pads.Count)];
                stage.PlayEffect(Random.value < 0.5f ? MiniGameEffect.Explosion : MiniGameEffect.TileWin, at.root.position, at.size * 0.6f);
            }
            if (phaseTime >= rewardTime)
                Finish(true);
        }

        // --- Animation ---

        void Animate(Pad p, float dt)
        {
            if (p.light > 0 && Time.time >= p.lightUntil)
                p.light = Mathf.Max(0, p.light - dt * 6);
            p.shape.color = Color.Lerp(OffColor(p), Color.Lerp(p.color, Color.white, 0.35f), p.light);
            float s = 1 + p.light * 0.08f;
            p.root.localScale = new Vector3(s, s, 1);

            if (p.figure == null) return;
            p.figure.Fit(Vector2.one * p.size * figureFill, p.figure.configScale);
            float jumpY = 0;
            if (p.jump > 0) {
                p.jump = Mathf.Max(0, p.jump - dt * 3);
                jumpY = Mathf.Sin((1 - p.jump) * Mathf.PI) * p.size * 0.15f;
                if (p.jump <= 0 && !string.IsNullOrEmpty(showAnim)) p.figure.PlayAnim(null);
            }
            p.figure.pivot.localPosition = new Vector3(0, jumpY, 0);
        }
    }
}
