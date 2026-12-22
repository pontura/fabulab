using System.Collections.Generic;
using BoardItems.Characters;
using MiniGames.Runner;
using MiniGames.Shooter;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Memotest
{
    // Memory game: the cards are face down in a grid that always fits in the view; touching one turns it. Two that
    // are a pair stay face up; two that are not turn back. Each pair is a character or an object (the obstacles of the
    // config, in order), 3 to 8 pairs. When every pair is found there is a reward and the game is won (the screen checks
    // the best score); with a level time, it is lost when the time is over.
    // Score: each pair found, more points the faster it is found (MiniGameScoring.PairFound)
    public class MemotestMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("Figures of the pairs (a config replaces them)")]
        [Tooltip("Pair 1, 2... a character or an object each one. A pair without one shows a colored square")]
        [SerializeField] List<MiniGameObstacle> figures = new List<MiniGameObstacle>();

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("3 to 8")]
        [SerializeField] int pairCount = 3;

        public const int MinPairs = 3;
        public const int MaxPairs = 8;

        static int ClampPairs(int pairs) => Mathf.Clamp(pairs, MinPairs, MaxPairs);
        [Tooltip("Seconds every card is shown face up when the game starts (0: none)")]
        [SerializeField] float previewTime = 1.5f;
        [Tooltip("Seconds two cards that are not a pair stay face up")]
        [SerializeField] float mismatchDelay = 0.8f;
        [SerializeField] Color cardBackColor = new Color(0.25f, 0.45f, 0.85f);
        [SerializeField] Color cardFrontColor = Color.white;
        [Tooltip("Animation of the characters of the cards. Empty: idle")]
        [SerializeField] string figuresAnim;
        [Tooltip("Animation of the characters of a pair when it is found. Empty: the one of the cards")]
        [SerializeField] string matchedAnim;

        [Header("Layout")]
        [Tooltip("Distance from the edges of the view to the cards")]
        [SerializeField] float viewMargin = 0.4f;
        [Tooltip("Extra space at the top of the view (the score is shown there)")]
        [SerializeField] float topMargin = 1f;
        [Tooltip("Space between the cards, part of the size of a card")]
        [SerializeField] float gap = 0.15f;
        [Tooltip("Width / height of the cards")]
        [SerializeField] float cardAspect = 0.8f;
        [Tooltip("Part of the card the figure takes (1: all of it)")]
        [SerializeField] float figureFill = 0.8f;
        [Tooltip("Border of the back of the cards, part of their size")]
        [SerializeField] float backBorder = 0.08f;
        [Tooltip("Seconds a card takes to turn")]
        [SerializeField] float flipTime = 0.25f;
        [SerializeField] int sortingOrder = 10;

        [Header("End of a round (every pair found): a reward, then new cards")]
        [Tooltip("Seconds of the reward: the cards jump one after the other, shine and there are fireworks")]
        [SerializeField] float rewardTime = 1.8f;
        [Tooltip("Seconds between the jump of a card and the next one")]
        [SerializeField] float rewardStagger = 0.08f;
        [Tooltip("Color the front of the cards shines with in the reward")]
        [SerializeField] Color rewardColor = new Color(1f, 0.84f, 0.3f);
        [Tooltip("Bursts of particles around the cards in the reward")]
        [SerializeField] int fireworks = 4;
        [Tooltip("Seconds a card takes to appear (new cards)")]
        [SerializeField] float appearTime = 0.3f;
        [Tooltip("Seconds between a new card appearing and the next one")]
        [SerializeField] float appearStagger = 0.05f;

        [Header("Level")]
        [Tooltip("Seconds to find every pair. 0 = no time")]
        [SerializeField] float levelDuration = 0;

        // The colors of the cards chosen in the config (UIPaletteColors), kept to be saved again. Empty: the defaults
        string cardBackColorName;
        string cardFrontColorName;

        // The inspector values, before any config is applied: the defaults of the values a config can leave at 0
        bool defaultsKept;
        MemotestDesign defaults;
        Color defaultBackColor;
        Color defaultFrontColor;
        // What a config has and this game does not use, kept to be saved again
        MiniGameConfig kept;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaultBackColor = cardBackColor;
            defaultFrontColor = cardFrontColor;
            defaults = new MemotestDesign {
                pairCount = pairCount,
                previewTime = previewTime,
                mismatchDelay = mismatchDelay,
                figuresAnim = figuresAnim,
                matchedAnim = matchedAnim
            };
        }

        static MemotestDesign Design(MiniGameConfig config)
        {
            return config.memotest ??= new MemotestDesign();
        }

        // The pairs as the editor shows them: one slot per pair, a character or an object each one (obstacles, in order)
        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            // Always the most pairs there can be: the game uses the first ones (as many as the number of pairs)
            for (int i = 0; i < MaxPairs; i++) {
                int index = i;
                parts.Figure("Par " + (i + 1),
                    () => index < config.obstacles.Count ? FigureId(config.obstacles[index]) : null,
                    () => index < config.obstacles.Count && config.obstacles[index].IsObject,
                    (id, isObject) => SetFigure(config, index, id, isObject));
            }
        }

        // An empty id removes it (the next pairs move up); after the last one, it is added after it
        static void SetFigure(MiniGameConfig config, int index, string id, bool isObject)
        {
            if (string.IsNullOrEmpty(id)) {
                if (index < config.obstacles.Count) config.obstacles.RemoveAt(index);
                return;
            }
            MiniGameObstacle figure = isObject ? new MiniGameObstacle { objectId = id } : new MiniGameObstacle { characterId = id };
            if (index < config.obstacles.Count) {
                // An object keeps its own scale
                if (isObject && config.obstacles[index].IsObject) figure.scale = config.obstacles[index].scale;
                config.obstacles[index] = figure;
            } else {
                config.obstacles.Add(figure);
            }
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            MemotestDesign d = Design(config);
            d.pairCount = ClampPairs(d.pairCount <= 0 ? defaults.pairCount : d.pairCount);
            if (d.previewTime == 0) d.previewTime = defaults.previewTime;
            if (d.mismatchDelay <= 0) d.mismatchDelay = defaults.mismatchDelay;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.TileWin, MiniGameEffect.Explosion };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            MemotestDesign d = Design(config);
            List<string> counts = new List<string>();
            for (int i = MinPairs; i <= MaxPairs; i++) counts.Add(i.ToString());
            settings.Choice("Cantidad de pares", counts.ToArray(), counts.ToArray(),
                () => ClampPairs(d.pairCount > 0 ? d.pairCount : pairCount).ToString(),
                v => { if (int.TryParse(v, out int n)) d.pairCount = ClampPairs(n); });
            // 0 is the default: no preview is saved as a negative number
            settings.Number("Segundos mostrando las cartas al empezar (0 = no se muestran)",
                () => Mathf.Max(0, d.previewTime), v => d.previewTime = v > 0 ? v : -1);
            settings.Number("Segundos antes de dar vuelta las cartas que no son par",
                () => d.mismatchDelay, v => { if (v > 0) d.mismatchDelay = Mathf.Max(0.1f, v); });
            settings.Color("Color del dorso de las cartas", UIPaletteColors.DefaultLabel, () => d.cardBackColor, v => d.cardBackColor = v);
            settings.Color("Color del frente de las cartas", UIPaletteColors.DefaultLabel, () => d.cardFrontColor, v => d.cardFrontColor = v);
            settings.Animation("Animación de los personajes de las cartas", "Quieto", () => d.figuresAnim, v => d.figuresAnim = v);
            settings.Animation("Animación al encontrar el par", "La de las cartas", () => d.matchedAnim, v => d.matchedAnim = v);
        }

        // Its animations are in its own settings: the general ones of the characters are hidden
        public override bool UsesCharacterAnims => false;
        protected override bool OneBackgroundByDefault => true;

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            MemotestDesign d = config.memotest ?? new MemotestDesign();
            pairCount = ClampPairs(d.pairCount > 0 ? d.pairCount : defaults.pairCount);
            previewTime = d.previewTime == 0 ? defaults.previewTime : Mathf.Max(0, d.previewTime);
            mismatchDelay = d.mismatchDelay > 0 ? d.mismatchDelay : defaults.mismatchDelay;
            cardBackColorName = d.cardBackColor;
            cardFrontColorName = d.cardFrontColor;
            cardBackColor = UIPaletteColors.TryGet(cardBackColorName, out Color back) ? back : defaultBackColor;
            cardFrontColor = UIPaletteColors.TryGet(cardFrontColorName, out Color front) ? front : defaultFrontColor;
            figuresAnim = d.figuresAnim;
            matchedAnim = d.matchedAnim;
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            figures = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in config.obstacles)
                figures.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
        }

        float charactersScale = 1;
        float objectsScale = 1;

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = base.GetConfig();
            // What it does not use, as it came
            if (kept != null) {
                config.startBackgroundId = kept.startBackgroundId;
                config.endBackgroundId = kept.endBackgroundId;
                config.grabbableObjectId = kept.grabbableObjectId;
                config.parallaxObjectIds = new List<string>(kept.parallaxObjectIds ?? new List<string>());
                config.playerScale = kept.playerScale;
                config.charactersAnim = kept.charactersAnim;
                config.playerHitAnim = kept.playerHitAnim;
                config.characterHitAnim = kept.characterHitAnim;
                config.othersOnCrashAnim = kept.othersOnCrashAnim;
                config.runner = kept.runner?.Clone();
                config.shooter = kept.shooter?.Clone();
            }
            config.backgroundId = background.BackgroundId;
            config.levelDuration = levelDuration;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.memotest = new MemotestDesign {
                pairCount = ClampPairs(pairCount),
                previewTime = previewTime > 0 ? previewTime : -1,
                mismatchDelay = mismatchDelay,
                cardBackColor = cardBackColorName,
                cardFrontColor = cardFrontColorName,
                figuresAnim = figuresAnim,
                matchedAnim = matchedAnim
            };
            foreach (MiniGameObstacle o in figures)
                if (!string.IsNullOrEmpty(FigureId(o)))
                    config.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            config.Normalize();
            return config;
        }

        // --- Play ---

        class Card
        {
            public int pair;
            public Transform root;           // scaled in X to turn it
            public SpriteRenderer front;
            public SpriteRenderer back;
            public SpriteRenderer backInner;
            public Transform figure;         // pivot at the center of what it draws, fitted to the card
            public Transform figureContent;
            public CharacterManager character;
            public bool isObject;
            public float figureScale = 1;
            public int measuredRenderers = -1;
            public Vector2 center;
            public Vector2 size;
            public bool faceUp;              // what it shows (or is turning to)
            public bool showingFront;
            public float flip = 1;           // 0..1 while turning
            public bool matched;
            public int pairPoints;           // the points of its pair, given once it shows its figure
            public float pulse;              // > 0: the bounce of a pair found
            public float appear = 1;         // 0..1: it grows when it is dealt (and shrinks when it leaves)
            public float appearDelay;
            public float rewardDelay;        // the reward: when it jumps
            public bool rewarded;
            public float jump;               // > 0: the jump of the reward
            public float glow;               // > 0: the front shines (reward)
        }

        enum Phase { Playing, Reward }

        readonly List<Card> cards = new List<Card>();
        // Pairs found whose last card is still turning: celebrated once it shows its figure
        readonly List<Card[]> turningPairs = new List<Card[]>();
        Card first;
        Card second;
        float hideAt;          // when the 2 that are not a pair turn back
        float previewUntil;    // the cards are dealt and shown until then
        bool previewing;
        bool roundDone;        // every pair found: no more touches until the next cards
        Phase phase;
        float phaseTime;
        float nextFirework;
        int fireworksLeft;
        float playTime;
        float pairTime;        // since the last pair found (or since the cards were turned face down)
        int mistakes;          // since the last pair found
        int found;
        int bonus;
        int frame;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            cards.Clear();
            bonus = 0;
            playTime = 0;
            frame = 0;

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);

            StartRound();
            ResetScore();
            IsPlaying = true;
        }

        // New cards, shuffled: they are dealt one after the other, shown a while (preview) and turned
        void StartRound()
        {
            foreach (Card c in cards)
                if (c.root != null) Destroy(c.root.gameObject);
            cards.Clear();
            turningPairs.Clear();
            first = second = null;
            found = 0;
            pairTime = 0;
            mistakes = 0;
            roundDone = false;
            phase = Phase.Playing;

            CreateCards();
            float dealTime = (cards.Count - 1) * appearStagger + appearTime;
            for (int i = 0; i < cards.Count; i++) {
                cards[i].appear = 0;
                cards[i].appearDelay = i * appearStagger;
                SetFace(cards[i], previewTime > 0, instant: true);
            }
            // Also without a preview: no touches while they are dealt
            previewing = true;
            previewUntil = Time.time + dealTime + previewTime;
        }

        public override void Stop()
        {
            base.Stop();
            cards.Clear();
            turningPairs.Clear();
            first = second = null;
        }

        void CreateCards()
        {
            int pairs = ClampPairs(pairCount);
            List<MiniGameObstacle> valid = figures.FindAll(f => f != null && !string.IsNullOrEmpty(FigureId(f)));
            List<int> order = new List<int>();
            for (int p = 0; p < pairs; p++) {
                order.Add(p);
                order.Add(p);
            }
            Shuffle(order);

            Vector2 cardSize;
            List<Vector2> positions = Layout(order.Count, out cardSize);
            for (int i = 0; i < order.Count; i++) {
                int pair = order[i];
                MiniGameObstacle figure = pair < valid.Count ? valid[pair] : null;
                cards.Add(CreateCard(pair, figure, positions[i], cardSize));
            }
        }

        static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--) {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // The grid that fits n cards in the view as big as possible (rows centered, the last one too)
        List<Vector2> Layout(int n, out Vector2 cardSize)
        {
            float half = stage.CameraSize;
            float aspect = Mathf.Max(0.2f, cardAspect);
            float width = half * 2 - viewMargin * 2;
            float height = half * 2 - viewMargin * 2 - topMargin;
            float centerY = -topMargin * 0.5f;

            int bestCols = 1;
            float bestHeight = 0;
            for (int cols = 1; cols <= n; cols++) {
                int rows = Mathf.CeilToInt(n / (float)cols);
                // Each cell: a card plus its gap
                float h = Mathf.Min(height / (rows + (rows - 1) * gap),
                    width / (cols * aspect + (cols - 1) * gap * aspect));
                if (h > bestHeight + 0.0001f) {
                    bestHeight = h;
                    bestCols = cols;
                }
            }
            cardSize = new Vector2(bestHeight * aspect, bestHeight);
            int columns = bestCols;
            int rowsCount = Mathf.CeilToInt(n / (float)columns);
            float stepX = cardSize.x * (1 + gap);
            float stepY = cardSize.y * (1 + gap);
            List<Vector2> positions = new List<Vector2>();
            for (int i = 0; i < n; i++) {
                int row = i / columns;
                int col = i % columns;
                int inRow = row == rowsCount - 1 ? n - row * columns : columns;
                float x = (col - (inRow - 1) * 0.5f) * stepX;
                float y = centerY + ((rowsCount - 1) * 0.5f - row) * stepY;
                positions.Add(new Vector2(x, y));
            }
            return positions;
        }

        Card CreateCard(int pair, MiniGameObstacle figure, Vector2 center, Vector2 size)
        {
            Card c = new Card { pair = pair, center = center, size = size };
            c.root = new GameObject("MemotestCard_" + pair).transform;
            c.root.SetParent(stage.Content, false);
            c.root.localPosition = new Vector3(center.x, center.y, 0);
            // A plain group: its parts keep the order given here (front, figure, back). Only the figure is sorted by Z
            SortingGroup group = c.root.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;

            c.front = Quad(c.root, "Front", size, cardFrontColor, 0);
            // The back covers the figure while the card is face down
            c.back = Quad(c.root, "Back", size, Darker(cardBackColor), 2);
            float border = Mathf.Min(size.x, size.y) * Mathf.Clamp01(backBorder) * 2;
            c.backInner = Quad(c.root, "BackInner", new Vector2(size.x - border, size.y - border), cardBackColor, 3);

            c.figure = new GameObject("Figure").transform;
            c.figure.SetParent(c.root, false);
            SortingGroup figureGroup = DepthSortedGroup.AddTo(c.figure.gameObject);
            figureGroup.sortingOrder = 1;
            if (figure == null) {
                // No figure for this pair: a square of its own color
                SpriteRenderer sr = Quad(c.figure, "Placeholder", Vector2.one, Color.HSVToRGB(pair * 0.618f % 1, 0.6f, 0.9f), 0);
                c.figureContent = sr.transform;
                c.isObject = true;
                c.figure.localScale = Vector3.one * Mathf.Min(size.x, size.y) * figureFill * 0.6f;
                c.measuredRenderers = int.MaxValue; // nothing to fit
            } else {
                c.isObject = figure.IsObject;
                if (c.isObject) {
                    c.figureContent = stage.SpawnObject(figure.objectId, Vector3.zero).transform;
                    c.figureScale = figure.GetScale(objectsScale);
                } else {
                    c.character = stage.SpawnCharacter(figure.characterId, Vector3.zero);
                    c.figureContent = c.character.transform;
                    c.figureScale = charactersScale;
                    PlayAnim(c.character, figuresAnim);
                }
                c.figureContent.SetParent(c.figure, false);
                c.figureContent.localPosition = Vector3.zero;
                // Small until it is measured (it could be bigger than the card), never 0 (see Animate)
                c.figure.localScale = Vector3.one * MinScale;
            }
            return c;
        }

        SpriteRenderer Quad(Transform parent, string name, Vector2 size, Color color, int order)
        {
            SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localScale = new Vector3(size.x, size.y, 1);
            sr.sprite = stage.ContainerSprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        static Color Darker(Color c) => Color.Lerp(c, Color.black, 0.25f);

        void Update()
        {
            if (!IsPlaying)
                return;
            float dt = Time.deltaTime;
            frame++;
            foreach (Card c in cards) {
                FitFigure(c);
                Animate(c, dt);
            }
            CelebrateTurnedPairs();

            if (phase == Phase.Reward) {
                UpdateReward(dt);
                return;
            }

            if (previewing) {
                if (Time.time < previewUntil) return;
                previewing = false;
                foreach (Card c in cards)
                    SetFace(c, false);
            }

            // The time of the level runs while the cards can be touched
            if (roundDone)
                return;
            playTime += dt;
            pairTime += dt;
            if (levelDuration > 0 && playTime >= levelDuration) {
                Finish();
                return;
            }

            // Two that are not a pair: they turn back after a while (touching another card turns them at once)
            if (second != null && Time.time >= hideAt)
                HideMismatch();

            if (Input.GetMouseButtonDown(0) && stage.ScreenToStage(Input.mousePosition, out Vector3 point)) {
                Card touched = CardAt(point);
                if (touched != null)
                    Touch(touched);
            }
        }

        Card CardAt(Vector3 point)
        {
            foreach (Card c in cards) {
                if (Mathf.Abs(point.x - c.center.x) <= c.size.x * 0.5f && Mathf.Abs(point.y - c.center.y) <= c.size.y * 0.5f)
                    return c;
            }
            return null;
        }

        void Touch(Card c)
        {
            if (c.matched || c.faceUp)
                return;
            if (second != null)
                HideMismatch();
            SetFace(c, true);
            if (first == null) {
                first = c;
                return;
            }
            second = c;
            if (first.pair == second.pair) {
                // Celebrated once the card shows its figure (CelebrateTurnedPairs)
                first.matched = second.matched = true;
                // The faster (and the fewer mistakes), the more points; the count starts again for the next pair
                first.pairPoints = MiniGameScoring.PairFound(pairTime, mistakes);
                pairTime = 0;
                mistakes = 0;
                turningPairs.Add(new[] { first, second });
                found++;
                roundDone = found >= cards.Count / 2;
                first = second = null;
            } else {
                // Each mistake adds seconds to the time of the round (fewer points at the end)
                mistakes++;
                hideAt = Time.time + mismatchDelay;
            }
        }

        void HideMismatch()
        {
            if (first != null) SetFace(first, false);
            if (second != null) SetFace(second, false);
            first = second = null;
        }

        // The pairs whose cards finished turning: the effect, the points; after the last one of the round, the reward
        void CelebrateTurnedPairs()
        {
            for (int i = 0; i < turningPairs.Count; i++) {
                Card a = turningPairs[i][0];
                Card b = turningPairs[i][1];
                if (a.flip < 1 || b.flip < 1)
                    continue;
                turningPairs.RemoveAt(i--);
                OnPairShown(a, b);
            }
            if (roundDone && phase == Phase.Playing && turningPairs.Count == 0)
                StartReward();
        }

        void OnPairShown(Card a, Card b)
        {
            foreach (Card c in new[] { a, b }) {
                c.pulse = 1;
                if (c.character != null && !string.IsNullOrEmpty(matchedAnim))
                    PlayAnim(c.character, matchedAnim);
                stage.PlayEffect(MiniGameEffect.TileWin, c.root.position, c.size.y);
            }
            AddPoints(a.pairPoints, (a.root.position + b.root.position) * 0.5f);
        }

        void AddPoints(int points, Vector3 worldPosition)
        {
            bonus += points;
            SetScore(bonus);
            ReportPointsWon(points, worldPosition);
        }

        // --- End of a round ---

        // Every pair found: the cards jump one after the other and shine, fireworks, the points of the round
        void StartReward()
        {
            phase = Phase.Reward;
            phaseTime = 0;
            for (int i = 0; i < cards.Count; i++) {
                cards[i].rewardDelay = i * rewardStagger;
                cards[i].rewarded = false;
            }
            fireworksLeft = Mathf.Max(0, fireworks);
            nextFirework = 0.15f;
        }

        // The reward over: the game is won (the screen shows it and checks the best score)
        void UpdateReward(float dt)
        {
            phaseTime += dt;
            foreach (Card c in cards) {
                if (c.rewarded || phaseTime < c.rewardDelay) continue;
                c.rewarded = true;
                c.jump = 1;
                c.glow = 1;
                c.pulse = 1;
                if (c.character != null && !string.IsNullOrEmpty(matchedAnim))
                    PlayAnim(c.character, matchedAnim);
            }
            if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                fireworksLeft--;
                nextFirework += Mathf.Max(0.1f, (rewardTime - 0.5f) / Mathf.Max(1, fireworks));
                Card c = cards[Random.Range(0, cards.Count)];
                Vector3 local = new Vector3(c.center.x + Random.Range(-0.5f, 0.5f) * c.size.x,
                    c.center.y + Random.Range(-0.5f, 0.5f) * c.size.y, 0);
                stage.PlayEffect(Random.value < 0.5f ? MiniGameEffect.Explosion : MiniGameEffect.TileWin,
                    stage.Content.TransformPoint(local), c.size.y);
            }
            float waveTime = (cards.Count - 1) * rewardStagger;
            if (phaseTime < Mathf.Max(rewardTime, waveTime + 0.6f))
                return;
            Finish(true);
        }

        // The least scale of a card (dealt, turning) and of a figure not measured yet
        const float MinScale = 0.05f;

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1;
            t -= 1;
            return 1 + c3 * t * t * t + c1 * t * t;
        }

        // --- Cards ---

        void SetFace(Card c, bool up, bool instant = false)
        {
            c.faceUp = up;
            if (instant) {
                c.flip = 1;
                ShowSide(c, up);
            } else if (c.showingFront != up) {
                c.flip = 0;
            }
        }

        void ShowSide(Card c, bool front)
        {
            c.showingFront = front;
            c.back.enabled = !front;
            c.backInner.enabled = !front;
        }

        // The turn: it narrows to nothing, changes its side and widens again. A pair found bounces
        void Animate(Card c, float dt)
        {
            if (c.flip < 1) {
                c.flip = Mathf.Min(1, c.flip + dt / Mathf.Max(0.01f, flipTime));
                if (c.flip >= 0.5f && c.showingFront != c.faceUp)
                    ShowSide(c, c.faceUp);
            }
            float scaleX = Mathf.Abs(Mathf.Cos(c.flip * Mathf.PI));
            float bounce = 1;
            if (c.pulse > 0) {
                c.pulse = Mathf.Max(0, c.pulse - dt * 3);
                bounce = 1 + Mathf.Sin((1 - c.pulse) * Mathf.PI) * 0.12f;
            }
            // Dealt: it grows (with a little bounce)
            if (c.appear < 1) {
                if (c.appearDelay > 0)
                    c.appearDelay -= dt;
                else
                    c.appear = Mathf.Min(1, c.appear + dt / Mathf.Max(0.01f, appearTime));
            }
            float size = c.appear >= 1 ? 1 : Mathf.Max(MinScale, EaseOutBack(c.appear));
            // Never 0: the figure may still be loading, and its loading moves pieces keeping their place in the world
            // (Items.AddSceneObjectTo), which breaks them under a scale of 0
            c.root.localScale = new Vector3(Mathf.Max(MinScale, scaleX) * bounce * size, bounce * size, 1);

            // The reward: a jump and the front shining
            float jumpY = 0;
            if (c.jump > 0) {
                c.jump = Mathf.Max(0, c.jump - dt * 2.5f);
                jumpY = Mathf.Sin((1 - c.jump) * Mathf.PI) * c.size.y * 0.25f;
            }
            c.root.localPosition = new Vector3(c.center.x, c.center.y + jumpY, 0);
            if (c.glow > 0)
                c.glow = Mathf.Max(0, c.glow - dt * 1.2f);
            c.front.color = Color.Lerp(cardFrontColor, rewardColor, c.glow);
        }

        // The figure fills the card (its pieces load after it is spawned: measured again while more of them appear)
        void FitFigure(Card c)
        {
            if (c.figureContent == null || c.measuredRenderers == int.MaxValue)
                return;
            // Not every frame: looking for the renderers allocates
            if (c.measuredRenderers >= 0 && frame % 10 != 0)
                return;
            SpriteRenderer[] renderers = BottomPivot.GetRenderers(c.figureContent, itemsOnly: c.isObject);
            int count = 0;
            foreach (SpriteRenderer sr in renderers)
                if (sr != null && sr.enabled && sr.sprite != null) count++;
            // Not while it turns: its width is almost nothing then
            if (count == 0 || count == c.measuredRenderers || Mathf.Abs(c.root.localScale.x) < 0.5f)
                return;
            // Measured at the scale 1 of the pivot, then fitted
            Vector3 scale = c.figure.localScale;
            c.figure.localScale = Vector3.one;
            if (!CenterPivot.Align(c.figure, c.figureContent, renderers, moveChildren: c.isObject)
                || !CenterPivot.GetBounds(renderers, out Bounds bounds)) {
                c.figure.localScale = scale;
                return;
            }
            Vector3 lossy = c.figure.lossyScale;
            float w = bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            float h = bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
            float fit = Mathf.Min(c.size.x * figureFill / Mathf.Max(0.01f, w), c.size.y * figureFill / Mathf.Max(0.01f, h));
            // The scale of the config on top (1: it fills the card)
            c.figure.localScale = Vector3.one * fit * Mathf.Max(0.01f, c.figureScale);
            c.measuredRenderers = count;
        }

        static void PlayAnim(CharacterManager character, string state)
        {
            if (character == null) return;
            string idle = Data.Instance.characterAnimsManager.defaultIdle.name;
            Animator animator = character.GetComponent<Animator>();
            foreach (string name in new[] { state, idle }) {
                if (string.IsNullOrEmpty(name)) continue;
                if (animator == null || animator.HasState(0, Animator.StringToHash(name))) {
                    character.SetAnim(name);
                    return;
                }
            }
        }
    }
}
