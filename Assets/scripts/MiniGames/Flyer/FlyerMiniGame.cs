using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;

namespace MiniGames.Flyer
{
    // Flying game: the main character (or object) flies to the right; touching makes it go up and it falls on its
    // own. Walls made of the obstacles of the config (objects, piled up) come, each one with a gap to go through; the
    // grabbable of the config comes in some gaps. Every few walls a bonus zone comes: no walls, full of grabbables.
    // Hitting a wall or the floor takes a life; without lives the game is over. With a level time, the walls stop when
    // it is over and the game is won reaching the end background.
    // Score: the time flown (MiniGameScoring.PerTenthFlown) and each grabbable (Grabbable; BonusGrabbable in a zone)
    public class FlyerMiniGame : MiniGame
    {
        [Tooltip("The backgrounds, side by side and scrolling to the left, fitted to the height of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: false, speedFactor: 0.3f, fitHeight: true);

        [Header("The walls (a config replaces them)")]
        [Tooltip("What the walls are made of: objects (characters are skipped). None: colored blocks")]
        [SerializeField] List<MiniGameObstacle> wallFigures = new List<MiniGameObstacle>();
        [Tooltip("Comes in some gaps: going through it gives points. Empty: none")]
        [SerializeField] string grabbableObjectId;
        [Tooltip("Minigame editor: slots of the figures of the walls")]
        [SerializeField] int editorSlots = 4;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [SerializeField] int lives = 3;
        [Tooltip("How fast the world goes by (world units per second)")]
        [SerializeField] float scrollSpeed = 3f;
        [Tooltip("How fast it falls (world units per second per second)")]
        [SerializeField] float gravity = 14f;
        [Tooltip("Speed up a touch gives (world units per second)")]
        [SerializeField] float flapSpeed = 5.5f;
        [Tooltip("Seconds between one wall and the next one: at random between this one...")]
        [SerializeField] float wallInterval = 2.2f;
        [Tooltip("...and this one")]
        [SerializeField] float wallIntervalMax = 3.4f;
        [Tooltip("Size of the gap of the walls, in figures of the wall (1 to 4)")]
        [SerializeField] float gapSize = 2;
        [Tooltip("Size of the grabbables (1 = most of a slot of the walls), times the scale of the object")]
        [SerializeField] float grabbableScale = 0.5f;
        [Tooltip("A bonus zone (no walls, full of grabbables) every this many walls at least... (0: none)")]
        [SerializeField] int bonusEveryMin = 6;
        [Tooltip("...and at most")]
        [SerializeField] int bonusEveryMax = 10;
        [Tooltip("Seconds of a bonus zone")]
        [SerializeField] float bonusTime = 4;
        [Tooltip("Difficulty at the end of the curve (1 = it doesn't grow): faster and walls more often")]
        [SerializeField] float maxDifficulty = 1.6f;
        [SerializeField] float difficultyTime = 60;
        [Tooltip("Animation of the main character while it flies. Empty: idle")]
        [SerializeField] string flyAnim;
        [Tooltip("Animation of the main character standing on the tower of the start, until the first touch. Empty: idle")]
        [SerializeField] string startAnim;
        [Tooltip("Animation of the main character when it loses (the last life). Empty: the crash one")]
        [SerializeField] string loseAnim;
        [Tooltip("Speed of the little jump up when it loses, part of the speed of a flap")]
        [SerializeField] float loseJump = 0.6f;
        [Tooltip("Degrees per second it turns while it falls out of the view")]
        [SerializeField] float loseSpin = 120;

        [Header("Main character")]
        [Tooltip("Where it flies, from the left edge of the view")]
        [SerializeField] float playerX = 2.5f;
        [Tooltip("Size of the box it is fitted in (the scale of the config goes on top of it)")]
        [SerializeField] float playerSize = 1.1f;
        [Tooltip("Part of each of its pieces that counts to hit (less forgives the edges)")]
        [SerializeField] float hitFactor = 0.75f;
        [SerializeField] float invulnerableTime = 1.5f;
        [Tooltip("Degrees it tilts going up and down")]
        [SerializeField] float tilt = 25;
        [SerializeField] int playerSortingOrder = 20;

        [Header("Walls")]
        [Tooltip("Figures that fit one on top of the other in the height of the view")]
        [SerializeField] int slots = 6;
        [Tooltip("Size of each object, part of its slot (more than 1: they overlap, like piled up)")]
        [SerializeField] float figureSize = 1.3f;
        [Tooltip("Each object is rotated at random between -this and +this degrees")]
        [SerializeField] float maxRotation = 20;
        [Tooltip("Each object is moved at random up to this part of its slot (the ones next to the gap, away from it)")]
        [SerializeField] float jitter = 0.12f;
        [Tooltip("Percentage of the gaps with the grabbable")]
        [SerializeField] float grabbablePercent = 40;
        [Tooltip("Bonus zone: part of the places of its grid with a grabbable (1 = all)")]
        [SerializeField] float bonusDensity = 0.75f;
        [Tooltip("Bonus zone: space between its grabbables, in sizes of a grabbable")]
        [SerializeField] float bonusSpacing = 1.6f;
        [Tooltip("Objects of the tower the main character starts on (from the floor)")]
        [SerializeField] int startTowerSlots = 3;
        [SerializeField] Color placeholderColor = new Color(0.55f, 0.4f, 0.3f);
        [SerializeField] int wallsSortingOrder = 10;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        [Header("Level")]
        [Tooltip("Seconds of the level: then the walls stop and the end background comes. 0 = endless")]
        [SerializeField] float levelDuration = 0;

        bool defaultsKept;
        FlyerDesign defaults;
        MiniGameConfig kept;
        float playerScale = 1;
        float charactersScale = 1;
        float objectsScale = 1;
        string charactersAnim;
        string playerHitAnim;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new FlyerDesign {
                lives = lives,
                scrollSpeed = scrollSpeed,
                gravity = gravity,
                flapSpeed = flapSpeed,
                wallInterval = wallInterval,
                wallIntervalMax = wallIntervalMax,
                gapSize = gapSize,
                grabbableScale = grabbableScale,
                bonusEveryMin = bonusEveryMin,
                bonusEveryMax = bonusEveryMax,
                bonusTime = bonusTime,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                flyAnim = flyAnim,
                startAnim = startAnim,
                loseAnim = loseAnim
            };
        }

        // The bonus zones: negative in the design = none (0 = the default)
        static int SavedBonus(int v) => v > 0 ? v : -1;

        static FlyerDesign Design(MiniGameConfig config) => config.flyer ??= new FlyerDesign();

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            parts.Figure("Jugador",
                () => config.PlayerIsObject ? config.playerObjectId : config.playerCharacterId,
                () => config.PlayerIsObject,
                (id, isObject) => {
                    if (string.IsNullOrEmpty(id)) return;
                    config.playerObjectId = isObject ? id : null;
                    if (!isObject) config.playerCharacterId = id;
                },
                clearable: false);
            parts.Object("Para agarrar", () => config.grabbableObjectId, id => config.grabbableObjectId = id);
            DescribeObjects(parts, "Pared", config.obstacles, editorSlots);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            FlyerDesign d = Design(config);
            // The walls are made of objects only
            RemoveCharacters(config.obstacles);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.scrollSpeed <= 0) d.scrollSpeed = defaults.scrollSpeed;
            if (d.gravity <= 0) d.gravity = defaults.gravity;
            if (d.flapSpeed <= 0) d.flapSpeed = defaults.flapSpeed;
            if (d.wallInterval <= 0) d.wallInterval = defaults.wallInterval;
            if (d.wallIntervalMax <= 0) d.wallIntervalMax = Mathf.Max(d.wallInterval, defaults.wallIntervalMax);
            if (d.gapSize <= 0) d.gapSize = defaults.gapSize;
            if (d.grabbableScale <= 0) d.grabbableScale = defaults.grabbableScale;
            if (d.bonusEveryMin == 0) d.bonusEveryMin = SavedBonus(defaults.bonusEveryMin);
            if (d.bonusEveryMax == 0) d.bonusEveryMax = SavedBonus(defaults.bonusEveryMax);
            if (d.bonusTime <= 0) d.bonusTime = defaults.bonusTime;
            if (d.maxDifficulty <= 0) d.maxDifficulty = defaults.maxDifficulty;
            if (d.difficultyTime <= 0) d.difficultyTime = defaults.difficultyTime;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.Crash, MiniGameEffect.Grab, MiniGameEffect.Destroy };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            FlyerDesign d = Design(config);
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Velocidad", () => d.scrollSpeed, v => { if (v > 0) d.scrollSpeed = v; });
            settings.Number("Gravedad (qué tan rápido cae)", () => d.gravity, v => { if (v > 0) d.gravity = v; });
            settings.Number("Impulso al tocar", () => d.flapSpeed, v => { if (v > 0) d.flapSpeed = v; });
            settings.Number("Segundos entre paredes (mínimo)", () => d.wallInterval, v => { if (v > 0) d.wallInterval = Mathf.Max(0.5f, v); });
            settings.Number("Segundos entre paredes (máximo)", () => Mathf.Max(d.wallInterval, d.wallIntervalMax),
                v => { if (v > 0) d.wallIntervalMax = Mathf.Max(0.5f, v); });
            settings.Range("Tamaño del hueco (en figuras)", 1, 4, 0.1f, () => d.gapSize, v => { if (v > 0) d.gapSize = Mathf.Clamp(v, 1, 4); });
            settings.Number("Tamaño de los objetos para agarrar (1 = grande)", () => d.grabbableScale, v => { if (v > 0) d.grabbableScale = v; });
            settings.Number("Zona de premios: cada cuántas paredes, mínimo (0 = sin zonas)",
                () => Mathf.Max(0, d.bonusEveryMin), v => d.bonusEveryMin = SavedBonus(Mathf.RoundToInt(v)));
            settings.Number("Zona de premios: cada cuántas paredes, máximo",
                () => Mathf.Max(0, Mathf.Max(d.bonusEveryMin, d.bonusEveryMax)), v => d.bonusEveryMax = SavedBonus(Mathf.RoundToInt(v)));
            settings.Number("Zona de premios: segundos", () => d.bonusTime, v => { if (v > 0) d.bonusTime = Mathf.Max(1, v); });
            settings.Number("Dificultad final (1 = no aumenta, 2 = el doble)", () => d.maxDifficulty, v => { if (v > 0) d.maxDifficulty = Mathf.Max(1, v); });
            settings.Number("Segundos hasta la dificultad final", () => d.difficultyTime, v => { if (v > 0) d.difficultyTime = v; });
            settings.Animation("Animación al esperar el comienzo (sobre la torre)", "Quieto", () => d.startAnim, v => d.startAnim = v);
            settings.Animation("Animación al volar", "Quieto", () => d.flyAnim, v => d.flyAnim = v);
            settings.Animation("Animación al perder", "La del choque", () => d.loseAnim, v => d.loseAnim = v);
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            FlyerDesign d = config.flyer ?? new FlyerDesign();
            lives = d.lives > 0 ? d.lives : defaults.lives;
            scrollSpeed = d.scrollSpeed > 0 ? d.scrollSpeed : defaults.scrollSpeed;
            gravity = d.gravity > 0 ? d.gravity : defaults.gravity;
            flapSpeed = d.flapSpeed > 0 ? d.flapSpeed : defaults.flapSpeed;
            wallInterval = d.wallInterval > 0 ? d.wallInterval : defaults.wallInterval;
            wallIntervalMax = Mathf.Max(wallInterval, d.wallIntervalMax > 0 ? d.wallIntervalMax : defaults.wallIntervalMax);
            gapSize = d.gapSize > 0 ? Mathf.Clamp(d.gapSize, 1, 4) : defaults.gapSize;
            grabbableScale = d.grabbableScale > 0 ? d.grabbableScale : defaults.grabbableScale;
            bonusEveryMin = d.bonusEveryMin == 0 ? defaults.bonusEveryMin : Mathf.Max(0, d.bonusEveryMin);
            bonusEveryMax = d.bonusEveryMax == 0 ? defaults.bonusEveryMax : Mathf.Max(0, d.bonusEveryMax);
            bonusTime = d.bonusTime > 0 ? d.bonusTime : defaults.bonusTime;
            maxDifficulty = d.maxDifficulty > 0 ? Mathf.Max(1, d.maxDifficulty) : defaults.maxDifficulty;
            difficultyTime = d.difficultyTime > 0 ? d.difficultyTime : defaults.difficultyTime;
            flyAnim = d.flyAnim;
            startAnim = d.startAnim;
            loseAnim = d.loseAnim;
            wallFigures = CopyFigures(config.obstacles);
            RemoveCharacters(wallFigures);
            grabbableObjectId = config.grabbableObjectId;
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = StartBackground(config);
            background.EndBackgroundId = EndBackground(config);
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            charactersAnim = config.charactersAnim;
            playerHitAnim = config.playerHitAnim;
        }

        // Only the crash of the player: the walls are objects (and it flies with flyAnim)
        public override bool UsesDefaultAnim => false;
        public override bool UsesHeroEmotions => true;
        public override bool UsesCrashedAnims => false;

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.startBackgroundId = background.StartBackgroundId;
            config.endBackgroundId = background.EndBackgroundId;
            config.levelDuration = levelDuration;
            config.playerScale = playerScale;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.charactersAnim = charactersAnim;
            config.playerHitAnim = playerHitAnim;
            config.grabbableObjectId = grabbableObjectId;
            config.flyer = new FlyerDesign {
                lives = lives,
                scrollSpeed = scrollSpeed,
                gravity = gravity,
                flapSpeed = flapSpeed,
                wallInterval = wallInterval,
                wallIntervalMax = Mathf.Max(wallInterval, wallIntervalMax),
                gapSize = gapSize,
                grabbableScale = grabbableScale,
                bonusEveryMin = SavedBonus(bonusEveryMin),
                bonusEveryMax = SavedBonus(bonusEveryMax),
                bonusTime = bonusTime,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                flyAnim = flyAnim,
                startAnim = startAnim,
                loseAnim = loseAnim
            };
            config.obstacles = CopyFigures(wallFigures);
            RemoveCharacters(config.obstacles);
            config.Normalize();
            return config;
        }

        // --- Play ---

        class Wall
        {
            public float x;
            public int gapStart;          // first slot of the gap (from the bottom)
            public int gapSlots;
            public readonly List<MiniGameFigure> figures = new List<MiniGameFigure>();
            public readonly List<Vector2> offsets = new List<Vector2>();   // of each figure, from the center of its slot
            public readonly List<MiniGameFigure> grabbables = new List<MiniGameFigure>();
            public readonly List<float> grabbableY = new List<float>();
            public bool bonus;            // a column of a bonus zone: only grabbables
            public bool start;            // the tower the player starts on: it doesn't hit
        }

        Wall startTower;

        readonly List<Wall> walls = new List<Wall>();
        // Apart: a pooled figure keeps the size it was fitted to
        readonly List<MiniGameFigure> wallPool = new List<MiniGameFigure>();
        readonly List<MiniGameFigure> grabbablePool = new List<MiniGameFigure>();
        // The grabbable drawn once, and its copies: a bonus zone shows dozens of them. Until it is drawn (while the
        // player waits on the start tower) the grabbables are whole objects (grabbablePool)
        MiniGameFigurePicture grabbablePicture;
        readonly List<MiniGameFigure> grabbableCopies = new List<MiniGameFigure>();
        int wallsUntilBonus;
        float bonusLeft;               // > 0: in a bonus zone, its seconds left
        float columnTimer;
        bool staggered;
        MiniGameFigure player;
        float velocity;
        bool started;          // the first touch: until then it stands on the start tower and no walls come
        float invulnerableUntil;
        float hitAnimUntil;
        bool flyAnimOn;
        int livesLeft;
        float wallTimer;
        float playTime;
        int bonus;
        float halfSize;
        bool levelOver;
        bool losing;           // the last life was lost: it falls out of the view

        float SlotSize => halfSize * 2 / Mathf.Max(3, slots);

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            walls.Clear();
            ClearPools();
            halfSize = stage.CameraSize;
            if (!string.IsNullOrEmpty(grabbableObjectId))
                grabbablePicture = new MiniGameFigurePicture(stage, new MiniGameObstacle { objectId = grabbableObjectId },
                    Vector2.one * GrabbableSize, objectsScale);

            background.Vertical = false;
            background.Init(stage);
            // The inspector may have characters: the walls are made of objects only
            RemoveCharacters(wallFigures);

            MiniGameObstacle source = !string.IsNullOrEmpty(PlayerObjectId)
                ? new MiniGameObstacle { objectId = PlayerObjectId }
                : new MiniGameObstacle { characterId = characterId };
            player = MiniGameFigure.Create(stage, source, "FlyerPlayer", null, Color.white, 1, 1, 1, playerSortingOrder);
            startTower = SpawnStartTower();
            player.pivot.localPosition = new Vector3(PlayerXLocal, StartTowerTop() + playerSize * 0.5f, 0);
            player.PlayAnim(startAnim);
            flyAnimOn = false;

            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            velocity = 0;
            started = false;
            invulnerableUntil = 0;
            hitAnimUntil = 0;
            // The first wall, a bit after the jump
            wallTimer = wallInterval;
            wallsUntilBonus = NextBonusCount();
            bonusLeft = 0;
            columnTimer = 0;
            playTime = 0;
            bonus = 0;
            levelOver = false;
            losing = false;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            walls.Clear();
            ClearPools();
            player = null;
            startTower = null;
            hearts.Clear();
        }

        void ClearPools()
        {
            wallPool.Clear();
            grabbablePool.Clear();
            foreach (MiniGameFigure g in grabbableCopies)
                if (g.pivot != null) Destroy(g.pivot.gameObject);
            grabbableCopies.Clear();
            grabbablePicture?.Release();
            grabbablePicture = null;
        }

        float PlayerXLocal => -halfSize + playerX;

        void Update()
        {
            if (!IsPlaying || player == null) return;
            float dt = Time.deltaTime;
            hearts.Tick(dt);
            grabbablePicture?.Tick(dt);
            player.Fit(Vector2.one * playerSize, playerScale);
            if (losing) {
                UpdateLosing(dt);
                return;
            }

            bool touch = Input.GetMouseButtonDown(0) && stage.ScreenToStage(Input.mousePosition, out _)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow);
            if (!started) {
                // Standing on the start tower (its objects fit while they load) until the first touch: then it jumps
                MoveWalls(0);
                player.pivot.localRotation = Quaternion.identity;
                SetPlayerScale();
                StandOnStartTower();
                if (!touch) return;
                started = true;
            }

            playTime += dt;
            float speed = scrollSpeed * Difficulty;
            background.Tick(speed * dt);
            MovePlayer(dt, touch);
            player.Measure(hitFactor);
            player.SetVisible(Time.time >= invulnerableUntil || Mathf.Repeat(Time.time * 10, 1) < 0.5f);

            if (!levelOver && levelDuration > 0 && playTime >= levelDuration) {
                levelOver = true;
                background.ShowEnd();
            }
            if (!levelOver) SpawnWalls(dt, speed);
            MoveWalls(speed * dt);
            if (!IsPlaying) return;

            // Flying gives points by time, plus the grabbables
            SetScore(Mathf.FloorToInt(playTime * 10) * MiniGameScoring.PerTenthFlown + bonus);
            if (levelOver && walls.Count == 0 && background.ReachedEnd(PlayerXLocal))
                Finish(true);
        }

        // 0 at the start, 1 once the final difficulty is reached (then it stays)
        float Progress => difficultyTime > 0 ? Mathf.Clamp01(playTime / difficultyTime) : 1;

        // The longest time between walls: from wallIntervalMax at the start down to wallInterval with the progress, so
        // in the end they always come at the shortest one
        float CurrentIntervalMax => Mathf.Lerp(Mathf.Max(wallInterval, wallIntervalMax), wallInterval, Progress);

        float Difficulty =>Mathf.Lerp(1, Mathf.Max(1, maxDifficulty), difficultyTime > 0 ? playTime / difficultyTime : 1);

        // --- Main character ---

        void MovePlayer(float dt, bool flap)
        {
            if (flap) velocity = flapSpeed;
            velocity -= gravity * dt;
            Vector3 pos = player.pivot.localPosition;
            pos.y += velocity * dt;
            float top = halfSize - playerSize * 0.5f;
            if (pos.y > top) {
                pos.y = top;
                velocity = Mathf.Min(0, velocity);
            }
            float floor = -halfSize + playerSize * 0.4f;
            if (pos.y < floor) {
                pos.y = floor;
                // The floor hurts too: it bounces up
                velocity = flapSpeed;
                Hit(player.Center);
            }
            player.pivot.localPosition = new Vector3(PlayerXLocal, pos.y, 0);
            float angle = Mathf.Clamp(velocity / Mathf.Max(0.01f, flapSpeed), -1, 1) * tilt;
            player.pivot.localRotation = Quaternion.Euler(0, 0, angle);
            SetPlayerScale();

            if (player.character != null && Time.time >= hitAnimUntil && !flyAnimOn) {
                flyAnimOn = true;
                player.PlayAnim(flyAnim);
            }
        }

        void SetPlayerScale()
        {
            player.pivot.localScale = Vector3.one * Mathf.Max(MiniGameFigure.MinScale, player.scale);
        }

        void Hit(Vector3 at)
        {
            if (Time.time < invulnerableUntil || !IsPlaying || losing) return;
            PlayEmotion(player.character, false);
            livesLeft--;
            // The last life: the death of the main character
            stage.PlayEffect(livesLeft <= 0 ? MiniGameEffect.Destroy : MiniGameEffect.Crash, at, 1);
            hearts.Show(livesLeft);
            if (player.character != null && !string.IsNullOrEmpty(playerHitAnim)) {
                player.PlayAnim(playerHitAnim);
                hitAnimUntil = Time.time + 0.6f;
                flyAnimOn = false;
            }
            if (livesLeft <= 0) {
                StartLosing();
                return;
            }
            invulnerableUntil = Time.time + invulnerableTime;
        }

        // --- Losing: a little jump up, then it falls out of the view by the bottom, and the game is over ---

        void StartLosing()
        {
            losing = true;
            velocity = flapSpeed * Mathf.Max(0, loseJump);
            player.SetVisible(true);
            string anim = string.IsNullOrEmpty(loseAnim) ? playerHitAnim : loseAnim;
            if (player.character != null && !string.IsNullOrEmpty(anim))
                player.PlayAnim(anim);
            flyAnimOn = false;
        }

        // Everything else stays still while it falls (the walls and the background stop; it falls through them)
        void UpdateLosing(float dt)
        {
            velocity -= gravity * dt;
            Vector3 pos = player.pivot.localPosition;
            pos.y += velocity * dt;
            player.pivot.localPosition = new Vector3(PlayerXLocal, pos.y, 0);
            player.pivot.localRotation *= Quaternion.Euler(0, 0, -loseSpin * dt);
            SetPlayerScale();
            // Out of the view by the bottom (with some room: it is rotated)
            if (pos.y < -halfSize - playerSize)
                Finish(false, atOnce: true);
        }

        // --- Walls ---

        bool HasBonusZones => bonusEveryMin > 0 && !string.IsNullOrEmpty(grabbableObjectId);

        int NextBonusCount() => Random.Range(Mathf.Max(1, bonusEveryMin), Mathf.Max(bonusEveryMin, bonusEveryMax) + 1);

        float GrabbableSize => SlotSize * 0.7f * Mathf.Max(0.05f, grabbableScale);
        float BonusSpacing => GrabbableSize * Mathf.Max(1, bonusSpacing);

        void SpawnWalls(float dt, float speed)
        {
            if (bonusLeft > 0) {
                // A bonus zone: columns of grabbables, no walls
                bonusLeft -= dt;
                columnTimer -= dt;
                if (columnTimer <= 0) {
                    columnTimer += BonusSpacing / Mathf.Max(0.01f, speed);
                    staggered = !staggered;
                    SpawnBonusColumn(staggered);
                }
                // After it, a wall comes after the shortest time between walls
                if (bonusLeft <= 0) wallTimer = wallInterval / Difficulty;
                return;
            }

            wallTimer -= dt;
            if (wallTimer > 0) return;
            if (HasBonusZones && wallsUntilBonus <= 0) {
                wallsUntilBonus = NextBonusCount();
                bonusLeft = Mathf.Max(1, bonusTime);
                columnTimer = 0;
                return;
            }
            wallsUntilBonus--;
            wallTimer = Random.Range(wallInterval, CurrentIntervalMax) / Difficulty;

            int count = Mathf.Max(3, slots);
            Wall w = new Wall {
                x = halfSize + SlotSize,
                gapSlots = Mathf.Clamp(Mathf.RoundToInt(gapSize), 1, Mathf.Min(4, count - 1))
            };
            w.gapStart = Random.Range(0, count - w.gapSlots + 1);
            float slot = SlotSize;
            for (int i = 0; i < count; i++) {
                if (i >= w.gapStart && i < w.gapStart + w.gapSlots) continue;
                // Piled up: a bit moved and rotated each one, in front or behind the others at random
                Vector2 offset = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * slot * Mathf.Max(0, jitter);
                if (i == w.gapStart - 1) offset.y = -Mathf.Abs(offset.y);
                if (i == w.gapStart + w.gapSlots) offset.y = Mathf.Abs(offset.y);
                AddWallFigure(w, i, offset, Random.Range(-maxRotation, maxRotation), wallsSortingOrder + Random.Range(0, count));
            }
            if (!string.IsNullOrEmpty(grabbableObjectId) && Random.value * 100 < grabbablePercent)
                AddGrabbable(w, GapCenterY(w));
            walls.Add(w);
        }

        void AddWallFigure(Wall w, int slot, Vector2 offset, float angle, int order)
        {
            MiniGameObstacle source = wallFigures.Count > 0 ? wallFigures[Random.Range(0, wallFigures.Count)] : null;
            MiniGameFigure f = Get(wallPool, source, placeholderColor);
            w.offsets.Add(offset);
            f.pivot.localPosition = new Vector3(w.x + offset.x, SlotY(slot) + offset.y, 0);
            f.pivot.localRotation = Quaternion.Euler(0, 0, angle);
            f.SetSortingOrder(order);
            w.figures.Add(f);
        }

        // --- Start tower ---

        int StartTowerSlots => Mathf.Clamp(startTowerSlots, 1, Mathf.Max(3, slots) - 2);

        // Under the player, from the floor: piled up too, but less (the top one straight, to stand on it)
        Wall SpawnStartTower()
        {
            Wall w = new Wall { x = PlayerXLocal, start = true };
            int count = StartTowerSlots;
            float slot = SlotSize;
            for (int i = 0; i < count; i++) {
                bool top = i == count - 1;
                Vector2 offset = new Vector2(top ? 0 : Random.Range(-1f, 1f) * slot * Mathf.Max(0, jitter) * 0.5f, 0);
                float angle = top ? 0 : Random.Range(-maxRotation, maxRotation) * 0.4f;
                // The upper ones in front: the one it stands on is whole
                AddWallFigure(w, i, offset, angle, wallsSortingOrder + i);
            }
            walls.Add(w);
            return w;
        }

        // Y (in the stage) of the top of the start tower: what its top object draws (it loads later: its slot until then)
        float StartTowerTop()
        {
            float slot = SlotSize;
            float fallback = SlotY(StartTowerSlots - 1) + slot * 0.5f;
            if (startTower == null || startTower.figures.Count == 0) return fallback;
            MiniGameFigure top = startTower.figures[startTower.figures.Count - 1];
            top.Measure(1, align: false);
            if (top.shape.IsEmpty) return fallback;
            return stage.Content.InverseTransformPoint(new Vector3(0, top.shape.Bounds.yMax, 0)).y;
        }

        // Its feet on the top of the start tower
        void StandOnStartTower()
        {
            player.Measure(hitFactor);
            Vector3 pos = player.pivot.localPosition;
            float feet = player.shape.IsEmpty ? pos.y - playerSize * 0.5f
                : stage.Content.InverseTransformPoint(new Vector3(0, player.shape.Bounds.yMin, 0)).y;
            float target = pos.y + StartTowerTop() - feet;
            // Smoothly: the pieces of both load and animate
            pos.y = Mathf.Lerp(pos.y, target, Mathf.Clamp01(Time.deltaTime * 15));
            player.pivot.localPosition = new Vector3(PlayerXLocal, pos.y, 0);
        }

        // A column of a bonus zone: a grabbable in most of the places of the grid (staggered: every other column
        // half a place up), above the floor (it hurts)
        void SpawnBonusColumn(bool staggered)
        {
            float spacing = BonusSpacing;
            Wall w = new Wall { x = halfSize + spacing, bonus = true };
            float bottom = -halfSize + playerSize + (staggered ? spacing * 0.5f : 0);
            float top = halfSize - GrabbableSize * 0.6f;
            for (float y = bottom; y <= top; y += spacing)
                if (Random.value < bonusDensity)
                    AddGrabbable(w, y);
            walls.Add(w);
        }

        void AddGrabbable(Wall w, float y)
        {
            MiniGameFigure g = grabbablePicture != null && grabbablePicture.IsReady ? GetGrabbableCopy()
                : Get(grabbablePool, new MiniGameObstacle { objectId = grabbableObjectId }, Color.yellow);
            g.pivot.localPosition = new Vector3(w.x, y, 0);
            g.pivot.localRotation = Quaternion.identity;
            g.SetSortingOrder(wallsSortingOrder + Mathf.Max(3, slots) + 1);
            w.grabbables.Add(g);
            w.grabbableY.Add(y);
        }

        MiniGameFigure GetGrabbableCopy()
        {
            MiniGameFigure g = null;
            foreach (MiniGameFigure copy in grabbableCopies)
                if (!copy.active) {
                    g = copy;
                    break;
                }
            if (g == null) {
                g = MiniGameFigure.CreateCopy(stage, grabbablePicture, "Grabbable");
                grabbableCopies.Add(g);
            }
            g.SetActive(true);
            return g;
        }

        float SlotY(int slot) => -halfSize + (slot + 0.5f) * SlotSize;
        float GapCenterY(Wall w) => -halfSize + (w.gapStart + w.gapSlots * 0.5f) * SlotSize;

        MiniGameFigure Get(List<MiniGameFigure> pool, MiniGameObstacle source, Color color)
        {
            string key = MiniGameFigure.KeyOf(source);
            MiniGameFigure f = pool.Find(p => !p.active && p.key == key);
            if (f == null) {
                f = MiniGameFigure.Create(stage, source, pool == wallPool ? "WallFigure" : "Grabbable", null, color, 1,
                    charactersScale, objectsScale, wallsSortingOrder);
                pool.Add(f);
            }
            f.SetActive(true);
            return f;
        }

        void MoveWalls(float step)
        {
            float slot = SlotSize;
            for (int i = 0; i < walls.Count; i++) {
                Wall w = walls[i];
                w.x -= step;
                // Only the ones near the player are measured (their exact shape: the pieces of the objects)
                bool near = Mathf.Abs(w.x - PlayerXLocal) < slot * (figureSize + 1) + playerSize;
                bool hit = false;
                for (int j = 0; j < w.figures.Count; j++) {
                    MiniGameFigure f = w.figures[j];
                    f.Fit(Vector2.one * slot * Mathf.Max(0.1f, figureSize), f.configScale);
                    f.pivot.localPosition = new Vector3(w.x + w.offsets[j].x, f.pivot.localPosition.y, 0);
                    f.pivot.localScale = Vector3.one * Mathf.Max(MiniGameFigure.MinScale, f.scale);
                    if (near && !hit && !w.start) {
                        f.MeasureExact();
                        hit = f.shape.OverlapsExact(player.shape);
                    }
                }
                MoveGrabbables(w);

                // The objects of the wall, by their shape
                if (hit) {
                    Hit(player.Center);
                    if (!IsPlaying) return;
                }

                if (w.x < -halfSize - slot) {
                    foreach (MiniGameFigure f in w.figures) f.SetActive(false);
                    foreach (MiniGameFigure g in w.grabbables) g.SetActive(false);
                    walls.RemoveAt(i--);
                }
            }
        }

        // Floating where they were put; the ones near the player are measured, and collected when it touches them
        void MoveGrabbables(Wall w)
        {
            float size = GrabbableSize;
            bool near = Mathf.Abs(w.x - PlayerXLocal) < size + playerSize;
            int points = w.bonus ? MiniGameScoring.BonusGrabbable : MiniGameScoring.Grabbable;
            for (int j = w.grabbables.Count - 1; j >= 0; j--) {
                MiniGameFigure g = w.grabbables[j];
                g.Fit(Vector2.one * size, g.configScale);
                float bob = Mathf.Sin(Time.time * 4 + w.x + j) * size * 0.15f;
                g.pivot.localPosition = new Vector3(w.x, w.grabbableY[j] + bob, 0);
                if (!near) continue;
                g.Measure();
                if (!player.shape.Overlaps(g.shape)) continue;
                Vector3 at = g.Center;
                stage.PlayEffect(MiniGameEffect.Grab, at, w.bonus ? 0.6f : 1);
                bonus += points;
                ReportPointsWon(points, at);
                PlayEmotion(player.character, true);
                g.SetActive(false);
                w.grabbables.RemoveAt(j);
                w.grabbableY.RemoveAt(j);
            }
        }
    }
}
