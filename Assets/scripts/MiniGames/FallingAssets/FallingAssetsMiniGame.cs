using System.Collections.Generic;
using BoardItems.Characters;
using MiniGames.Runner;
using MiniGames.Shooter;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.FallingAssets
{
    // Catching game: things fall from the top and the main character (or object), at the bottom, catches them moving
    // left and right (it goes where the finger touches; the arrows / A D too). The goods (FallingDesign.goods) give
    // points; the bad ones (the obstacles of the config) take a life, and the game is over without lives. With a level
    // time, the game is won when it is over. Score: the goods caught (MiniGameScoring.Caught)
    public class FallingAssetsMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("What falls (a config replaces them)")]
        [Tooltip("To catch: objects, up to 3 (characters are skipped)")]
        [SerializeField] List<MiniGameObstacle> goods = new List<MiniGameObstacle>();
        [Tooltip("To avoid: objects, up to 3 (characters are skipped)")]
        [SerializeField] List<MiniGameObstacle> bads = new List<MiniGameObstacle>();

        [Header("Game design (defaults: a config with 0 uses these)")]
        [SerializeField] int lives = 3;
        [SerializeField] float fallSpeed = 3;
        [Tooltip("Seconds between one thing falling and the next one")]
        [SerializeField] float spawnInterval = 0.9f;
        [Tooltip("Percentage of the things that fall that are to avoid")]
        [SerializeField] float badPercent = 30;
        [SerializeField] float playerSpeed = 14;
        [Tooltip("Difficulty at the end of the curve (1 = it doesn't grow). Difficulty 2: things fall twice as often")]
        [SerializeField] float maxDifficulty = 2.5f;
        [Tooltip("Seconds the difficulty takes to go from 1 to Max Difficulty (then it stays)")]
        [SerializeField] float difficultyTime = 60;
        [Tooltip("How much of the difficulty goes to the speed of the fall (1: at difficulty 2 twice as fast)")]
        [SerializeField] float difficultySpeedShare = 0.5f;
        [Tooltip("Animation of the main character when it catches a good one. Empty: it keeps walking")]
        [SerializeField] string catchAnim;

        [Header("Main character")]
        [Tooltip("Distance from the bottom of the view to its feet")]
        [SerializeField] float floorMargin = 0.4f;
        [Tooltip("Scale of the main character (the scale of the config goes on top of it)")]
        [SerializeField] float playerBaseScale = 0.6f;
        [Tooltip("Distance from the edges of the view its center never passes")]
        [SerializeField] float sideMargin = 0.6f;
        [Tooltip("Part of each of its pieces that counts to catch (1 = the whole piece; less forgives the edges)")]
        [SerializeField] float pieceHitFactor = 0.85f;
        [Tooltip("Seconds it can't catch a bad one after catching one (it blinks)")]
        [SerializeField] float invulnerableTime = 1.2f;
        [Tooltip("Seconds of the animation of catching (then it walks again)")]
        [SerializeField] float catchAnimTime = 0.6f;
        [SerializeField] int playerSortingOrder = 20;

        [Header("Things that fall")]
        [Tooltip("Scale of the things that fall (the scales of the config go on top of it)")]
        [SerializeField] float itemBaseScale = 0.45f;
        [Tooltip("How much they sway to the sides while they fall")]
        [SerializeField] float swayAmplitude = 0.25f;
        [SerializeField] float swayFrequency = 0.8f;
        [Tooltip("Degrees the objects swing while they fall (the characters stay upright)")]
        [SerializeField] float swingAngle = 15;
        [Tooltip("Of each kind, ready to be used again at most")]
        [SerializeField] int maxPoolSize = 24;
        [SerializeField] Color placeholderGoodColor = new Color(0.35f, 0.8f, 0.4f);
        [SerializeField] Color placeholderBadColor = new Color(0.9f, 0.35f, 0.3f);
        [SerializeField] int itemsSortingOrder = 10;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        [Header("Level")]
        [Tooltip("Seconds of the level: when it is over the game is won. 0 = endless (it ends without lives)")]
        [SerializeField] float levelDuration = 0;

        // The inspector values, before any config is applied: the defaults of the values a config can leave at 0
        bool defaultsKept;
        FallingDesign defaults;
        // What a config has and this game does not use, kept to be saved again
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
            defaults = new FallingDesign {
                lives = lives,
                fallSpeed = fallSpeed,
                spawnInterval = spawnInterval,
                badPercent = badPercent,
                playerSpeed = playerSpeed,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                catchAnim = catchAnim
            };
        }

        static FallingDesign Design(MiniGameConfig config)
        {
            FallingDesign d = config.falling ??= new FallingDesign();
            d.goods ??= new List<MiniGameObstacle>();
            return d;
        }

        // --- Editor ---

        // The tab "Juego": the main one, what to catch and what to avoid (objects, up to 3 of each)
        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            FallingDesign d = Design(config);
            parts.Figure("Jugador",
                () => config.PlayerIsObject ? config.playerObjectId : config.playerCharacterId,
                () => config.PlayerIsObject,
                (id, isObject) => {
                    if (string.IsNullOrEmpty(id)) return;
                    config.playerObjectId = isObject ? id : null;
                    if (!isObject) config.playerCharacterId = id;
                },
                clearable: false);
            DescribeObjects(parts, "Para atrapar", d.goods, MaxEach);
            DescribeObjects(parts, "Para esquivar", config.obstacles, MaxEach);
        }

        // What falls: objects, up to 3 of each kind (none of a kind: a colored square)
        const int MaxEach = 3;

        static List<MiniGameObstacle> FallingObjects(List<MiniGameObstacle> list)
        {
            List<MiniGameObstacle> copy = CopyFigures(list);
            RemoveCharacters(copy, MaxEach);
            return copy;
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            FallingDesign d = Design(config);
            RemoveCharacters(d.goods, MaxEach);
            RemoveCharacters(config.obstacles, MaxEach);
            if (d.lives <= 0) d.lives = defaults.lives;
            if (d.fallSpeed <= 0) d.fallSpeed = defaults.fallSpeed;
            if (d.spawnInterval <= 0) d.spawnInterval = defaults.spawnInterval;
            if (d.badPercent == 0) d.badPercent = defaults.badPercent;
            if (d.playerSpeed <= 0) d.playerSpeed = defaults.playerSpeed;
            if (d.maxDifficulty <= 0) d.maxDifficulty = defaults.maxDifficulty;
            if (d.difficultyTime <= 0) d.difficultyTime = defaults.difficultyTime;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.Crash, MiniGameEffect.Grab, MiniGameEffect.Destroy };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            FallingDesign d = Design(config);
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Number("Velocidad de caída", () => d.fallSpeed, v => { if (v > 0) d.fallSpeed = v; });
            settings.Number("Segundos entre caídas", () => d.spawnInterval, v => { if (v > 0) d.spawnInterval = Mathf.Max(0.1f, v); });
            // 0 is the default: none to avoid is saved as a negative number
            settings.Range("Porcentaje de cosas para esquivar", 0, 100, 1,
                () => Mathf.Max(0, d.badPercent), v => d.badPercent = v > 0 ? Mathf.Min(100, v) : -1);
            settings.Number("Velocidad del jugador", () => d.playerSpeed, v => { if (v > 0) d.playerSpeed = v; });
            settings.Number("Dificultad final (1 = no aumenta, 2 = el doble)", () => d.maxDifficulty, v => { if (v > 0) d.maxDifficulty = Mathf.Max(1, v); });
            settings.Number("Segundos hasta la dificultad final", () => d.difficultyTime, v => { if (v > 0) d.difficultyTime = v; });
            settings.Animation("Animación al atrapar", "Sigue caminando", () => d.catchAnim, v => d.catchAnim = v);
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            FallingDesign d = config.falling ?? new FallingDesign();
            lives = d.lives > 0 ? d.lives : defaults.lives;
            fallSpeed = d.fallSpeed > 0 ? d.fallSpeed : defaults.fallSpeed;
            spawnInterval = d.spawnInterval > 0 ? d.spawnInterval : defaults.spawnInterval;
            badPercent = d.badPercent == 0 ? defaults.badPercent : Mathf.Clamp(d.badPercent, 0, 100);
            playerSpeed = d.playerSpeed > 0 ? d.playerSpeed : defaults.playerSpeed;
            maxDifficulty = d.maxDifficulty > 0 ? Mathf.Max(1, d.maxDifficulty) : defaults.maxDifficulty;
            difficultyTime = d.difficultyTime > 0 ? d.difficultyTime : defaults.difficultyTime;
            catchAnim = d.catchAnim;
            goods = FallingObjects(d.goods);
            bads = FallingObjects(config.obstacles);
            levelDuration = Mathf.Max(0, config.levelDuration);
            background.BackgroundId = config.backgroundId;
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            charactersAnim = config.charactersAnim;
            playerHitAnim = config.playerHitAnim;
        }

        public override bool UsesHeroEmotions => true;
        protected override bool OneBackgroundByDefault => true;

        // Only the one of the player catching a bad one: what falls are objects
        public override bool UsesDefaultAnim => false;
        public override bool UsesCrashedAnims => false;

        public override MiniGameConfig GetConfig()
        {
            // What it does not use, as it came
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.levelDuration = levelDuration;
            config.playerScale = playerScale;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.charactersAnim = charactersAnim;
            config.playerHitAnim = playerHitAnim;
            config.falling = new FallingDesign {
                goods = FallingObjects(goods),
                lives = lives,
                fallSpeed = fallSpeed,
                spawnInterval = spawnInterval,
                badPercent = badPercent > 0 ? badPercent : -1,
                playerSpeed = playerSpeed,
                maxDifficulty = maxDifficulty,
                difficultyTime = difficultyTime,
                catchAnim = catchAnim
            };
            config.obstacles = FallingObjects(bads);
            config.Normalize();
            return config;
        }

        // --- Play ---

        // Something that falls: pooled by what it shows (characters take a while to load)
        class Item
        {
            public MiniGameFigure figure;
            public bool good;
            public float baseX;
            public float time;
            public float swayPhase;
        }

        readonly List<Item> pool = new List<Item>();

        Transform player;            // pivot at its feet
        Transform playerContent;
        CharacterManager character;  // null when the main one is an object
        SpriteRenderer[] playerRenderers;
        bool playerAligned;
        readonly HitShape playerShape = new HitShape();
        float playerTargetX;
        float facing = 1;
        float catchAnimUntil;
        bool walking;
        // Another animation played (catching, hit): walk or idle again once it is over
        bool animOver;
        float playerPulse;

        int livesLeft;
        float invulnerableUntil;
        float spawnTimer;
        float playTime;
        int bonus;
        float halfSize;
        float lastSpawnX;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            pool.Clear();
            hearts.Clear();
            halfSize = stage.CameraSize;

            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            background.Init(stage);
            // The inspector may have characters, or more: objects only, up to 3 of each
            RemoveCharacters(goods, MaxEach);
            RemoveCharacters(bads, MaxEach);

            SpawnPlayer();
            // One of each ready from the start: their pieces load while the first ones fall
            foreach (MiniGameObstacle o in goods) Prepare(o, true);
            foreach (MiniGameObstacle o in bads) Prepare(o, false);

            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft);
            hearts.Show(livesLeft);
            invulnerableUntil = 0;
            spawnTimer = 0.5f;
            playTime = 0;
            bonus = 0;
            lastSpawnX = 0;
            catchAnimUntil = 0;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            player = null;
            playerContent = null;
            character = null;
            pool.Clear();
            hearts.Clear();
        }

        void Update()
        {
            if (!IsPlaying || player == null)
                return;
            float dt = Time.deltaTime;
            playTime += dt;

            MovePlayer(dt);
            MeasurePlayer();
            UpdateBlink();
            hearts.Tick(dt);

            Spawn(dt);
            MoveItems(dt);
            if (!IsPlaying) return;

            SetScore(bonus);
            if (levelDuration > 0 && playTime >= levelDuration)
                Finish(true);
        }

        // --- Difficulty: from 1 to maxDifficulty in difficultyTime seconds, then it stays ---

        float Difficulty => Mathf.Lerp(1, Mathf.Max(1, maxDifficulty), difficultyTime > 0 ? playTime / difficultyTime : 1);
        float FallSpeedNow => fallSpeed * (1 + (Difficulty - 1) * Mathf.Max(0, difficultySpeedShare));

        // --- Main character ---

        void SpawnPlayer()
        {
            if (!string.IsNullOrEmpty(PlayerObjectId)) {
                character = null;
                playerContent = stage.SpawnObject(PlayerObjectId, Vector3.zero).transform;
            } else {
                character = stage.SpawnCharacter(characterId, Vector3.zero);
                playerContent = character.transform;
            }
            player = BottomPivot.Wrap(playerContent, "FallingPlayer");
            player.localPosition = new Vector3(0, -halfSize + floorMargin, 0);
            player.localScale = Vector3.one * PlayerScale;
            SortingGroup sorting = DepthSortedGroup.AddTo(player.gameObject);
            sorting.sortingOrder = playerSortingOrder;
            playerTargetX = 0;
            facing = 1;
            walking = false;
            animOver = false;
            playerPulse = 0;
            playerRenderers = null;
            playerAligned = false;
            MiniGameFigure.PlayAnim(character, null);
            MeasurePlayer();
        }

        float PlayerScale => playerBaseScale * (playerScale > 0 ? playerScale : 1);

        // It goes where the finger touches (anywhere over the view); the arrows / A D too
        void MovePlayer(float dt)
        {
            if (Input.GetMouseButton(0) && stage.ScreenToStage(Input.mousePosition, out Vector3 point))
                playerTargetX = point.x;
            float keys = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1 : 0)
                - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1 : 0);
            if (keys != 0)
                playerTargetX = player.localPosition.x + keys * playerSpeed * dt;
            float limit = halfSize - sideMargin;
            playerTargetX = Mathf.Clamp(playerTargetX, -limit, limit);

            Vector3 pos = player.localPosition;
            float x = Mathf.MoveTowards(pos.x, playerTargetX, playerSpeed * dt);
            float moved = x - pos.x;
            player.localPosition = new Vector3(x, -halfSize + floorMargin, 0);

            // Looks where it goes; walks while it moves
            bool moving = Mathf.Abs(moved) > 0.0001f;
            if (moving) facing = Mathf.Sign(moved);
            if (playerPulse > 0) playerPulse = Mathf.Max(0, playerPulse - dt * 4);
            float bounce = 1 + Mathf.Sin((1 - playerPulse) * Mathf.PI) * 0.15f * (playerPulse > 0 ? 1 : 0);
            float s = PlayerScale * bounce;
            player.localScale = new Vector3(s * facing, s, s);
            if (character != null && Time.time >= catchAnimUntil && (moving != walking || animOver)) {
                walking = moving;
                animOver = false;
                MiniGameFigure.PlayAnim(character, walking ? Data.Instance.characterAnimsManager.defaultWalk.name : null);
            }
        }

        // Standing on the floor (an object every frame: its items load later) and its pieces measured to catch
        void MeasurePlayer()
        {
            bool isObject = character == null;
            if (isObject || playerRenderers == null || playerRenderers.Length == 0)
                playerRenderers = BottomPivot.GetRenderers(playerContent, itemsOnly: isObject);
            if (!playerAligned || isObject)
                playerAligned = BottomPivot.Align(player, playerContent, playerRenderers, moveChildren: isObject) && !isObject;
            playerShape.Measure(playerRenderers, pieceHitFactor);
        }

        void UpdateBlink()
        {
            bool visible = Time.time >= invulnerableUntil || Mathf.Repeat(Time.time * 10, 1) < 0.5f;
            foreach (SpriteRenderer sr in playerRenderers ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = !visible;
        }

        // --- What falls ---

        void Spawn(float dt)
        {
            spawnTimer -= dt;
            if (spawnTimer > 0) return;
            spawnTimer = spawnInterval / Difficulty;

            bool hasGoods = goods.Count > 0, hasBads = bads.Count > 0;
            bool bad = hasBads && badPercent > 0 && (!hasGoods || Random.value * 100 < badPercent);
            // Without anything set: colored squares, so the game can still be played
            MiniGameObstacle source = null;
            if (bad) source = bads[Random.Range(0, bads.Count)];
            else if (hasGoods) source = goods[Random.Range(0, goods.Count)];

            Item item = Get(source, !bad);
            if (item == null) return;
            // Not right where the last one fell
            float limit = halfSize - sideMargin;
            float x = Random.Range(-limit, limit);
            if (Mathf.Abs(x - lastSpawnX) < 1) x = Mathf.Clamp(x + (x > lastSpawnX ? 1 : -1) * 1.5f, -limit, limit);
            lastSpawnX = x;
            item.baseX = x;
            item.time = 0;
            item.swayPhase = Random.value * Mathf.PI * 2;
            item.figure.pivot.localPosition = new Vector3(x, halfSize + 1, 0);
            item.figure.pivot.localRotation = Quaternion.identity;
            item.figure.SetActive(true);
        }

        // One of them not falling now, or a new one
        Item Get(MiniGameObstacle source, bool good)
        {
            string key = MiniGameFigure.KeyOf(source);
            Item free = pool.Find(i => !i.figure.active && i.figure.key == key && i.good == good);
            if (free != null) return free;
            if (pool.FindAll(i => i.figure.key == key && i.good == good).Count >= maxPoolSize) return null;
            return Create(source, good);
        }

        void Prepare(MiniGameObstacle source, bool good)
        {
            string key = MiniGameFigure.KeyOf(source);
            if (pool.Exists(i => i.figure.key == key && i.good == good)) return;
            Create(source, good);
        }

        Item Create(MiniGameObstacle source, bool good)
        {
            MiniGameFigure figure = MiniGameFigure.Create(stage, source, good ? "Good" : "Bad", null,
                good ? placeholderGoodColor : placeholderBadColor, itemBaseScale, charactersScale, objectsScale,
                itemsSortingOrder);
            // The squares are small: a bit bigger
            if (figure.key == "square") {
                figure.scale *= 1.5f;
                figure.pivot.localScale = Vector3.one * figure.scale;
            }
            figure.SetActive(false);
            Item item = new Item { figure = figure, good = good };
            pool.Add(item);
            return item;
        }

        void MoveItems(float dt)
        {
            float speed = FallSpeedNow;
            float bottom = -halfSize - 1;
            foreach (Item item in pool) {
                MiniGameFigure f = item.figure;
                if (!f.active) continue;
                item.time += dt;
                Vector3 pos = f.pivot.localPosition;
                pos.y -= speed * dt;
                float wave = Mathf.Sin(item.time * swayFrequency * Mathf.PI * 2 + item.swayPhase);
                pos.x = item.baseX + wave * swayAmplitude;
                f.pivot.localPosition = pos;
                if (f.character == null)
                    f.pivot.localRotation = Quaternion.Euler(0, 0, wave * swingAngle);
                if (pos.y < bottom) {
                    // Missed: nothing happens
                    f.SetActive(false);
                    continue;
                }
                f.Measure();
                if (!playerShape.Overlaps(f.shape)) continue;
                if (item.good) {
                    OnCaught(item);
                } else if (Time.time >= invulnerableUntil) {
                    OnCaughtBad(item);
                    if (!IsPlaying) return;
                }
            }
        }

        void OnCaught(Item item)
        {
            Vector3 at = item.figure.Center;
            item.figure.SetActive(false);
            stage.PlayEffect(MiniGameEffect.Grab, at, item.figure.scale);
            bonus += MiniGameScoring.Caught;
            ReportPointsWon(MiniGameScoring.Caught, at);
            playerPulse = 1;
            PlayEmotion(character, true);
            if (character != null && !string.IsNullOrEmpty(catchAnim)) {
                MiniGameFigure.PlayAnim(character, catchAnim);
                catchAnimUntil = Time.time + catchAnimTime;
                animOver = true;
            }
        }

        void OnCaughtBad(Item item)
        {
            Vector3 at = item.figure.Center;
            item.figure.SetActive(false);
            livesLeft--;
            // The last life: the death of the main character
            stage.PlayEffect(livesLeft <= 0 ? MiniGameEffect.Destroy : MiniGameEffect.Crash, at, PlayerScale);
            hearts.Show(livesLeft);
            PlayEmotion(character, false);
            if (character != null && !string.IsNullOrEmpty(playerHitAnim)) {
                MiniGameFigure.PlayAnim(character, playerHitAnim);
                catchAnimUntil = Time.time + catchAnimTime;
                animOver = true;
            }
            if (livesLeft <= 0) {
                Finish();
                return;
            }
            invulnerableUntil = Time.time + invulnerableTime;
        }
    }
}
