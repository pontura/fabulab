using BoardItems.BoardData;
using BoardItems.Characters;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // Runner on 4 lanes: the character runs in place, changes lane with swipe up/down
    // and has to avoid the obstacles. Score = distance traveled
    public class RunnerMiniGame : MiniGame
    {
        [SerializeField] RunnerLanes lanes = new RunnerLanes();
        [SerializeField] SwipeDetector swipe = new SwipeDetector();
        [SerializeField] RunnerObstacles obstacles = new RunnerObstacles();
        [Tooltip("Minigame editor: slots of characters and of objects for the obstacles (each one can be left empty)")]
        [SerializeField] int obstacleCharacterSlots = 4;
        [SerializeField] int obstacleObjectSlots = 4;

        public override bool UsesParallax => true;
        public override bool UsesHeroEmotions => true;

        // The tab "Juego": the main character or object, the obstacles and the object to collect
        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            // One or the other: picking a character empties the object; emptying the object goes back to the character
            parts.Character("Personaje principal", () => config.PlayerIsObject ? null : config.playerCharacterId, id => {
                config.playerCharacterId = id;
                config.playerObjectId = null;
            });
            parts.Object("Objeto principal", () => config.playerObjectId, id => config.playerObjectId = id);
            DescribeObstacles(config, parts, "Obstáculo", obstacleCharacterSlots, obstacleObjectSlots);
            parts.Object("Objeto agarrable", () => config.grabbableObjectId, id => config.grabbableObjectId = id);
            parts.Object("Power-up (te hace invencible)", () => Design(config).powerUpObjectId,
                id => Design(config).powerUpObjectId = id);
        }
        [SerializeField] RunnerBackground background = new RunnerBackground();
        [SerializeField] RunnerParallax parallax = new RunnerParallax();
        [SerializeField] float characterX = -2;
        [Tooltip("Scale of the main character (1 = the default size)")]
        [SerializeField] float playerScale = 1;
        [SerializeField] int startLane = 1;
        [Tooltip("Under the main one, the obstacles and the grabbables (not the parallax)")]
        [SerializeField] RunnerShadowStyle shadows = new RunnerShadowStyle();
        [SerializeField] float laneChangeDuration = 0.18f;

        [Header("Speed (world units per second)")]
        [SerializeField] float startSpeed = 6;
        [SerializeField] float maxSpeed = 14;
        [SerializeField] float acceleration = 0.2f;

        [Header("Level")]
        [Tooltip("Length of the level in seconds. When it is over the end background comes in, and reaching its " +
                 "center ends the game. 0 = endless (it only ends when the character loses)")]
        [SerializeField] float levelDuration = 0;

        [Header("Obstacles")]
        [Tooltip("Speed of the characters walking towards the player (world units per second, on top of the speed " +
                 "of the game). 0 = they walk in place")]
        [SerializeField] float charactersSpeed = 2;
        [Tooltip("Speed of the objects that move on their own (when their direction is not still), on top of the " +
                 "speed of the game")]
        [SerializeField] float objectsSpeed = 2;

        [Header("Animations of the main character (states of its animator)")]
        [Tooltip("Played from the start when the setting is empty (RunnerDesign.playerAnim)")]
        [SerializeField] string runAnim = "run_right";
        [Tooltip("During the whole dash")]
        [SerializeField] string dashAnim = "dash";
        [Tooltip("When it hits an obstacle and the setting is empty")]
        [SerializeField] string crashAnim = "crash";

        [Header("Animations (clip names of CharacterAnimsManager.all, empty = default)")]
        [Tooltip("The main character hits an obstacle. Empty = crashAnim")]
        [SerializeField] string playerHitAnim;
        [Tooltip("A character of the obstacles is hit by the main character. Empty = idle")]
        [SerializeField] string characterHitAnim;
        [Tooltip("A character of the obstacles is gone through by the dash. Empty = it keeps walking")]
        [SerializeField] string characterDashedAnim;
        [Tooltip("The main character, during the whole game. Empty = runAnim")]
        [SerializeField] string playerAnim;
        [Tooltip("The other characters of the obstacles when the main character crashes. Empty = they keep going")]
        [SerializeField] string othersOnCrashAnim;

        [Header("Dash (swipe right / Right key)")]
        [Tooltip("Seconds of the whole dash: it starts at dashSpeed and slows down to the speed of the game. 0 = no dash")]
        [SerializeField] float dashDuration = 1.2f;
        [Tooltip("Speed the dash starts at (world units per second). Never less than the speed of the game")]
        [SerializeField] float dashSpeed = 25;
        [Tooltip("How much the character moves forward during the dash (it comes back before it ends)")]
        [SerializeField] float dashForwardX = 1.2f;

        [Header("Power-up (the object of RunnerDesign.powerUpObjectId)")]
        [Tooltip("Seconds it can't be hit after collecting it (each minigame sets its own, between 1 and 5)")]
        [SerializeField] float powerUpDuration = 3;
        [Tooltip("Times per second the main one blinks while it can't be hit")]
        [SerializeField] float powerUpBlinksPerSecond = 8;
        const float MinPowerUpDuration = 1;
        const float MaxPowerUpDuration = 5;

        [Header("Collision and score")]
        [Tooltip("While it changes lane it hits nothing (it still collects). Each minigame sets its own")]
        [SerializeField] bool noHitsChangingLane;
        [Tooltip("Part of each piece of the main character or object that counts as a hit (1 = the whole piece; less " +
                 "forgives the edges). It touches an obstacle of its lane when a piece of it touches a piece of the obstacle")]
        [SerializeField] float pieceHitFactor = 0.85f;
        [Tooltip("Height over the feet of the main character where the points won are shown (\"+50\"), at its scale")]
        [SerializeField] float pointsHeight = 2.5f;
        // The points are the same for every minigame: MiniGameScoring

        [Header("Lane guides")]
        [SerializeField] bool showLaneGuides = true;
        [Tooltip("Vertical offset of the guides relative to the lane Y (the character pivot)")]
        [SerializeField] float guideOffsetY = 0;
        [Tooltip("Part of the height of each lane that is drawn with its color (the rest, between two lanes, is the separation)")]
        [Range(0.1f, 1)]
        [SerializeField] float laneFill = 0.9f;
        [Tooltip("The looks each minigame can pick in its settings (by name). The first one: the default")]
        [SerializeField] List<RunnerLanePreset> lanePresets = new List<RunnerLanePreset> {
            new RunnerLanePreset { name = "Clásico" },
            new RunnerLanePreset { name = "Pasto", evenLaneColor = new Color(0.45f, 0.75f, 0.35f, 0.6f),
                oddLaneColor = new Color(0.35f, 0.65f, 0.28f, 0.6f), separationColor = new Color(0.25f, 0.45f, 0.2f, 0.7f) },
            new RunnerLanePreset { name = "Ruta", evenLaneColor = new Color(0.3f, 0.3f, 0.32f, 0.7f),
                oddLaneColor = new Color(0.3f, 0.3f, 0.32f, 0.7f), separationColor = new Color(1, 1, 1, 0.85f) }
        };
        // Name of the one used now (empty or not found: the first one)
        string lanePreset;

        RunnerLanePreset CurrentLanePreset {
            get {
                RunnerLanePreset found = lanePresets.Find(p => p != null && p.name == lanePreset);
                return found ?? (lanePresets.Count > 0 ? lanePresets[0] : new RunnerLanePreset());
            }
        }

        string[] LanePresetNames => lanePresets.FindAll(p => p != null).ConvertAll(p => p.name).ToArray();

        // A saved name, or the first one when it is empty or no longer in the list
        string ResolveLanePreset(string name) {
            if (lanePresets.Exists(p => p != null && p.name == name)) return name;
            RunnerLanePreset first = lanePresets.Find(p => p != null);
            return first != null ? first.name : "";
        }

        // The main one: a character, or an object (PlayerObjectId) without animations.
        // player: what moves (the character itself, or the pivot at the bottom of the object)
        Transform player;
        CharacterManager character; // null when it is an object
        Transform playerObject;     // the object inside its pivot (null when it is a character)
        SortingGroup playerSorting;
        RunnerShadow playerShadow; // null: the shadows are off
        float baseScale;
        // The pieces of the main one (objects: its items; characters: all their sprites), measured every frame
        SpriteRenderer[] playerPieces;
        readonly HitShape playerShape = new HitShape();

        int lane;
        float fromY, toY;
        float fromScale, toScale;
        float moveTime = 1; // normalized progress of the lane change (1 = done)

        float speed;
        float distance;
        // Points on top of the distance: grabbables, dashes, characters gone through with the dash
        int bonus;
        float playTime;

        // Time since the dash started. < 0: no dash
        float dashTime = -1;
        // 0..1: how much of the speed of the dash is applied now (1 = dashSpeed, 0 = the speed of the game)
        float dashAmount;
        // 0..1: how much the character is forward now
        float dashForward;

        // Seconds left of the power-up (<= 0: none): it blinks and goes through everything
        float powerUpLeft;

        // The whole dash: it goes through the characters
        bool IsDashing => dashTime >= 0 && dashTime < dashDuration;
        bool IsInvincible => powerUpLeft > 0;
        bool IsChangingLane => moveTime < 1;
        // Scale of the particle effects: the one of the main character (playerScale and the depth of its lane)
        float EffectScale => (baseScale > 0 ? player.localScale.x / baseScale : 1) * (playerScale > 0 ? playerScale : 1);
        // X of the character now (forward during the dash)
        float CharacterX => characterX + dashForwardX * dashForward;

        // The inspector values, before any config is applied: the defaults of the values a config can leave at 0
        bool defaultsKept;
        int defaultLaneCount;
        float defaultStartSpeed, defaultMaxSpeed, defaultDashSpeed, defaultObjectsSpeed, defaultPowerUpDuration;
        float defaultParallaxY;
        float defaultParallaxGap;
        Vector2 defaultObjectsPerScreen, defaultCharactersPerScreen, defaultGrabbablesPerScreen;
        float defaultRampSeconds;
        // The most of each kind per screen, and the most seconds until the most difficulty, in the settings
        public const float MaxPerScreen = 10;
        public const float MaxRampSeconds = 180;
        // The most distance between the objects of the parallax in the settings (world units)
        public const float MaxParallaxGap = 15;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaultObjectsSpeed = objectsSpeed;
            defaultLaneCount = lanes.Count;
            defaultStartSpeed = startSpeed;
            defaultMaxSpeed = maxSpeed;
            defaultDashSpeed = dashSpeed;
            defaultPowerUpDuration = ClampPowerUpDuration(powerUpDuration);
            defaultParallaxY = parallax.Y;
            defaultParallaxGap = ClampParallaxGap(parallax.Gap);
            defaultObjectsPerScreen = obstacles.ObjectsPerScreen;
            defaultCharactersPerScreen = obstacles.CharactersPerScreen;
            defaultGrabbablesPerScreen = obstacles.GrabbablesPerScreen;
            defaultRampSeconds = obstacles.RampSeconds;
        }

        // The design keeps the defaults of the game until one of these settings is changed: then it gets its own
        void EnsureDensity(RunnerDesign design)
        {
            if (design.densitySet) return;
            design.densitySet = true;
            design.objectsMin = defaultObjectsPerScreen.x;
            design.objectsMax = defaultObjectsPerScreen.y;
            design.charactersMin = defaultCharactersPerScreen.x;
            design.charactersMax = defaultCharactersPerScreen.y;
            design.grabbablesMin = defaultGrabbablesPerScreen.x;
            design.grabbablesMax = defaultGrabbablesPerScreen.y;
            design.difficultySeconds = defaultRampSeconds;
        }

        // The min and the max of one kind per screen, as sliders that keep min <= max
        void DescribePerScreen(IMiniGameSettings settings, RunnerDesign design, string what, Vector2 fallback,
            System.Func<RunnerDesign, float> getMin, System.Action<RunnerDesign, float> setMin,
            System.Func<RunnerDesign, float> getMax, System.Action<RunnerDesign, float> setMax)
        {
            settings.Range(what + " por pantalla: mínimo (al empezar)", 0, MaxPerScreen, 0.5f,
                () => design.densitySet ? getMin(design) : fallback.x,
                v => {
                    EnsureDensity(design);
                    v = Mathf.Clamp(v, 0, MaxPerScreen);
                    setMin(design, v);
                    if (getMax(design) < v) setMax(design, v);
                });
            settings.Range(what + " por pantalla: máximo", 0, MaxPerScreen, 0.5f,
                () => design.densitySet ? getMax(design) : fallback.y,
                v => {
                    EnsureDensity(design);
                    v = Mathf.Clamp(v, 0, MaxPerScreen);
                    setMax(design, v);
                    if (getMin(design) > v) setMin(design, v);
                });
        }

        static float ClampParallaxGap(float gap) => Mathf.Clamp(gap, 0, MaxParallaxGap);

        static float ClampPowerUpDuration(float seconds) => Mathf.Clamp(seconds, MinPowerUpDuration, MaxPowerUpDuration);

        // The design of the runner in a config (created if it has none: the defaults of the game)
        static RunnerDesign Design(MiniGameConfig config)
        {
            return config.runner ??= new RunnerDesign();
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            RunnerDesign design = Design(config);
            if (design.laneCount <= 0) design.laneCount = defaultLaneCount;
            if (design.startSpeed <= 0) design.startSpeed = defaultStartSpeed;
            if (design.maxSpeed <= 0) design.maxSpeed = defaultMaxSpeed;
            if (design.dashSpeed <= 0) design.dashSpeed = defaultDashSpeed;
            if (design.objectsSpeed <= 0) design.objectsSpeed = defaultObjectsSpeed;
            design.charactersDirection = RunnerDirections.Resolve(design.charactersDirection, RunnerDirections.Left);
            design.objectsDirection = RunnerDirections.Resolve(design.objectsDirection, RunnerDirections.Still);
            design.lanePreset = ResolveLanePreset(design.lanePreset);
            design.powerUpDuration = design.powerUpDuration > 0
                ? ClampPowerUpDuration(design.powerUpDuration) : defaultPowerUpDuration;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.Grab, MiniGameEffect.Destroy };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            KeepDefaults();
            RunnerDesign design = Design(config);
            settings.Range("Cantidad de carriles", RunnerLanes.MinCount, RunnerLanes.MaxCount, 1,
                () => design.laneCount,
                v => design.laneCount = Mathf.Clamp(Mathf.RoundToInt(v), RunnerLanes.MinCount, RunnerLanes.MaxCount));
            string[] presetNames = LanePresetNames;
            if (presetNames.Length > 1)
                settings.Choice("Estilo de los carriles", presetNames, presetNames,
                    () => ResolveLanePreset(design.lanePreset), v => design.lanePreset = v);
            settings.Number("Velocidad inicial", () => design.startSpeed, v => { if (v > 0) design.startSpeed = v; });
            settings.Number("Velocidad máxima", () => design.maxSpeed, v => { if (v > 0) design.maxSpeed = v; });
            settings.Number("Duración del dash (segundos, 0 = sin dash)",
                () => design.dashDuration, v => design.dashDuration = Mathf.Max(0, v));
            settings.Number("Velocidad máxima del dash", () => design.dashSpeed, v => { if (v > 0) design.dashSpeed = v; });
            settings.Number("Velocidad de los personajes (0 = caminan en el lugar)",
                () => design.charactersSpeed, v => design.charactersSpeed = Mathf.Max(0, v));
            settings.Choice("Dirección de los personajes", RunnerDirections.Labels, RunnerDirections.Values,
                () => RunnerDirections.Resolve(design.charactersDirection, RunnerDirections.Left),
                v => design.charactersDirection = v);
            settings.Number("Velocidad de los objetos (si se mueven)",
                () => design.objectsSpeed, v => { if (v > 0) design.objectsSpeed = v; });
            settings.Choice("Dirección de los objetos", RunnerDirections.Labels, RunnerDirections.Values,
                () => RunnerDirections.Resolve(design.objectsDirection, RunnerDirections.Still),
                v => design.objectsDirection = v);
            settings.Animation("Animación del personaje principal", "Correr",
                () => design.playerAnim, v => design.playerAnim = v);
            settings.Animation("Animación de los personajes atravesados por el dash", "Siguen caminando",
                () => design.characterDashedAnim, v => design.characterDashedAnim = v);
            settings.Range("Duración del power-up (segundos)", MinPowerUpDuration, MaxPowerUpDuration, 0.5f,
                () => design.powerUpDuration, v => design.powerUpDuration = ClampPowerUpDuration(v));
            // Saved as a difference from the default, so the minigames made before keep theirs
            settings.Number("Altura (Y) de los objetos del parallax",
                () => defaultParallaxY + design.parallaxOffsetY, v => design.parallaxOffsetY = v - defaultParallaxY);
            settings.Range("Distancia entre los objetos del parallax (0 = pegados)", 0, MaxParallaxGap, 0.5f,
                () => ClampParallaxGap(defaultParallaxGap + design.parallaxGapOffset),
                v => design.parallaxGapOffset = ClampParallaxGap(v) - defaultParallaxGap);
            // How many come in about a screen of distance, from the min at the start up to the max
            DescribePerScreen(settings, design, "Obstáculos (objetos)", defaultObjectsPerScreen,
                d => d.objectsMin, (d, v) => d.objectsMin = v, d => d.objectsMax, (d, v) => d.objectsMax = v);
            DescribePerScreen(settings, design, "Obstáculos (personajes)", defaultCharactersPerScreen,
                d => d.charactersMin, (d, v) => d.charactersMin = v, d => d.charactersMax, (d, v) => d.charactersMax = v);
            DescribePerScreen(settings, design, "Agarrables", defaultGrabbablesPerScreen,
                d => d.grabbablesMin, (d, v) => d.grabbablesMin = v, d => d.grabbablesMax, (d, v) => d.grabbablesMax = v);
            settings.Range("Segundos hasta llegar a los máximos (0 = desde el principio)", 0, MaxRampSeconds, 5,
                () => design.densitySet ? design.difficultySeconds : defaultRampSeconds,
                v => { EnsureDensity(design); design.difficultySeconds = Mathf.Clamp(v, 0, MaxRampSeconds); });
            settings.Choice("Choca mientras cambia de carril", new[] { "Sí", "No" }, new[] { "yes", "no" },
                () => design.noHitsChangingLane ? "no" : "yes", v => design.noHitsChangingLane = v == "no");
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            RunnerDesign design = config.runner ?? new RunnerDesign();
            lanes.Count = design.laneCount > 0 ? design.laneCount : defaultLaneCount;
            startSpeed = design.startSpeed > 0 ? design.startSpeed : defaultStartSpeed;
            maxSpeed = design.maxSpeed > 0 ? design.maxSpeed : defaultMaxSpeed;
            dashSpeed = design.dashSpeed > 0 ? design.dashSpeed : defaultDashSpeed;
            dashDuration = Mathf.Max(0, design.dashDuration);
            charactersSpeed = Mathf.Max(0, design.charactersSpeed);
            objectsSpeed = design.objectsSpeed > 0 ? design.objectsSpeed : defaultObjectsSpeed;
            obstacles.CharactersDirection = RunnerDirections.Resolve(design.charactersDirection, RunnerDirections.Left);
            obstacles.ObjectsDirection = RunnerDirections.Resolve(design.objectsDirection, RunnerDirections.Still);
            lanePreset = ResolveLanePreset(design.lanePreset);
            characterDashedAnim = design.characterDashedAnim;
            playerAnim = design.playerAnim;
            obstacles.PowerUpId = design.powerUpObjectId;
            powerUpDuration = design.powerUpDuration > 0
                ? ClampPowerUpDuration(design.powerUpDuration) : defaultPowerUpDuration;
            noHitsChangingLane = design.noHitsChangingLane;
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            obstacles.CharactersScale = config.charactersScale;
            obstacles.ObjectsScale = config.objectsScale;
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = StartBackground(config);
            background.EndBackgroundId = EndBackground(config);
            levelDuration = Mathf.Max(0, config.levelDuration);
            playerHitAnim = config.playerHitAnim;
            characterHitAnim = config.characterHitAnim;
            obstacles.CharactersAnim = config.charactersAnim;
            othersOnCrashAnim = config.othersOnCrashAnim;
            parallax.ObjectIds = config.parallaxObjectIds;
            parallax.Y = defaultParallaxY + design.parallaxOffsetY;
            parallax.Gap = ClampParallaxGap(defaultParallaxGap + design.parallaxGapOffset);
            if (design.densitySet) {
                obstacles.ObjectsPerScreen = new Vector2(design.objectsMin, design.objectsMax);
                obstacles.CharactersPerScreen = new Vector2(design.charactersMin, design.charactersMax);
                obstacles.GrabbablesPerScreen = new Vector2(design.grabbablesMin, design.grabbablesMax);
                obstacles.RampSeconds = design.difficultySeconds;
            } else {
                obstacles.ObjectsPerScreen = defaultObjectsPerScreen;
                obstacles.CharactersPerScreen = defaultCharactersPerScreen;
                obstacles.GrabbablesPerScreen = defaultGrabbablesPerScreen;
                obstacles.RampSeconds = defaultRampSeconds;
            }
            List<ObstacleCharacter> list = new List<ObstacleCharacter>();
            foreach (MiniGameObstacle o in config.obstacles)
                list.Add(new ObstacleCharacter { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            obstacles.Characters = list;
            obstacles.GrabbableId = config.grabbableObjectId;
        }

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = base.GetConfig();
            config.backgroundId = background.BackgroundId;
            config.grabbableObjectId = obstacles.GrabbableId;
            config.startBackgroundId = background.StartBackgroundId;
            config.endBackgroundId = background.EndBackgroundId;
            config.levelDuration = levelDuration;
            config.playerScale = playerScale;
            config.charactersScale = obstacles.CharactersScale;
            config.objectsScale = obstacles.ObjectsScale;
            config.runner = new RunnerDesign {
                laneCount = lanes.Count,
                startSpeed = startSpeed,
                maxSpeed = maxSpeed,
                dashDuration = dashDuration,
                dashSpeed = dashSpeed,
                charactersSpeed = charactersSpeed,
                charactersDirection = obstacles.CharactersDirection,
                objectsDirection = obstacles.ObjectsDirection,
                objectsSpeed = objectsSpeed,
                lanePreset = lanePreset,
                characterDashedAnim = characterDashedAnim,
                playerAnim = playerAnim,
                powerUpObjectId = obstacles.PowerUpId,
                powerUpDuration = powerUpDuration,
                noHitsChangingLane = noHitsChangingLane,
                parallaxOffsetY = parallax.Y - defaultParallaxY,
                parallaxGapOffset = parallax.Gap - defaultParallaxGap,
                densitySet = obstacles.ObjectsPerScreen != defaultObjectsPerScreen
                    || obstacles.CharactersPerScreen != defaultCharactersPerScreen
                    || obstacles.GrabbablesPerScreen != defaultGrabbablesPerScreen
                    || !Mathf.Approximately(obstacles.RampSeconds, defaultRampSeconds),
                objectsMin = obstacles.ObjectsPerScreen.x,
                objectsMax = obstacles.ObjectsPerScreen.y,
                charactersMin = obstacles.CharactersPerScreen.x,
                charactersMax = obstacles.CharactersPerScreen.y,
                grabbablesMin = obstacles.GrabbablesPerScreen.x,
                grabbablesMax = obstacles.GrabbablesPerScreen.y,
                difficultySeconds = obstacles.RampSeconds
            };
            config.playerHitAnim = playerHitAnim;
            config.characterHitAnim = characterHitAnim;
            config.charactersAnim = obstacles.CharactersAnim;
            config.othersOnCrashAnim = othersOnCrashAnim;
            config.parallaxObjectIds = new List<string>(parallax.ObjectIds);
            foreach (ObstacleCharacter o in obstacles.Characters)
                config.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            config.Normalize();
            return config;
        }

        public override void Play()
        {
            stage.Clear();
            obstacles.Clear();
            parallax.Clear();
            background.Clear();
            background.Init(stage);
            if (showLaneGuides)
                CreateLaneGuides();
            parallax.Init(stage, background.SortingOrder);

            playTime = 0;
            float scaleFactor = playerScale > 0 ? playerScale : 1;
            if (!string.IsNullOrEmpty(PlayerObjectId)) {
                // An object: inside a pivot at its bottom, so it stands on the lane like the obstacles
                character = null;
                playerObject = stage.SpawnObject(PlayerObjectId, Vector3.zero).transform;
                player = BottomPivot.Wrap(playerObject, "MiniGamePlayer_object_" + PlayerObjectId);
                baseScale = obstacles.Scale * scaleFactor;
            } else {
                character = stage.SpawnCharacter(characterId, Vector3.zero);
                playerObject = null;
                player = character.transform;
                // The same animation the whole game (the dash and the end aside)
                PlayRun();
                baseScale = player.localScale.x * scaleFactor;
            }
            playerSorting = DepthSortedGroup.AddTo(player.gameObject);
            playerPieces = null;
            playerShape.Clear();

            playerShadow = shadows.Create(stage, player.name + "_shadow");
            obstacles.Init(stage, lanes, GetObstacleIds(), shadows);

            swipe.Reset();
            SetLane(lanes.Clamp(startLane), true);
            speed = startSpeed;
            distance = 0;
            dashTime = -1;
            dashAmount = 0;
            dashForward = 0;
            powerUpLeft = 0;
            bonus = 0;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            player = null;
            character = null;
            playerObject = null;
            playerSorting = null;
            playerShadow = null; // the stage destroys it
        }

        void Update()
        {
            if (!IsPlaying || player == null)
                return;
            // The object always stands on the lane (its items load later, and may move)
            if (playerObject != null)
                BottomPivot.Align(player, playerObject, BottomPivot.GetRenderers(playerObject, itemsOnly: true), moveChildren: true);

            switch (swipe.Tick()) {
                case SwipeDirection.Up: SetLane(lane + 1, false); break;
                case SwipeDirection.Down: SetLane(lane - 1, false); break;
                case SwipeDirection.Right: StartDash(); break;
            }
            UpdateLaneChange();
            UpdateDash();

            // The speed of the game keeps growing as always; the dash goes faster than it for a while
            speed = Mathf.Min(maxSpeed, speed + acceleration * Time.deltaTime);
            playTime += Time.deltaTime;
            // The difficulty grows with the time played: more of everything per screen, up to the max
            obstacles.Difficulty = obstacles.RampSeconds > 0 ? Mathf.Clamp01(playTime / obstacles.RampSeconds) : 1;
            float step = Mathf.Lerp(speed, Mathf.Max(dashSpeed, speed), dashAmount) * Time.deltaTime;
            distance += step;
            obstacles.Tick(step, charactersSpeed * Time.deltaTime, objectsSpeed * Time.deltaTime);
            background.Tick(step);
            parallax.Tick(step, background.LoopLeft, background.LoopRight);

            // During the dash it goes through the characters, but an object kills it anyway
            MeasurePlayer();
            playerShadow?.Place(player, playerPieces, baseScale > 0 ? player.localScale.x / baseScale : 1,
                playerSorting.sortingOrder);
            UpdatePowerUp();
            int currentLane = GetCurrentLane();
            // Nothing hits it with the power-up, nor while it changes lane if the minigame says so
            bool canBeHit = !IsInvincible && !(noHitsChangingLane && IsChangingLane);
            if (canBeHit && obstacles.Hits(currentLane, playerShape, IsDashing, out CharacterManager hitCharacter)) {
                OnHit(hitCharacter);
                return;
            }
            // Going through characters with the dash: points (and their animation, if it has one)
            if (IsDashing)
                obstacles.Dash(currentLane, playerShape, c => {
                    AddPoints(MiniGameScoring.DashHit);
                    PlayEmotion(character, true);
                    if (!string.IsNullOrEmpty(characterDashedAnim))
                        c.SetAnim(characterDashedAnim);
                });
            // The grabbables it goes through are collected (the power-up starts, or starts again)
            obstacles.Collect(currentLane, playerShape, (position, isPowerUp) => {
                AddPoints(isPowerUp ? MiniGameScoring.PowerUp : MiniGameScoring.Grabbable);
                PlayEmotion(character, true);
                stage.PlayEffect(MiniGameEffect.Grab, position, EffectScale);
                if (isPowerUp)
                    powerUpLeft = powerUpDuration;
            });
            UpdateScore();

            // The time of the level is over: no more obstacles, and the end background comes in
            if (levelDuration > 0 && !background.IsEnding && playTime >= levelDuration) {
                obstacles.Spawning = false;
                background.ShowEnd();
            }
            if (background.ReachedEnd(CharacterX))
                OnLevelEnd();
        }

        // Where the pieces of the main one are drawn now. An object looks for its items every frame (they load later)
        void MeasurePlayer()
        {
            if (playerObject != null || playerPieces == null || playerPieces.Length == 0)
                playerPieces = playerObject != null
                    ? BottomPivot.GetRenderers(playerObject, itemsOnly: true)
                    : BottomPivot.GetRenderers(player, itemsOnly: false);
            playerShape.Measure(playerPieces, pieceHitFactor);
        }

        // --- Power-up: it blinks while it can't be hit, and is seen again when it ends ---

        void UpdatePowerUp()
        {
            if (powerUpLeft <= 0)
                return;
            powerUpLeft -= Time.deltaTime;
            // Every frame: the items of an object load later, and those must blink too
            SetPlayerVisible(powerUpLeft <= 0 || Mathf.Repeat(powerUpLeft * powerUpBlinksPerSecond, 1) < 0.5f);
        }

        // Hidden without disabling it: its pieces still count to collect (HitShape skips only disabled ones)
        void SetPlayerVisible(bool visible)
        {
            foreach (SpriteRenderer sr in playerPieces ?? new SpriteRenderer[0])
                if (sr != null) sr.forceRenderingOff = !visible;
        }

        // --- Score (MiniGameScoring): the distance traveled + the bonus points ---

        void UpdateScore()
        {
            SetScore(Mathf.FloorToInt(distance * MiniGameScoring.PerDistanceUnit) + bonus);
        }

        // Points won by something (not by the distance): the screens show them over the main character
        void AddPoints(int points)
        {
            bonus += points;
            ReportPointsWon(points, player.position + Vector3.up * pointsHeight * baseScale);
        }

        // --- Dash ---

        // Not again until the dash is over
        void StartDash()
        {
            if (dashDuration <= 0 || IsDashing)
                return;
            dashTime = 0;
            dashAmount = 1; // at full speed from the first frame
            AddPoints(MiniGameScoring.Dash);
            UpdateScore();
            // The dash animation (or its own, without one). UpdateDash puts its own back when the dash is over
            if (!PlayAnim(dashAnim, null))
                PlayRun();
        }

        // --- Animations of the main character ---

        // The one of the settings (playerAnim), or running when it is empty
        void PlayRun()
        {
            if (!string.IsNullOrEmpty(playerAnim) && character != null)
                character.SetAnim(playerAnim);
            else
                PlayAnim(runAnim, Data.Instance.characterAnimsManager.defaultRun.name);
        }

        // Plays the state if the animator of the character has it, else the fallback (if any). False: none played
        bool PlayAnim(string state, string fallback)
        {
            if (character == null) return false; // an object: no animations
            Animator animator = character.GetComponent<Animator>();
            foreach (string name in new[] { state, fallback }) {
                if (string.IsNullOrEmpty(name)) continue;
                if (animator == null || animator.HasState(0, Animator.StringToHash(name))) {
                    character.SetAnim(name);
                    return true;
                }
            }
            return false;
        }

        // The whole dash lasts dashDuration: it starts at dashSpeed and slows down (fast at first, then softer)
        // until it is back at the speed of the game. The character goes forward and is back when it ends
        void UpdateDash()
        {
            if (dashTime < 0)
                return;
            dashTime += Time.deltaTime;
            float t = Mathf.Clamp01(dashTime / dashDuration);
            dashAmount = (1 - t) * (1 - t);
            dashForward = Mathf.Sin(Mathf.PI * t);
            if (t >= 1) {
                dashTime = -1;
                dashAmount = 0;
                dashForward = 0;
                PlayRun();
            }
            Vector3 pos = player.localPosition;
            pos.x = CharacterX;
            player.localPosition = pos;
        }

        // hitCharacter: the character of the obstacles it hit (null: an object)
        void OnHit(CharacterManager hitCharacter)
        {
            // Any hit ends the game: the death of the main character
            stage.PlayEffect(MiniGameEffect.Destroy, player.position, EffectScale);
            PlayEmotion(character, false);
            string idle = Data.Instance.characterAnimsManager.defaultIdle.name;
            if (!string.IsNullOrEmpty(playerHitAnim) && character != null)
                character.SetAnim(playerHitAnim);
            else
                PlayAnim(crashAnim, idle);
            // The others react to the crash (the one hit has its own animation)
            if (!string.IsNullOrEmpty(othersOnCrashAnim))
                obstacles.PlayOnCharacters(othersOnCrashAnim, hitCharacter);
            if (hitCharacter != null)
                hitCharacter.SetAnim(string.IsNullOrEmpty(characterHitAnim) ? idle : characterHitAnim);
            Finish();
        }

        // The character reached the center of the end background (or the time is over, without one)
        void OnLevelEnd()
        {
            powerUpLeft = 0;
            SetPlayerVisible(true);
            if (character != null)
                character.SetAnim(Data.Instance.characterAnimsManager.defaultIdle.name);
            Finish(true);
        }

        // All the generic objects of the logged user (empty = placeholder obstacles)
        List<string> GetObstacleIds()
        {
            List<string> ids = new List<string>();
            BoardItems.SObjectsData sObjectsData = Data.Instance.sObjectsData;
            foreach (PropMetaData md in sObjectsData.GetUserMetadataByType(SObjectData.types.generic)) {
                if (sObjectsData.data.Exists(x => x.id == md.id))
                    ids.Add(md.id);
            }
            return ids;
        }

        // Lane where the character is now (the closest one, also while changing lane)
        int GetCurrentLane()
        {
            float y = player.localPosition.y;
            int closest = 0;
            for (int i = 1; i < lanes.Count; i++) {
                if (Mathf.Abs(lanes.GetY(i) - y) < Mathf.Abs(lanes.GetY(closest) - y))
                    closest = i;
            }
            return closest;
        }

        void SetLane(int newLane, bool instant)
        {
            newLane = lanes.Clamp(newLane);
            if (newLane == lane && !instant)
                return;

            lane = newLane;
            // Starts from the current state, so a swipe during a lane change retargets smoothly
            fromY = player.localPosition.y;
            fromScale = player.localScale.x;
            toY = lanes.GetY(lane);
            toScale = baseScale * lanes.GetScale(lane);
            moveTime = instant ? 1 : 0;
            if (instant)
                ApplyLaneChange(1);
        }

        void UpdateLaneChange()
        {
            if (moveTime >= 1)
                return;
            moveTime = laneChangeDuration > 0 ? Mathf.Min(1, moveTime + Time.deltaTime / laneChangeDuration) : 1;
            ApplyLaneChange(Mathf.SmoothStep(0, 1, moveTime));
        }

        void ApplyLaneChange(float t)
        {
            Transform tr = player;
            tr.localPosition = new Vector3(CharacterX, Mathf.Lerp(fromY, toY, t), 0);
            tr.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            // Changes the drawing order halfway, when the character is between both lanes
            if (t >= 0.5f || moveTime >= 1)
                playerSorting.sortingOrder = lanes.GetSortingOrder(lane);
        }

        // The lanes with the colors of the preset of the minigame, and the separation between each two of them
        void CreateLaneGuides()
        {
            RunnerLanePreset preset = CurrentLanePreset;
            float width = stage.CameraSize * 2 + 2;
            float laneHeight = lanes.LaneHeight;
            float height = laneHeight * laneFill;
            for (int i = 0; i < lanes.Count; i++) {
                SpriteRenderer sr = stage.CreatePlaceholder(
                    "LaneGuide_" + i,
                    i % 2 == 0 ? preset.evenLaneColor : preset.oddLaneColor,
                    new Vector3(0, lanes.GetY(i) + guideOffsetY, 1),
                    new Vector3(width, height, 1));
                sr.sortingOrder = -100;
            }
            float gap = laneHeight - height;
            if (gap <= 0.001f || preset.separationColor.a <= 0) return;
            for (int i = 0; i < lanes.Count - 1; i++) {
                float y = (lanes.GetY(i) + lanes.GetY(i + 1)) * 0.5f + guideOffsetY;
                SpriteRenderer sr = stage.CreatePlaceholder("LaneSeparation_" + i, preset.separationColor,
                    new Vector3(0, y, 1), new Vector3(width, gap, 1));
                sr.sortingOrder = -100;
            }
        }
    }
}
