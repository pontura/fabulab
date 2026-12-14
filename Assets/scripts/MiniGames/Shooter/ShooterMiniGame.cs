using System.Collections.Generic;
using BoardItems.Characters;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Shooter
{
    // Vertical ship shooter: the world scrolls down, the ship (the main character or object) moves dragging the finger
    // (or with the arrows / WASD) and always shoots up. The enemies come down from the top (the obstacles of the config);
    // touching one costs a life. Score = distance + the enemies destroyed + the grabbables collected.
    // The level ends like the runner: when its time is over the end background comes down, and the game is won when
    // its center reaches the ship
    public class ShooterMiniGame : MiniGame
    {
        [Tooltip("Speed Factor: how fast the backgrounds go by, relative to the speed of the scenery (less: the " +
                 "enemies seem to come down faster)")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0.7f);
        [SerializeField] ShooterEnemies enemies = new ShooterEnemies();
        [Tooltip("Minigame editor: slots of objects for the enemies (each one can be left empty). The enemies are " +
                 "never characters")]
        [SerializeField] int enemyObjectSlots = 4;

        // The tab "Juego": the 3 ships (objects, never a character), the enemies and the 3 power-ups
        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            ShooterDesign d = Design(config);
            parts.Object("Nave 1", () => config.playerObjectId, id => config.playerObjectId = id, clearable: false);
            parts.Object("Nave 2", () => d.ship2ObjectId, id => d.ship2ObjectId = id);
            parts.Object("Nave 3", () => d.ship3ObjectId, id => d.ship3ObjectId = id);
            DescribeObstacles(config, parts, "Enemigo", 0, enemyObjectSlots);
            parts.Object("Power-up bomba", () => d.bombObjectId, id => d.bombObjectId = id);
            parts.Object("Power-up teletransporte", () => d.teleportObjectId, id => d.teleportObjectId = id);
            parts.Object("Power-up strong", () => d.strongObjectId, id => d.strongObjectId = id);
        }

        [Header("Ship")]
        [Tooltip("Y where the ship starts (the bottom of the view is -Camera Size)")]
        [SerializeField] float shipStartY = -3.2f;
        [Tooltip("Scale of the ship (the scale of the main one in the config goes on top of it)")]
        [SerializeField] float shipScale = 0.5f;
        [Tooltip("Distance from the edges of the view the ship never passes")]
        [SerializeField] float shipMargin = 0.6f;
        [Tooltip("How much the ship moves per distance dragged (1 = the same as the finger)")]
        [SerializeField] float dragSensitivity = 1;
        [Tooltip("Part of each of its pieces that counts as a hit (1 = the whole piece; less forgives the edges)")]
        [SerializeField] float shipPieceHitFactor = 0.85f;
        [Tooltip("Seconds it can't be hit after losing a life (it blinks)")]
        [SerializeField] float invulnerableTime = 1.5f;
        [Tooltip("State of the animator of the character while it flies. Empty or missing: idle")]
        [SerializeField] string flyAnim = "";
        [SerializeField] int shipSortingOrder = 20;

        [Header("Shots")]
        [Tooltip("Color of the shots of the ship (a config may choose another one)")]
        [SerializeField] Color bulletColor = new Color(1f, 0.85f, 0.2f);
        [Tooltip("Color of the shots of the enemies (a config may choose another one)")]
        [SerializeField] Color enemyBulletColor = new Color(1f, 0.3f, 0.3f);
        [SerializeField] Vector2 bulletSize = new Vector2(0.12f, 0.4f);
        [Tooltip("Shots in the view at most (of the ship; the same for the ones of the enemies)")]
        [SerializeField] int maxBullets = 60;
        [Tooltip("Speed of the shots of the enemies (world units per second)")]
        [SerializeField] float enemyBulletSpeed = 6;
        [Tooltip("Ship 2: distance between its 2 parallel shots")]
        [SerializeField] float doubleShotSpacing = 0.35f;
        [Tooltip("Ship 3: angle of its 2 diagonal shots (one to each side of the straight one)")]
        [SerializeField] float spreadAngle = 15;

        [Header("Upgrades and power-ups (ids of objects: a config replaces them)")]
        [Tooltip("The ship after the first power-up strong. Empty: it keeps the one it had")]
        [SerializeField] string ship2ObjectId;
        [Tooltip("The ship after the second power-up strong. Empty: it keeps the one it had")]
        [SerializeField] string ship3ObjectId;
        [Tooltip("Power-up bomb: destroys every enemy in the view. Empty: it doesn't come")]
        [SerializeField] string bombObjectId;
        [Tooltip("Power-up teleport: the ship goes up a whole background very fast, without losing lives. Empty: it doesn't come")]
        [SerializeField] string teleportObjectId;
        [Tooltip("Power-up strong: the next ship (1 -> 2 -> 3), that shoots more. Empty: it doesn't come")]
        [SerializeField] string strongObjectId;
        [Tooltip("How fast the world goes by during the teleport (world units per second)")]
        [SerializeField] float teleportSpeed = 30;
        [Tooltip("Seconds it still can't be hit after the teleport")]
        [SerializeField] float afterTeleportInvulnerableTime = 0.5f;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [SerializeField] float scrollSpeed = 3;
        [SerializeField] float shipSpeed = 12;
        [Tooltip("Shots per second")]
        [SerializeField] float fireRate = 4;
        [SerializeField] float bulletSpeed = 12;
        [Tooltip("Seconds between enemies")]
        [SerializeField] float spawnInterval = 1.2f;
        [SerializeField] float enemySpeed = 2.5f;
        [Tooltip("Not used (the movement depends on the slot of the enemy): kept to be saved again")]
        [SerializeField] string enemyPattern = ShooterPatterns.Mixed;
        [SerializeField] int enemyLife = 1;
        [Tooltip("Difficulty at the end of the curve (1 = it doesn't grow). Difficulty 2: twice as many enemies")]
        [SerializeField] float maxDifficulty = 3;
        [Tooltip("Seconds the difficulty takes to go from 1 to Max Difficulty (then it stays)")]
        [SerializeField] float difficultyTime = 60;

        [Header("Difficulty curve")]
        [Tooltip("How much of the difficulty goes to the speed of the enemies (1: at difficulty 2 they go twice as " +
                 "fast; 0.5: 1.5 times; 0: the same speed, only more of them)")]
        [SerializeField] float difficultySpeedShare = 0.4f;

        [Header("Level")]
        [Tooltip("Seconds of the level. 0 = endless (it only ends when the ship 1 is hit)")]
        [SerializeField] float levelDuration = 0;

        [Header("Animations (clip names of CharacterAnimsManager.all, empty = default)")]
        [SerializeField] string playerHitAnim;
        [SerializeField] string characterHitAnim;
        [SerializeField] string othersOnCrashAnim;
        [Tooltip("Scale of the main character or object (1 = the default size)")]
        [SerializeField] float playerScale = 1;

        // The inspector values, before any config is applied: the defaults of the values a config can leave at 0
        bool defaultsKept;
        ShooterDesign defaults;
        Color defaultBulletColor;
        Color defaultEnemyBulletColor;
        // The colors of the shots chosen in the config (UIPaletteColors), kept to be saved again. Empty: the defaults
        string playerShotColor;
        string enemyShotColor;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaultBulletColor = bulletColor;
            defaultEnemyBulletColor = enemyBulletColor;
            defaults = new ShooterDesign {
                scrollSpeed = scrollSpeed,
                shipSpeed = shipSpeed,
                fireRate = fireRate,
                bulletSpeed = bulletSpeed,
                spawnInterval = spawnInterval,
                enemySpeed = enemySpeed,
                enemyPattern = enemyPattern,
                enemyLife = enemyLife,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime
            };
        }

        static ShooterDesign Design(MiniGameConfig config)
        {
            return config.shooter ??= new ShooterDesign();
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            ShooterDesign d = Design(config);
            if (d.scrollSpeed <= 0) d.scrollSpeed = defaults.scrollSpeed;
            if (d.shipSpeed <= 0) d.shipSpeed = defaults.shipSpeed;
            if (d.fireRate <= 0) d.fireRate = defaults.fireRate;
            if (d.bulletSpeed <= 0) d.bulletSpeed = defaults.bulletSpeed;
            if (d.spawnInterval <= 0) d.spawnInterval = defaults.spawnInterval;
            if (d.enemySpeed <= 0) d.enemySpeed = defaults.enemySpeed;
            if (string.IsNullOrEmpty(d.enemyPattern)) d.enemyPattern = defaults.enemyPattern;
            if (d.enemyLife <= 0) d.enemyLife = defaults.enemyLife;
            if (d.maxDifficulty <= 0) d.maxDifficulty = defaults.maxDifficulty;
            if (d.difficultyTime <= 0) d.difficultyTime = defaults.difficultyTime;
        }

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            ShooterDesign d = Design(config);
            settings.Number("Velocidad del escenario", () => d.scrollSpeed, v => { if (v > 0) d.scrollSpeed = v; });
            settings.Number("Velocidad de la nave", () => d.shipSpeed, v => { if (v > 0) d.shipSpeed = v; });
            settings.Number("Disparos por segundo", () => d.fireRate, v => { if (v > 0) d.fireRate = v; });
            settings.Number("Velocidad de los disparos", () => d.bulletSpeed, v => { if (v > 0) d.bulletSpeed = v; });
            settings.Number("Segundos entre enemigos", () => d.spawnInterval, v => { if (v > 0) d.spawnInterval = Mathf.Max(0.1f, v); });
            settings.Number("Velocidad de los enemigos", () => d.enemySpeed, v => { if (v > 0) d.enemySpeed = v; });
            settings.Number("Disparos para destruir un enemigo", () => d.enemyLife, v => d.enemyLife = Mathf.Max(1, Mathf.RoundToInt(v)));
            // The difficulty curve: more enemies and faster as the game goes on
            settings.Number("Dificultad final (1 = no aumenta, 2 = el doble)", () => d.maxDifficulty, v => { if (v > 0) d.maxDifficulty = Mathf.Max(1, v); });
            settings.Number("Segundos hasta la dificultad final", () => d.difficultyTime, v => { if (v > 0) d.difficultyTime = v; });
            settings.Color("Color de los disparos de la nave", UIPaletteColors.DefaultLabel, () => d.playerShotColor, v => d.playerShotColor = v);
            settings.Color("Color de los disparos de los enemigos", UIPaletteColors.DefaultLabel, () => d.enemyShotColor, v => d.enemyShotColor = v);
            // How the enemies move is not a setting: it depends on their slot (ShooterPatterns.ForSlot)
        }

        // The ships and the enemies are objects: no animations of characters
        public override bool UsesCharacterAnims => false;
        public override bool UsesHeroEmotions => true;

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            ShooterDesign d = config.shooter ?? new ShooterDesign();
            scrollSpeed = d.scrollSpeed > 0 ? d.scrollSpeed : defaults.scrollSpeed;
            shipSpeed = d.shipSpeed > 0 ? d.shipSpeed : defaults.shipSpeed;
            fireRate = d.fireRate > 0 ? d.fireRate : defaults.fireRate;
            bulletSpeed = d.bulletSpeed > 0 ? d.bulletSpeed : defaults.bulletSpeed;
            spawnInterval = d.spawnInterval > 0 ? d.spawnInterval : defaults.spawnInterval;
            enemySpeed = d.enemySpeed > 0 ? d.enemySpeed : defaults.enemySpeed;
            enemyPattern = !string.IsNullOrEmpty(d.enemyPattern) ? d.enemyPattern : defaults.enemyPattern;
            enemyLife = d.enemyLife > 0 ? d.enemyLife : defaults.enemyLife;
            maxDifficulty = d.maxDifficulty > 0 ? Mathf.Max(1, d.maxDifficulty) : defaults.maxDifficulty;
            difficultyTime = d.difficultyTime > 0 ? d.difficultyTime : defaults.difficultyTime;
            playerShotColor = d.playerShotColor;
            enemyShotColor = d.enemyShotColor;
            bulletColor = UIPaletteColors.TryGet(playerShotColor, out Color playerColor) ? playerColor : defaultBulletColor;
            enemyBulletColor = UIPaletteColors.TryGet(enemyShotColor, out Color enemyColor) ? enemyColor : defaultEnemyBulletColor;
            ship2ObjectId = d.ship2ObjectId;
            ship3ObjectId = d.ship3ObjectId;
            bombObjectId = d.bombObjectId;
            teleportObjectId = d.teleportObjectId;
            strongObjectId = d.strongObjectId;

            levelDuration = Mathf.Max(0, config.levelDuration);
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            playerHitAnim = config.playerHitAnim;
            characterHitAnim = config.characterHitAnim;
            othersOnCrashAnim = config.othersOnCrashAnim;
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = StartBackground(config);
            background.EndBackgroundId = EndBackground(config);
            enemies.CharactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            enemies.ObjectsScale = config.ObjectsScale;
            enemies.CharactersAnim = config.charactersAnim;
            // Not used by the shooter (the power-ups instead): kept to be saved again
            grabbableObjectId = config.grabbableObjectId;
            List<ObstacleCharacter> list = new List<ObstacleCharacter>();
            // The enemies are objects only (a config may have characters, ex: copied from a runner: they don't come)
            foreach (MiniGameObstacle o in config.obstacles)
                if (o.IsObject)
                    list.Add(new ObstacleCharacter { objectId = o.objectId, scale = o.scale });
            enemies.Characters = list;
            parallaxObjectIds = new List<string>(config.parallaxObjectIds ?? new List<string>());
        }

        // Kept to be saved again (the shooter does not use them)
        List<string> parallaxObjectIds = new List<string>();
        string grabbableObjectId;

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = base.GetConfig();
            config.backgroundId = background.BackgroundId;
            config.startBackgroundId = background.StartBackgroundId;
            config.endBackgroundId = background.EndBackgroundId;
            config.grabbableObjectId = grabbableObjectId;
            config.levelDuration = levelDuration;
            config.playerScale = playerScale;
            config.charactersScale = enemies.CharactersScale;
            config.objectsScale = enemies.ObjectsScale;
            config.charactersAnim = enemies.CharactersAnim;
            config.playerHitAnim = playerHitAnim;
            config.characterHitAnim = characterHitAnim;
            config.othersOnCrashAnim = othersOnCrashAnim;
            config.parallaxObjectIds = new List<string>(parallaxObjectIds);
            config.shooter = new ShooterDesign {
                scrollSpeed = scrollSpeed,
                shipSpeed = shipSpeed,
                fireRate = fireRate,
                bulletSpeed = bulletSpeed,
                spawnInterval = spawnInterval,
                enemySpeed = enemySpeed,
                enemyPattern = enemyPattern,
                enemyLife = enemyLife,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                playerShotColor = playerShotColor,
                enemyShotColor = enemyShotColor,
                ship2ObjectId = ship2ObjectId,
                ship3ObjectId = ship3ObjectId,
                bombObjectId = bombObjectId,
                teleportObjectId = teleportObjectId,
                strongObjectId = strongObjectId
            };
            foreach (ObstacleCharacter o in enemies.Characters)
                config.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            config.Normalize();
            return config;
        }

        // --- Play ---

        class Bullet
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Vector3 direction; // in the space of the stage, normalized
            public bool active;
        }

        Transform ship;              // pivot at the center of what it draws
        Transform shipContent;
        CharacterManager character;  // null when the main one is an object
        // 0, 1, 2: ship 1, 2, 3 (the power-up strong goes to the next one). Each one shoots more
        int shipLevel;
        string shipObjectId;         // the object it shows now (null: the character)
        // Distance the world still goes by fast (the teleport). > 0: it can't be hit
        float teleportLeft;
        bool Teleporting => teleportLeft > 0;
        SpriteRenderer[] shipRenderers;
        bool shipCentered;
        Vector3 shipTarget;
        // Its pieces, measured every frame
        readonly HitShape shipShape = new HitShape();
        Vector3 ShipCenter => shipShape.IsEmpty ? ship.position : shipShape.Center;

        readonly List<Bullet> bullets = new List<Bullet>();
        float fireTime;
        float distance;
        int bonus;
        float playTime;
        float invulnerableUntil;
        bool dragging;
        Vector2 lastPointer;
        float halfSize;

        // The lives are the ships: ship 1 has one (a hit ends the game), ship 2 two, ship 3 three. Each hit goes
        // back one ship
        public int LivesLeft => shipLevel + 1;

        public override void Play()
        {
            stage.Clear();
            background.Clear();
            enemies.Clear();
            bullets.Clear();
            enemyBullets.Clear(); // the stage destroys the GameObjects
            halfSize = stage.CameraSize;

            background.Vertical = true;
            background.Init(stage);

            enemies.Speed = enemySpeed;
            enemies.SpawnInterval = spawnInterval;
            enemies.Life = enemyLife;
            enemies.PowerUps = new Dictionary<string, string> {
                { ShooterPowerUps.Bomb, bombObjectId },
                { ShooterPowerUps.Teleport, teleportObjectId },
                { ShooterPowerUps.Strong, strongObjectId }
            };
            enemies.Init(stage);
            enemies.OnFire -= OnEnemyFire;
            enemies.OnFire += OnEnemyFire;

            shipLevel = 0;
            teleportLeft = 0;
            SpawnShip();

            fireTime = 0;
            distance = 0;
            bonus = 0;
            playTime = 0;
            invulnerableUntil = 0;
            dragging = false;
            ResetScore();
            IsPlaying = true;
        }

        void SpawnShip()
        {
            float s = shipScale * (playerScale > 0 ? playerScale : 1);
            shipObjectId = ShipObjectId(0);
            if (!string.IsNullOrEmpty(shipObjectId)) {
                character = null;
                shipContent = stage.SpawnObject(shipObjectId, Vector3.zero).transform;
            } else {
                character = stage.SpawnCharacter(characterId, Vector3.zero);
                shipContent = character.transform;
                PlayAnim(flyAnim, Data.Instance.characterAnimsManager.defaultIdle.name);
            }
            ship = BottomPivot.Wrap(shipContent, "MiniGameShip");
            ship.localPosition = new Vector3(0, shipStartY, 0);
            ship.localScale = Vector3.one * s;
            SortingGroup sorting = DepthSortedGroup.AddTo(ship.gameObject);
            sorting.sortingOrder = shipSortingOrder;
            shipTarget = ship.localPosition;
            shipRenderers = null;
            shipCentered = false;
            MeasureShip();
        }

        // The object of that ship (0, 1, 2): the main object, ship 2, ship 3. Empty ones keep the one before
        // (null: the main one is the character)
        string ShipObjectId(int level)
        {
            string[] ids = { PlayerObjectId, ship2ObjectId, ship3ObjectId };
            for (int i = Mathf.Clamp(level, 0, ids.Length - 1); i >= 0; i--)
                if (!string.IsNullOrEmpty(ids[i])) return ids[i];
            return null;
        }

        // The power-up strong: the next ship
        void UpgradeShip()
        {
            if (shipLevel < 2)
                SetShipLevel(shipLevel + 1);
        }

        // Ship 1, 2 or 3 (0, 1, 2): it changes the object it shows when that ship has its own
        void SetShipLevel(int level)
        {
            shipLevel = Mathf.Clamp(level, 0, 2);
            string id = ShipObjectId(shipLevel);
            if (string.IsNullOrEmpty(id) || id == shipObjectId) return;
            if (shipContent != null) Destroy(shipContent.gameObject);
            character = null;
            shipObjectId = id;
            shipContent = stage.SpawnObject(id, Vector3.zero).transform;
            shipContent.SetParent(ship, false);
            shipContent.localPosition = Vector3.zero;
            shipRenderers = null;
            shipCentered = false;
            MeasureShip();
        }

        public override void Stop()
        {
            base.Stop();
            ship = null;
            shipContent = null;
            character = null;
        }

        void Update()
        {
            if (!IsPlaying || ship == null)
                return;
            float dt = Time.deltaTime;
            playTime += dt;

            MoveShip(dt);
            MeasureShip();
            UpdateBlink();

            float step = scrollSpeed * dt;
            // The teleport: the world goes by much faster (the enemies too) until a whole background went by
            if (Teleporting) {
                float fast = Mathf.Min(Mathf.Max(teleportSpeed, scrollSpeed) * dt, teleportLeft);
                teleportLeft -= fast;
                step = Mathf.Max(step, fast);
                if (!Teleporting)
                    invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + afterTeleportInvulnerableTime);
            }
            distance += step;
            ApplyDifficulty();
            background.Tick(step);
            enemies.Tick(dt, ship.localPosition.x, ship.localPosition.y, step - scrollSpeed * dt);

            Fire(dt);
            MoveBullets(dt);
            MoveEnemyBullets(dt);
            if (!IsPlaying) return;

            if (!Teleporting && Time.time >= invulnerableUntil
                && enemies.HitsShip(shipShape, out Vector3 hitAt, out CharacterManager hitCharacter)) {
                OnShipHit(hitAt, hitCharacter);
                if (!IsPlaying) return;
            }
            enemies.Collect(shipShape, OnPowerUp);
            UpdateScore();

            // The time of the level is over: no more enemies, and the end background comes down
            if (levelDuration > 0 && !background.IsEnding && playTime >= levelDuration) {
                enemies.Spawning = false;
                background.ShowEnd();
            }
            if (background.IsEnding && background.ReachedEnd(ship.localPosition.y))
                OnLevelEnd();
        }

        // --- Difficulty curve: from 1 to maxDifficulty in difficultyTime seconds, then it stays ---

        public float Difficulty =>
            Mathf.Lerp(1, Mathf.Max(1, maxDifficulty), difficultyTime > 0 ? playTime / difficultyTime : 1);

        // More enemies (less time between them, and more of them together) and faster
        void ApplyDifficulty()
        {
            float difficulty = Difficulty;
            // Without a curve (max difficulty 1) as many together as from the start of the game
            enemies.Progress = maxDifficulty > 1 && difficultyTime > 0 ? Mathf.Clamp01(playTime / difficultyTime) : 1;
            enemies.SpawnInterval = spawnInterval / difficulty;
            enemies.Speed = enemySpeed * (1 + (difficulty - 1) * Mathf.Max(0, difficultySpeedShare));
        }

        // --- Power-ups (ShooterPowerUps) ---

        void OnPowerUp(Vector3 position, string powerUp)
        {
            AddPoints(MiniGameScoring.Grabbable, position);
            PlayEmotion(character, true);
            stage.PlayEffect(MiniGameEffect.Grab, position, ship.localScale.x);
            switch (powerUp) {
                case ShooterPowerUps.Bomb:
                    enemies.DestroyAllInView(OnEnemyDestroyed);
                    ClearEnemyBullets();
                    break;
                case ShooterPowerUps.Teleport:
                    // A whole background (at the speed of the backgrounds)
                    teleportLeft = background.TileSize / Mathf.Max(0.01f, background.SpeedFactor);
                    break;
                case ShooterPowerUps.Strong:
                    UpgradeShip();
                    break;
            }
        }

        // --- Ship ---

        // Dragging moves it as much as the finger moved (anywhere on the screen); the arrows / WASD too.
        // It goes towards where it should be at shipSpeed at most
        void MoveShip(float dt)
        {
            if (Input.GetMouseButtonDown(0)) {
                dragging = true;
                lastPointer = Input.mousePosition;
            } else if (!Input.GetMouseButton(0))
                dragging = false;
            if (dragging) {
                Vector2 pointer = Input.mousePosition;
                // The view is a square as big as it fits in the screen
                float worldPerPixel = halfSize * 2 / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
                shipTarget += (Vector3)((pointer - lastPointer) * worldPerPixel * dragSensitivity);
                lastPointer = pointer;
            }
            Vector3 keys = new Vector3(
                (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1 : 0),
                0);
            if (keys != Vector3.zero)
                shipTarget = ship.localPosition + keys.normalized * shipSpeed * dt;

            float limit = halfSize - shipMargin;
            shipTarget.x = Mathf.Clamp(shipTarget.x, -limit, limit);
            shipTarget.y = Mathf.Clamp(shipTarget.y, -limit, limit);
            shipTarget.z = 0;
            ship.localPosition = Vector3.MoveTowards(ship.localPosition, shipTarget, shipSpeed * dt);
        }

        // Centered on its pivot (an object every frame: its items load later) and its pieces measured for the hits
        void MeasureShip()
        {
            bool isObject = character == null;
            if (isObject || shipRenderers == null || shipRenderers.Length == 0)
                shipRenderers = BottomPivot.GetRenderers(shipContent, itemsOnly: isObject);
            if (!shipCentered || isObject)
                shipCentered = CenterPivot.Align(ship, shipContent, shipRenderers, moveChildren: isObject) && !isObject;
            shipShape.Measure(shipRenderers, shipPieceHitFactor);
        }

        void UpdateBlink()
        {
            bool visible = Time.time >= invulnerableUntil || Mathf.Repeat(Time.time * 10, 1) < 0.5f;
            foreach (SpriteRenderer sr in shipRenderers ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = !visible;
        }

        void OnShipHit(Vector3 enemyCenter, CharacterManager hitCharacter)
        {
            PlayEmotion(character, false);
            // Ship 2 or 3: back to the one before (it blinks a while). Ship 1: the game is over
            stage.PlayEffect(shipLevel > 0 ? MiniGameEffect.Crash : MiniGameEffect.Destroy, ShipCenter, ship.localScale.x);
            if (shipLevel > 0) {
                SetShipLevel(shipLevel - 1);
                invulnerableUntil = Time.time + invulnerableTime;
                return;
            }
            // The ship is destroyed: only the particles of the crash are seen until the game over
            ship.gameObject.SetActive(false);
            if (!string.IsNullOrEmpty(othersOnCrashAnim))
                enemies.PlayOnCharacters(othersOnCrashAnim);
            Finish();
        }

        void OnLevelEnd()
        {
            if (character != null)
                PlayAnim(flyAnim, Data.Instance.characterAnimsManager.defaultIdle.name);
            Finish(true);
        }

        // Plays the state if the animator of the character has it, else the fallback
        void PlayAnim(string state, string fallback)
        {
            if (character == null) return;
            Animator animator = character.GetComponent<Animator>();
            foreach (string name in new[] { state, fallback }) {
                if (string.IsNullOrEmpty(name)) continue;
                if (animator == null || animator.HasState(0, Animator.StringToHash(name))) {
                    character.SetAnim(name);
                    return;
                }
            }
        }

        // --- Shots ---

        void Fire(float dt)
        {
            fireTime += dt;
            float interval = 1 / Mathf.Max(0.1f, fireRate);
            while (fireTime >= interval) {
                fireTime -= interval;
                // From the top of the ship (of what it draws)
                Vector3 top = shipShape.IsEmpty ? ship.position
                    : new Vector3(shipShape.Bounds.center.x, shipShape.Bounds.yMax, ship.position.z);
                Vector3 from = stage.Content.InverseTransformPoint(top);
                from.z = -0.1f;
                switch (shipLevel) {
                    case 0: // ship 1: one shot
                        Shoot(from, 0);
                        break;
                    case 1: // ship 2: 2 parallel shots, side by side
                        Shoot(from + Vector3.left * doubleShotSpacing * 0.5f, 0);
                        Shoot(from + Vector3.right * doubleShotSpacing * 0.5f, 0);
                        break;
                    default: // ship 3: one straight up and 2 in diagonal, one to each side
                        Shoot(from, 0);
                        Shoot(from, -spreadAngle);
                        Shoot(from, spreadAngle);
                        break;
                }
            }
        }

        // A shot from that position of the stage. angle: degrees from straight up (positive: to the left)
        void Shoot(Vector3 from, float angle)
        {
            Bullet b = GetFreeBullet(bullets, "Bullet");
            if (b == null) return;
            Quaternion rotation = Quaternion.Euler(0, 0, angle);
            b.direction = rotation * Vector3.up;
            b.transform.localPosition = from;
            b.transform.localRotation = rotation;
            b.renderer.color = bulletColor;
            SetActive(b, true);
        }

        // --- Shots of the enemies (ShooterEnemies.OnFire): they cost a life like touching an enemy ---

        readonly List<Bullet> enemyBullets = new List<Bullet>();

        // from: world space. triple: 3 shots, the straight one and one to each side (like the ship 3, but down)
        void OnEnemyFire(Vector3 from, Vector3 direction, bool triple)
        {
            if (!IsPlaying) return;
            Vector3 local = stage.Content.InverseTransformPoint(from);
            local.z = -0.1f;
            EnemyShoot(local, direction, 0);
            if (triple) {
                EnemyShoot(local, direction, -spreadAngle);
                EnemyShoot(local, direction, spreadAngle);
            }
        }

        void EnemyShoot(Vector3 from, Vector3 direction, float angle)
        {
            Bullet b = GetFreeBullet(enemyBullets, "EnemyBullet");
            if (b == null) return;
            b.direction = Quaternion.Euler(0, 0, angle) * direction;
            b.transform.localPosition = from;
            b.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-b.direction.x, b.direction.y) * Mathf.Rad2Deg);
            b.renderer.color = enemyBulletColor;
            SetActive(b, true);
        }

        void MoveEnemyBullets(float dt)
        {
            float limit = halfSize + 1;
            bool canBeHit = !Teleporting && Time.time >= invulnerableUntil;
            foreach (Bullet b in enemyBullets) {
                if (!b.active) continue;
                Vector3 pos = b.transform.localPosition + b.direction * enemyBulletSpeed * dt;
                b.transform.localPosition = pos;
                if (Mathf.Abs(pos.y) > limit || Mathf.Abs(pos.x) > limit) {
                    SetActive(b, false);
                    continue;
                }
                if (!canBeHit || !shipShape.Overlaps(HitShape.ToRect(b.renderer.bounds))) continue;
                SetActive(b, false);
                OnShipHit(b.transform.position, null);
                return; // the ship lost a life (or the game is over)
            }
        }

        // The bomb takes the shots of the enemies too
        void ClearEnemyBullets()
        {
            foreach (Bullet b in enemyBullets)
                if (b.active) SetActive(b, false);
        }

        void MoveBullets(float dt)
        {
            float limit = halfSize + 1;
            foreach (Bullet b in bullets) {
                if (!b.active) continue;
                Vector3 pos = b.transform.localPosition + b.direction * bulletSpeed * dt;
                b.transform.localPosition = pos;
                if (pos.y > limit || Mathf.Abs(pos.x) > limit) {
                    SetActive(b, false);
                    continue;
                }
                if (enemies.Shoot(HitShape.ToRect(b.renderer.bounds), OnEnemyDestroyed))
                    SetActive(b, false);
            }
        }

        void OnEnemyDestroyed(Vector3 center, CharacterManager enemyCharacter)
        {
            stage.PlayEffect(MiniGameEffect.Explosion, center, ship.localScale.x);
            AddPoints(MiniGameScoring.EnemyDestroyed, center);
            PlayEmotion(character, true);
        }

        Bullet GetFreeBullet(List<Bullet> list, string name)
        {
            Bullet free = list.Find(b => !b.active);
            if (free != null || list.Count >= maxBullets)
                return free;
            SpriteRenderer sr = stage.CreatePlaceholder(name, Color.white, Vector3.zero, new Vector3(bulletSize.x, bulletSize.y, 1));
            sr.sortingOrder = shipSortingOrder - 1;
            Bullet b = new Bullet { transform = sr.transform, renderer = sr };
            list.Add(b);
            return b;
        }

        static void SetActive(Bullet b, bool active)
        {
            b.active = active;
            b.transform.gameObject.SetActive(active);
        }

        // --- Score (MiniGameScoring): the distance + the bonus points ---

        void UpdateScore()
        {
            SetScore(Mathf.FloorToInt(distance * MiniGameScoring.PerDistanceUnit) + bonus);
        }

        void AddPoints(int points, Vector3 worldPosition)
        {
            bonus += points;
            ReportPointsWon(points, worldPosition);
        }
    }
}
