using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;

namespace MiniGames.Flyer
{
    // Flying game: the main character (or object) flies to the right; touching makes it go up and it falls on its
    // own. Walls made of the obstacles of the config come, each one with a gap to go through; the grabbable of the
    // config comes in some gaps. Hitting a wall or the floor takes a life; without lives the game is over. With a level
    // time, the walls stop when it is over and the game is won reaching the end background.
    // Score: each wall passed (MiniGameScoring.WallPassed) and each grabbable (MiniGameScoring.Grabbable)
    public class FlyerMiniGame : MiniGame
    {
        [Tooltip("The backgrounds, side by side and scrolling to the left")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: false, speedFactor: 0.3f);

        [Header("The walls (a config replaces them)")]
        [Tooltip("What the walls are made of: a character or an object each one. None: colored blocks")]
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
        [Tooltip("Seconds between one wall and the next one")]
        [SerializeField] float wallInterval = 2.2f;
        [Tooltip("Size of the gap of the walls, in figures of the wall (1 to 4)")]
        [SerializeField] float gapSize = 2;
        [Tooltip("Difficulty at the end of the curve (1 = it doesn't grow): faster and walls more often")]
        [SerializeField] float maxDifficulty = 1.6f;
        [SerializeField] float difficultyTime = 60;
        [Tooltip("Animation of the main character while it flies. Empty: idle")]
        [SerializeField] string flyAnim;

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
        [Tooltip("Part of its slot each figure takes")]
        [SerializeField] float figureFill = 0.95f;
        [Tooltip("Part of the width of a slot that hits (less forgives the edges)")]
        [SerializeField] float wallHitWidth = 0.7f;
        [Tooltip("Percentage of the gaps with the grabbable")]
        [SerializeField] float grabbablePercent = 40;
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
                gapSize = gapSize,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                flyAnim = flyAnim
            };
        }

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
            DescribeFigures(parts, "Pared", config.obstacles, editorSlots);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            FlyerDesign d = Design(config);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.scrollSpeed <= 0) d.scrollSpeed = defaults.scrollSpeed;
            if (d.gravity <= 0) d.gravity = defaults.gravity;
            if (d.flapSpeed <= 0) d.flapSpeed = defaults.flapSpeed;
            if (d.wallInterval <= 0) d.wallInterval = defaults.wallInterval;
            if (d.gapSize <= 0) d.gapSize = defaults.gapSize;
            if (d.maxDifficulty <= 0) d.maxDifficulty = defaults.maxDifficulty;
            if (d.difficultyTime <= 0) d.difficultyTime = defaults.difficultyTime;
        }

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            FlyerDesign d = Design(config);
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Velocidad", () => d.scrollSpeed, v => { if (v > 0) d.scrollSpeed = v; });
            settings.Number("Gravedad (qué tan rápido cae)", () => d.gravity, v => { if (v > 0) d.gravity = v; });
            settings.Number("Impulso al tocar", () => d.flapSpeed, v => { if (v > 0) d.flapSpeed = v; });
            settings.Number("Segundos entre paredes", () => d.wallInterval, v => { if (v > 0) d.wallInterval = Mathf.Max(0.5f, v); });
            settings.Number("Tamaño del hueco (1 a 4 figuras)", () => d.gapSize, v => { if (v > 0) d.gapSize = Mathf.Clamp(v, 1, 4); });
            settings.Number("Dificultad final (1 = no aumenta, 2 = el doble)", () => d.maxDifficulty, v => { if (v > 0) d.maxDifficulty = Mathf.Max(1, v); });
            settings.Number("Segundos hasta la dificultad final", () => d.difficultyTime, v => { if (v > 0) d.difficultyTime = v; });
            settings.Animation("Animación al volar", "Quieto", () => d.flyAnim, v => d.flyAnim = v);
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
            gapSize = d.gapSize > 0 ? Mathf.Clamp(d.gapSize, 1, 4) : defaults.gapSize;
            maxDifficulty = d.maxDifficulty > 0 ? Mathf.Max(1, d.maxDifficulty) : defaults.maxDifficulty;
            difficultyTime = d.difficultyTime > 0 ? d.difficultyTime : defaults.difficultyTime;
            flyAnim = d.flyAnim;
            wallFigures = CopyFigures(config.obstacles);
            grabbableObjectId = config.grabbableObjectId;
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = config.startBackgroundId;
            background.EndBackgroundId = config.endBackgroundId;
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            charactersAnim = config.charactersAnim;
            playerHitAnim = config.playerHitAnim;
        }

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
                gapSize = gapSize,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                flyAnim = flyAnim
            };
            config.obstacles = CopyFigures(wallFigures);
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
            public MiniGameFigure grabbable;
            public bool passed;
        }

        readonly List<Wall> walls = new List<Wall>();
        readonly List<MiniGameFigure> pool = new List<MiniGameFigure>();
        MiniGameFigure player;
        float velocity;
        bool started;          // the first touch: until then it floats and no walls come
        float invulnerableUntil;
        float hitAnimUntil;
        bool flyAnimOn;
        int livesLeft;
        float wallTimer;
        float playTime;
        int bonus;
        float halfSize;
        bool levelOver;

        float SlotSize => halfSize * 2 / Mathf.Max(3, slots);

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            walls.Clear();
            pool.Clear();
            halfSize = stage.CameraSize;

            background.Vertical = false;
            background.Init(stage);

            MiniGameObstacle source = !string.IsNullOrEmpty(PlayerObjectId)
                ? new MiniGameObstacle { objectId = PlayerObjectId }
                : new MiniGameObstacle { characterId = characterId };
            player = MiniGameFigure.Create(stage, source, "FlyerPlayer", null, Color.white, 1, 1, 1, playerSortingOrder);
            player.pivot.localPosition = new Vector3(PlayerXLocal, 0, 0);
            player.PlayAnim(null);
            flyAnimOn = false;

            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            velocity = 0;
            started = false;
            invulnerableUntil = 0;
            hitAnimUntil = 0;
            wallTimer = 0.5f;
            playTime = 0;
            bonus = 0;
            levelOver = false;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            walls.Clear();
            pool.Clear();
            player = null;
            hearts.Clear();
        }

        float PlayerXLocal => -halfSize + playerX;

        void Update()
        {
            if (!IsPlaying || player == null) return;
            float dt = Time.deltaTime;
            hearts.Tick(dt);
            player.Fit(Vector2.one * playerSize, playerScale);

            bool touch = Input.GetMouseButtonDown(0) && stage.ScreenToStage(Input.mousePosition, out _)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow);
            if (!started) {
                // Floats until the first touch
                player.pivot.localPosition = new Vector3(PlayerXLocal, Mathf.Sin(Time.time * 3) * 0.25f, 0);
                player.pivot.localRotation = Quaternion.identity;
                SetPlayerScale();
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
            if (!levelOver) SpawnWalls(dt);
            MoveWalls(speed * dt);
            if (!IsPlaying) return;

            SetScore(bonus);
            if (levelOver && walls.Count == 0 && background.ReachedEnd(PlayerXLocal))
                Finish(true);
        }

        float Difficulty => Mathf.Lerp(1, Mathf.Max(1, maxDifficulty), difficultyTime > 0 ? playTime / difficultyTime : 1);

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
            if (Time.time < invulnerableUntil || !IsPlaying) return;
            stage.PlayEffect(MiniGameEffect.Crash, at, 1);
            livesLeft--;
            hearts.Show(livesLeft);
            if (player.character != null && !string.IsNullOrEmpty(playerHitAnim)) {
                player.PlayAnim(playerHitAnim);
                hitAnimUntil = Time.time + 0.6f;
                flyAnimOn = false;
            }
            if (livesLeft <= 0) {
                Finish();
                return;
            }
            invulnerableUntil = Time.time + invulnerableTime;
        }

        // --- Walls ---

        void SpawnWalls(float dt)
        {
            wallTimer -= dt;
            if (wallTimer > 0) return;
            wallTimer = wallInterval / Difficulty;

            int count = Mathf.Max(3, slots);
            Wall w = new Wall {
                x = halfSize + SlotSize,
                gapSlots = Mathf.Clamp(Mathf.RoundToInt(gapSize), 1, Mathf.Min(4, count - 1))
            };
            w.gapStart = Random.Range(0, count - w.gapSlots + 1);
            for (int i = 0; i < count; i++) {
                if (i >= w.gapStart && i < w.gapStart + w.gapSlots) continue;
                MiniGameObstacle source = wallFigures.Count > 0 ? wallFigures[Random.Range(0, wallFigures.Count)] : null;
                MiniGameFigure f = Get(source, placeholderColor);
                f.pivot.localPosition = new Vector3(w.x, SlotY(i), 0);
                f.pivot.localRotation = Quaternion.identity;
                f.PlayAnim(charactersAnim);
                w.figures.Add(f);
            }
            if (!string.IsNullOrEmpty(grabbableObjectId) && Random.value * 100 < grabbablePercent) {
                w.grabbable = Get(new MiniGameObstacle { objectId = grabbableObjectId }, Color.yellow);
                w.grabbable.pivot.localPosition = new Vector3(w.x, GapCenterY(w), 0);
            }
            walls.Add(w);
        }

        float SlotY(int slot) => -halfSize + (slot + 0.5f) * SlotSize;
        float GapCenterY(Wall w) => -halfSize + (w.gapStart + w.gapSlots * 0.5f) * SlotSize;

        MiniGameFigure Get(MiniGameObstacle source, Color color)
        {
            string key = MiniGameFigure.KeyOf(source);
            MiniGameFigure f = pool.Find(p => !p.active && p.key == key);
            if (f == null) {
                f = MiniGameFigure.Create(stage, source, "WallFigure", null, color, 1, charactersScale, objectsScale, wallsSortingOrder);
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
                foreach (MiniGameFigure f in w.figures) {
                    f.Fit(Vector2.one * slot * figureFill, f.configScale);
                    f.pivot.localPosition = new Vector3(w.x, f.pivot.localPosition.y, 0);
                    f.pivot.localScale = Vector3.one * Mathf.Max(MiniGameFigure.MinScale, f.scale);
                }
                if (w.grabbable != null) {
                    w.grabbable.Fit(Vector2.one * slot * 0.7f, w.grabbable.configScale);
                    float bob = Mathf.Sin(Time.time * 4 + w.x) * 0.1f;
                    w.grabbable.pivot.localPosition = new Vector3(w.x, GapCenterY(w) + bob, 0);
                    w.grabbable.Measure();
                    if (player.shape.Overlaps(w.grabbable.shape)) {
                        Vector3 at = w.grabbable.Center;
                        stage.PlayEffect(MiniGameEffect.Grab, at, 1);
                        bonus += MiniGameScoring.Grabbable;
                        ReportPointsWon(MiniGameScoring.Grabbable, at);
                        w.grabbable.SetActive(false);
                        w.grabbable = null;
                    }
                }

                // The blocks of the wall: below and above the gap
                if (HitsWall(w, 0, w.gapStart) || HitsWall(w, w.gapStart + w.gapSlots, Mathf.Max(3, slots))) {
                    Hit(player.Center);
                    if (!IsPlaying) return;
                }

                if (!w.passed && w.x < PlayerXLocal - slot * 0.5f) {
                    w.passed = true;
                    bonus += MiniGameScoring.WallPassed;
                    ReportPointsWon(MiniGameScoring.WallPassed, stage.Content.TransformPoint(new Vector3(w.x, GapCenterY(w), 0)));
                }

                if (w.x < -halfSize - slot) {
                    foreach (MiniGameFigure f in w.figures) f.SetActive(false);
                    if (w.grabbable != null) w.grabbable.SetActive(false);
                    walls.RemoveAt(i--);
                }
            }
        }

        bool HitsWall(Wall w, int from, int to) => to > from && player.shape.Overlaps(WallRect(w, from, to));

        // From slot "from" to slot "to" (not included), in the world (what HitShape measures)
        Rect WallRect(Wall w, int from, int to)
        {
            float slot = SlotSize;
            float halfW = slot * Mathf.Clamp01(wallHitWidth) * 0.5f;
            Vector3 min = stage.Content.TransformPoint(new Vector3(w.x - halfW, -halfSize + from * slot, 0));
            Vector3 max = stage.Content.TransformPoint(new Vector3(w.x + halfW, -halfSize + to * slot, 0));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
