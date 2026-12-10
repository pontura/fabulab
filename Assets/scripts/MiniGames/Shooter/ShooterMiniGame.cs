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
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 1);
        [SerializeField] ShooterEnemies enemies = new ShooterEnemies();

        [Header("Ship")]
        [Tooltip("Y where the ship starts (the bottom of the view is -Camera Size)")]
        [SerializeField] float shipStartY = -3.2f;
        [Tooltip("Scale of the ship (the scale of the main one in the config goes on top of it)")]
        [SerializeField] float shipScale = 0.5f;
        [Tooltip("Distance from the edges of the view the ship never passes")]
        [SerializeField] float shipMargin = 0.6f;
        [Tooltip("How much the ship moves per distance dragged (1 = the same as the finger)")]
        [SerializeField] float dragSensitivity = 1;
        [Tooltip("Fraction of its size that counts as a hit (1 = the whole drawing)")]
        [SerializeField] float shipHitFactor = 0.5f;
        [Tooltip("Seconds it can't be hit after losing a life (it blinks)")]
        [SerializeField] float invulnerableTime = 1.5f;
        [Tooltip("State of the animator of the character while it flies. Empty or missing: idle")]
        [SerializeField] string flyAnim = "";
        [SerializeField] int shipSortingOrder = 20;

        [Header("Shots")]
        [SerializeField] Color bulletColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] Vector2 bulletSize = new Vector2(0.12f, 0.4f);
        [Tooltip("Shots in the view at most")]
        [SerializeField] int maxBullets = 40;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [SerializeField] float scrollSpeed = 3;
        [SerializeField] float shipSpeed = 12;
        [Tooltip("Shots per second")]
        [SerializeField] float fireRate = 4;
        [SerializeField] float bulletSpeed = 12;
        [Tooltip("Seconds between enemies")]
        [SerializeField] float spawnInterval = 1.2f;
        [SerializeField] float enemySpeed = 2.5f;
        [SerializeField] string enemyPattern = ShooterPatterns.Mixed;
        [SerializeField] int enemyLife = 1;
        [SerializeField] int lives = 3;

        [Header("Level")]
        [Tooltip("Seconds of the level. 0 = endless (it only ends when the ship loses its lives)")]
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

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new ShooterDesign {
                scrollSpeed = scrollSpeed,
                shipSpeed = shipSpeed,
                fireRate = fireRate,
                bulletSpeed = bulletSpeed,
                spawnInterval = spawnInterval,
                enemySpeed = enemySpeed,
                enemyPattern = enemyPattern,
                enemyLife = enemyLife,
                lives = lives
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
            if (d.lives <= 0) d.lives = defaults.lives;
        }

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            ShooterDesign d = Design(config);
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Velocidad del escenario", () => d.scrollSpeed, v => { if (v > 0) d.scrollSpeed = v; });
            settings.Number("Velocidad de la nave", () => d.shipSpeed, v => { if (v > 0) d.shipSpeed = v; });
            settings.Number("Disparos por segundo", () => d.fireRate, v => { if (v > 0) d.fireRate = v; });
            settings.Number("Velocidad de los disparos", () => d.bulletSpeed, v => { if (v > 0) d.bulletSpeed = v; });
            settings.Number("Segundos entre enemigos", () => d.spawnInterval, v => { if (v > 0) d.spawnInterval = Mathf.Max(0.1f, v); });
            settings.Number("Velocidad de los enemigos", () => d.enemySpeed, v => { if (v > 0) d.enemySpeed = v; });
            settings.Number("Disparos para destruir un enemigo", () => d.enemyLife, v => d.enemyLife = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Choice("Movimiento de los enemigos", ShooterPatterns.Labels, ShooterPatterns.Values,
                () => d.enemyPattern, v => d.enemyPattern = v);
        }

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
            lives = d.lives > 0 ? d.lives : defaults.lives;

            levelDuration = Mathf.Max(0, config.levelDuration);
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            playerHitAnim = config.playerHitAnim;
            characterHitAnim = config.characterHitAnim;
            othersOnCrashAnim = config.othersOnCrashAnim;
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = config.startBackgroundId;
            background.EndBackgroundId = config.endBackgroundId;
            enemies.CharactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            enemies.ObjectsScale = config.ObjectsScale;
            enemies.CharactersAnim = config.charactersAnim;
            enemies.GrabbableId = config.grabbableObjectId;
            List<ObstacleCharacter> list = new List<ObstacleCharacter>();
            foreach (MiniGameObstacle o in config.obstacles)
                list.Add(new ObstacleCharacter { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            enemies.Characters = list;
            parallaxObjectIds = new List<string>(config.parallaxObjectIds ?? new List<string>());
        }

        // Kept to be saved again (the shooter does not show them yet)
        List<string> parallaxObjectIds = new List<string>();

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = base.GetConfig();
            config.backgroundId = background.BackgroundId;
            config.startBackgroundId = background.StartBackgroundId;
            config.endBackgroundId = background.EndBackgroundId;
            config.grabbableObjectId = enemies.GrabbableId;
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
                lives = lives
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
            public bool active;
        }

        Transform ship;              // pivot at the center of what it draws
        Transform shipContent;
        CharacterManager character;  // null when the main one is an object
        SpriteRenderer[] shipRenderers;
        bool shipCentered;
        Vector3 shipTarget;
        Vector3 shipCenter;
        float shipRadius;

        readonly List<Bullet> bullets = new List<Bullet>();
        float fireTime;
        float distance;
        int bonus;
        float playTime;
        int livesLeft;
        float invulnerableUntil;
        bool dragging;
        Vector2 lastPointer;
        float halfSize;

        public int LivesLeft => livesLeft;

        public override void Play()
        {
            stage.Clear();
            background.Clear();
            enemies.Clear();
            bullets.Clear();
            halfSize = stage.CameraSize;

            background.Vertical = true;
            background.Init(stage);

            enemies.Pattern = enemyPattern;
            enemies.Speed = enemySpeed;
            enemies.SpawnInterval = spawnInterval;
            enemies.Life = enemyLife;
            enemies.Init(stage);

            SpawnShip();

            fireTime = 0;
            distance = 0;
            bonus = 0;
            playTime = 0;
            livesLeft = Mathf.Max(1, lives);
            invulnerableUntil = 0;
            dragging = false;
            ResetScore();
            IsPlaying = true;
        }

        void SpawnShip()
        {
            float s = shipScale * (playerScale > 0 ? playerScale : 1);
            if (!string.IsNullOrEmpty(PlayerObjectId)) {
                character = null;
                shipContent = stage.SpawnObject(PlayerObjectId, Vector3.zero).transform;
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
            distance += step;
            background.Tick(step);
            enemies.Tick(dt, ship.localPosition.x);

            Fire(dt);
            MoveBullets(dt);

            if (Time.time >= invulnerableUntil
                && enemies.HitsShip(shipCenter, shipRadius, out Vector3 hitAt, out CharacterManager hitCharacter)) {
                OnShipHit(hitAt, hitCharacter);
                if (!IsPlaying) return;
            }
            enemies.Collect(shipCenter, shipRadius, position => {
                AddPoints(MiniGameScoring.Grabbable, position);
                stage.PlayEffect(MiniGameEffect.Grab, position, ship.localScale.x);
            });
            UpdateScore();

            // The time of the level is over: no more enemies, and the end background comes down
            if (levelDuration > 0 && !background.IsEnding && playTime >= levelDuration) {
                enemies.Spawning = false;
                background.ShowEnd();
            }
            if (background.IsEnding && background.ReachedEnd(ship.localPosition.y))
                OnLevelEnd();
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

        // Centered on its pivot (an object every frame: its items load later) and measured for the hits
        void MeasureShip()
        {
            bool isObject = character == null;
            if (isObject || shipRenderers == null || shipRenderers.Length == 0)
                shipRenderers = BottomPivot.GetRenderers(shipContent, itemsOnly: isObject);
            if (!shipCentered || isObject)
                shipCentered = CenterPivot.Align(ship, shipContent, shipRenderers, moveChildren: isObject) && !isObject;
            if (CenterPivot.GetBounds(shipRenderers, out Bounds bounds)) {
                shipCenter = bounds.center;
                shipRadius = Mathf.Min(bounds.extents.x, bounds.extents.y) * shipHitFactor;
            } else {
                shipCenter = ship.position;
                shipRadius = 0.3f * ship.localScale.x;
            }
        }

        void UpdateBlink()
        {
            bool visible = Time.time >= invulnerableUntil || Mathf.Repeat(Time.time * 10, 1) < 0.5f;
            foreach (SpriteRenderer sr in shipRenderers ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = !visible;
        }

        void OnShipHit(Vector3 enemyCenter, CharacterManager hitCharacter)
        {
            stage.PlayEffect(MiniGameEffect.Crash, shipCenter, ship.localScale.x);
            livesLeft--;
            if (livesLeft > 0) {
                invulnerableUntil = Time.time + invulnerableTime;
                return;
            }
            // No lives left: the game is over
            foreach (SpriteRenderer sr in shipRenderers ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = false;
            string idle = Data.Instance.characterAnimsManager.defaultIdle.name;
            if (character != null)
                character.SetAnim(string.IsNullOrEmpty(playerHitAnim) ? idle : playerHitAnim);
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
                Bullet b = GetFreeBullet();
                if (b == null) return;
                // From the top of the ship
                Vector3 from = stage.Content.InverseTransformPoint(shipCenter + Vector3.up * shipRadius);
                b.transform.localPosition = new Vector3(from.x, from.y, -0.1f);
                SetActive(b, true);
            }
        }

        void MoveBullets(float dt)
        {
            float top = halfSize + 1;
            float radius = Mathf.Max(bulletSize.x, bulletSize.y) * 0.5f;
            foreach (Bullet b in bullets) {
                if (!b.active) continue;
                Vector3 pos = b.transform.localPosition;
                pos.y += bulletSpeed * dt;
                b.transform.localPosition = pos;
                if (pos.y > top) {
                    SetActive(b, false);
                    continue;
                }
                if (enemies.Shoot(b.transform.position, radius, OnEnemyDestroyed))
                    SetActive(b, false);
            }
        }

        void OnEnemyDestroyed(Vector3 center, CharacterManager enemyCharacter)
        {
            stage.PlayEffect(MiniGameEffect.Crash, center, ship.localScale.x);
            AddPoints(MiniGameScoring.EnemyDestroyed, center);
        }

        Bullet GetFreeBullet()
        {
            Bullet free = bullets.Find(b => !b.active);
            if (free != null || bullets.Count >= maxBullets)
                return free;
            SpriteRenderer sr = stage.CreatePlaceholder("Bullet", bulletColor, Vector3.zero, new Vector3(bulletSize.x, bulletSize.y, 1));
            sr.sortingOrder = shipSortingOrder - 1;
            Bullet b = new Bullet { transform = sr.transform };
            bullets.Add(b);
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
