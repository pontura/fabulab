using System.Collections;
using System.Collections.Generic;
using MiniGames.Runner;
using MiniGames.Shooter;
using UnityEngine;

namespace MiniGames.Demolition
{
    // DemolitionDesign.gravity: how strong the gravity is (the scale of the one of the physics)
    public static class DemolitionGravity
    {
        public const string Moon = "moon";
        public const string Normal = "normal";
        public const string Heavy = "heavy";

        public static float Scale(string value) => value == Moon ? 0.45f : value == Heavy ? 1.6f : 1f;
    }

    // DemolitionDesign.bounce: how much the thrown figure bounces
    public static class DemolitionBounce
    {
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";

        public static float Value(string value) => value == High ? 0.7f : value == Medium ? 0.4f : 0.12f;
    }

    // Demolition: the main figure (a character or an object) is thrown with a slingshot (dragging back and releasing)
    // at a construction made of the blocks (the obstacles of the config), built on its own from a seed, with the
    // targets (characters) on it and inside it. Everything has physics (gravity, bounces): a target is knocked down by
    // a hard hit, by falling over or by leaving the view. All of them down: won (and points for each shot left). No
    // shots left: lost. The blocks are boxes (they stack well); the thrown object has the shape of its pieces
    public class DemolitionMiniGame : MiniGame
    {
        [Tooltip("The background, still (Speed Factor is not used): fitted to the width of the view")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("What it shows (a config replaces them)")]
        [Tooltip("The blocks of the construction: objects. Empty: planks and bricks drawn by the game")]
        [SerializeField] List<MiniGameObstacle> blocks = new List<MiniGameObstacle>();
        [Tooltip("The characters to knock down. Empty: squares drawn by the game")]
        [SerializeField] List<MiniGameObstacle> targets = new List<MiniGameObstacle>();
        [Tooltip("Minigame editor: slots of targets and of blocks")]
        [SerializeField] int editorSlots = 4;
        [Tooltip("The fixed object: it never moves, always between the slingshot and the construction. Empty: a plain pillar")]
        [SerializeField] string fixedObjectId;
        [Tooltip("What floats in the sky, on the way to the construction: touching it gives points. Empty: none")]
        [SerializeField] string grabbableObjectId;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("Characters in the construction (the targets in turns)")]
        [SerializeField] int targetCount = 3;
        [Tooltip("The same number always builds the same construction")]
        [SerializeField] int seed = 1;
        [Tooltip("Floors of each tower (1 to 4)")]
        [SerializeField] int floors = 2;
        [SerializeField] int shots = 4;
        [Tooltip("DemolitionGravity: moon, normal, heavy")]
        [SerializeField] string gravity = DemolitionGravity.Normal;
        [Tooltip("DemolitionBounce of the thrown figure: low, medium, high")]
        [SerializeField] string bounce = DemolitionBounce.Low;
        [Tooltip("What the thrown character does while it flies. Empty: idle")]
        [SerializeField] string flyAnim;
        [Tooltip("What a target does when it is knocked down. Empty: it keeps its animation")]
        [SerializeField] string downAnim;
        [Tooltip("Size of the fixed object, times the one of a block")]
        [SerializeField] float fixedScale = 2f;
        [Tooltip("Grabbables in the sky (0 to 30)")]
        [SerializeField] int skyGrabbables = 12;

        [Header("Layout (local units of the stage: the field goes from -CameraSize to Field Right)")]
        [Tooltip("Right edge of the field. Twice the view (3 * CameraSize): the slingshot on the left, the construction on the right")]
        [SerializeField] float fieldRight = 15f;
        [SerializeField] float groundY = -3.6f;
        [SerializeField] float groundDepth = 1.6f;
        [SerializeField] Color groundColor = new Color(0.42f, 0.32f, 0.22f);
        [Tooltip("Where the thrown figure waits, between the prongs of the slingshot. Away from the left edge, so it can be pulled left")]
        [SerializeField] Vector2 slingshotAnchor = new Vector2(-2.6f, -1.9f);
        [SerializeField] Color slingshotColor = new Color(0.55f, 0.33f, 0.16f);
        [SerializeField] Color bandColor = new Color(0.3f, 0.14f, 0.08f);
        [Tooltip("The construction is built between these X, up to Construction Top")]
        [SerializeField] float constructionLeft = 6.5f;
        [SerializeField] float constructionRight = 14.3f;
        [SerializeField] float constructionTop = 3.2f;
        [Tooltip("Copies of each chosen block in the construction")]
        [SerializeField] int blocksPerType = 4;
        [Tooltip("Room between the piles (the least, and at most this much more at random)")]
        [SerializeField] float pileGap = 1.1f;
        [SerializeField] float pileGapRandom = 0.8f;
        [Tooltip("Of every 3 characters, this many stand on the ground (the rest on the piles)")]
        [Range(0, 3)] [SerializeField] int onGroundOfThree = 1;
        [SerializeField] Color placeholderFixedColor = new Color(0.55f, 0.55f, 0.6f);
        [Tooltip("Size of a grabbable in the sky (times the scale of the object)")]
        [SerializeField] float skyGrabbableSize = 0.55f;
        [Tooltip("The lowest a grabbable floats, over the ground")]
        [SerializeField] float skyLowest = 2.6f;
        [Tooltip("The longest side of a block (times the scale of the object)")]
        [SerializeField] float blockLength = 1.5f;
        [Tooltip("Height of the targets (times the scale of the characters)")]
        [SerializeField] float targetHeight = 1.2f;
        [Tooltip("Size of the thrown figure (times the scale of the main one)")]
        [SerializeField] float projectileSize = 0.8f;
        [Tooltip("At most these blocks (WebGL: every block is a body of the physics)")]
        [SerializeField] int maxBlocks = 24;
        [SerializeField] int maxTowers = 5;
        [Tooltip("The targets look at the slingshot")]
        [SerializeField] bool targetsFaceLeft = true;
        [SerializeField] Color placeholderBlockColor = new Color(0.8f, 0.6f, 0.35f);
        [SerializeField] Color placeholderTargetColor = new Color(0.4f, 0.75f, 0.4f);
        [SerializeField] Color placeholderProjectileColor = new Color(0.85f, 0.3f, 0.3f);
        [SerializeField] int sortingOrder = 10;

        [Header("Physics")]
        [Tooltip("How far back the figure can be pulled")]
        [SerializeField] float maxPull = 1.6f;
        [Tooltip("Speed of a full pull (world units per second, with the normal gravity)")]
        [SerializeField] float launchSpeed = 15;
        [Tooltip("How much the invisible walls at the edges of the field bounce (0 to 1)")]
        [SerializeField] float wallBounce = 0.6f;
        [Tooltip("A hit this fast (relative speed) knocks a target down")]
        [SerializeField] float knockSpeed = 4.5f;
        [Tooltip("Blinks per second of a knocked down character, until it goes away before the next shot")]
        [SerializeField] float blinkSpeed = 6f;
        [Tooltip("A target leaning more than this (degrees) is down")]
        [SerializeField] float fallenAngle = 55;
        [Tooltip("Seconds a shot lasts at most")]
        [SerializeField] float shotMaxTime = 7;
        [Tooltip("Seconds it waits at most for everything to stop after a shot")]
        [SerializeField] float settleMaxTime = 4;
        [Tooltip("Seconds it waits at most for the figures to load")]
        [SerializeField] float loadMaxTime = 6;
        [Tooltip("Dots of the trajectory shown while aiming (a short part of it)")]
        [SerializeField] int previewDots = 9;
        [SerializeField] float previewStep = 0.06f;

        [Header("Camera (the view is the one of the other minigames: it pans, never zooms)")]
        [Tooltip("How much the background follows the camera: 0 = it doesn't move with the field, 1 = stuck to the camera. Lower: deeper")]
        [SerializeField] float parallaxFactor = 0.5f;
        [Tooltip("Seconds it shows the construction (the right of the field) before panning to the slingshot")]
        [SerializeField] float introTime = 1.3f;
        [Tooltip("How fast it pans back to the slingshot (seconds, smoothed)")]
        [SerializeField] float panTime = 0.8f;
        [Tooltip("Inertia while it follows the thrown figure (seconds, smoothed): more is lazier")]
        [SerializeField] float followTime = 0.45f;
        [Tooltip("Extra room around the thrown figure where a press grabs it to aim (local units)")]
        [SerializeField] float grabMargin = 0.35f;

        bool defaultsKept;
        DemolitionDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;
        float playerScale = 1;
        string charactersAnim;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new DemolitionDesign {
                targetCount = targetCount,
                seed = seed,
                floors = floors,
                shots = shots,
                gravity = gravity,
                bounce = bounce,
                flyAnim = flyAnim,
                downAnim = downAnim,
                fixedScale = fixedScale,
                skyGrabbables = skyGrabbables
            };
        }

        static float ClampFixedScale(float s) => Mathf.Clamp(s, 0.5f, 4f);
        static int ClampSkyGrabbables(int n) => Mathf.Clamp(n, 0, 30);

        static DemolitionDesign Design(MiniGameConfig config)
        {
            DemolitionDesign d = config.demolition ??= new DemolitionDesign();
            d.targets ??= new List<MiniGameObstacle>();
            return d;
        }

        static int ClampFloors(int n) => Mathf.Clamp(n, 1, 4);
        static int ClampShots(int n) => Mathf.Clamp(n, 1, 10);
        static int ClampTargets(int n) => Mathf.Clamp(n, 1, 6);

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            parts.Figure("Para tirar",
                () => config.PlayerIsObject ? config.playerObjectId : config.playerCharacterId,
                () => config.PlayerIsObject,
                (id, isObject) => {
                    if (string.IsNullOrEmpty(id)) return;
                    config.playerObjectId = isObject ? id : null;
                    if (!isObject) config.playerCharacterId = id;
                },
                clearable: false);
            DemolitionDesign d = Design(config);
            for (int i = 0; i < editorSlots; i++) {
                int index = i;
                parts.Character("Para derribar " + (i + 1),
                    () => index < d.targets.Count ? d.targets[index].characterId : null,
                    id => SetFigure(d.targets, index, id, false), clearable: true);
            }
            DescribeObjects(parts, "Bloque", config.obstacles, editorSlots);
            parts.Object("Objeto Fijo", () => d.fixedObjectId, id => d.fixedObjectId = id);
            parts.Object("Para agarrar en el cielo", () => config.grabbableObjectId, id => config.grabbableObjectId = id);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            DemolitionDesign d = Design(config);
            if (d.seed <= 0) d.seed = Random.Range(1, 1000);
            d.targetCount = ClampTargets(d.targetCount <= 0 ? defaults.targetCount : d.targetCount);
            d.floors = ClampFloors(d.floors <= 0 ? defaults.floors : d.floors);
            d.shots = ClampShots(d.shots <= 0 ? defaults.shots : d.shots);
            if (string.IsNullOrEmpty(d.gravity)) d.gravity = defaults.gravity;
            if (string.IsNullOrEmpty(d.bounce)) d.bounce = defaults.bounce;
            d.fixedScale = ClampFixedScale(d.fixedScale <= 0 ? defaults.fixedScale : d.fixedScale);
            d.skyGrabbables = ClampSkyGrabbables(d.skyGrabbables <= 0 ? defaults.skyGrabbables : d.skyGrabbables);
        }

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            DemolitionDesign d = Design(config);
            settings.Number("Número de construcción (cambialo para armar otra)", () => d.seed,
                v => d.seed = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(v))));
            settings.Range("Tiros", 1, 10, 1, () => d.shots, v => d.shots = ClampShots(Mathf.RoundToInt(v)));
            settings.Range("Personajes para derribar", 1, 6, 1, () => d.targetCount,
                v => d.targetCount = ClampTargets(Mathf.RoundToInt(v)));
            settings.Range("Tamaño del objeto fijo", 0.5f, 4, 0.1f, () => d.fixedScale > 0 ? d.fixedScale : fixedScale,
                v => d.fixedScale = ClampFixedScale(v));
            settings.Range("Objetos para agarrar en el cielo", 1, 30, 1, () => d.skyGrabbables > 0 ? d.skyGrabbables : skyGrabbables,
                v => d.skyGrabbables = Mathf.Max(1, ClampSkyGrabbables(Mathf.RoundToInt(v))));
            string[] floorCounts = { "1", "2", "3", "4" };
            settings.Choice("Pisos de las torres", floorCounts, floorCounts,
                () => ClampFloors(d.floors > 0 ? d.floors : floors).ToString(),
                v => { if (int.TryParse(v, out int n)) d.floors = ClampFloors(n); });
            settings.Choice("Gravedad", new[] { "Luna", "Normal", "Pesada" },
                new[] { DemolitionGravity.Moon, DemolitionGravity.Normal, DemolitionGravity.Heavy },
                () => string.IsNullOrEmpty(d.gravity) ? DemolitionGravity.Normal : d.gravity, v => d.gravity = v);
            settings.Choice("Rebote del que se tira", new[] { "Poco", "Medio", "Mucho" },
                new[] { DemolitionBounce.Low, DemolitionBounce.Medium, DemolitionBounce.High },
                () => string.IsNullOrEmpty(d.bounce) ? DemolitionBounce.Low : d.bounce, v => d.bounce = v);
            settings.Animation("Animación al volar", "Quieto", () => d.flyAnim, v => d.flyAnim = v);
            settings.Animation("Animación al caer", "La que tenía", () => d.downAnim, v => d.downAnim = v);
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            DemolitionDesign d = config.demolition ?? new DemolitionDesign();
            targetCount = ClampTargets(d.targetCount > 0 ? d.targetCount : defaults.targetCount);
            seed = d.seed > 0 ? d.seed : defaults.seed;
            floors = ClampFloors(d.floors > 0 ? d.floors : defaults.floors);
            shots = ClampShots(d.shots > 0 ? d.shots : defaults.shots);
            gravity = string.IsNullOrEmpty(d.gravity) ? defaults.gravity : d.gravity;
            bounce = string.IsNullOrEmpty(d.bounce) ? defaults.bounce : d.bounce;
            flyAnim = d.flyAnim;
            downAnim = d.downAnim;
            fixedObjectId = d.fixedObjectId;
            fixedScale = ClampFixedScale(d.fixedScale > 0 ? d.fixedScale : defaults.fixedScale);
            skyGrabbables = ClampSkyGrabbables(d.skyGrabbables > 0 ? d.skyGrabbables : defaults.skyGrabbables);
            grabbableObjectId = config.grabbableObjectId;
            targets = CopyFigures(d.targets);
            targets.RemoveAll(o => o.IsObject);
            blocks = CopyFigures(config.obstacles);
            RemoveCharacters(blocks);
            background.BackgroundId = config.backgroundId;
            charactersScale = config.charactersScale > 0 ? config.charactersScale : 1;
            objectsScale = config.ObjectsScale;
            playerScale = config.playerScale > 0 ? config.playerScale : 1;
            charactersAnim = config.charactersAnim;
        }

        public override bool UsesHeroEmotions => true;
        public override bool UsesCrashAnim => false;
        protected override bool OneBackgroundByDefault => true;

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = ConfigKeeping(kept);
            config.backgroundId = background.BackgroundId;
            config.charactersScale = charactersScale;
            config.objectsScale = objectsScale;
            config.playerScale = playerScale;
            config.charactersAnim = charactersAnim;
            config.demolition = new DemolitionDesign {
                targets = CopyFigures(targets),
                targetCount = targetCount,
                seed = seed,
                floors = floors,
                shots = shots,
                gravity = gravity,
                bounce = bounce,
                flyAnim = flyAnim,
                downAnim = downAnim,
                fixedObjectId = fixedObjectId,
                fixedScale = fixedScale,
                skyGrabbables = skyGrabbables
            };
            config.grabbableObjectId = grabbableObjectId;
            config.obstacles = CopyFigures(blocks);
            config.Normalize();
            return config;
        }

        // --- Play ---

        enum Phase { Loading, Aiming, Flying, Settling, Ending }

        class Block
        {
            public MiniGameFigure figure;
            public int type;
            public Vector2 size;            // not turned
            public DemolitionBody body;
            public Vector2 start;
            public float startAngle;
            public bool down;
        }

        class Target
        {
            public MiniGameFigure figure;
            public Vector2 size;
            public DemolitionBody body;
            public bool down;
            public bool removed; // down and already gone (before the next shot)
            public Vector3 drawnScale; // of its pivot when it went down (it blinks from it)
        }

        // Where a target can stand: on a tower, inside an arch, or on the ground between towers
        class Spot
        {
            public Vector2 bottom;
            public float width;
            public float height;
            public bool ground; // on the ground (between the piles or beside them); else on a pile or inside an arch
        }

        // Something to grab in the sky: touched by the thrown figure, it gives points and goes away
        class SkyGrabbable
        {
            public Transform transform;
            public Vector2 position;
            public float radius;
            public float phase; // of its floating
        }

        // A block of the plan: where it goes and whether it is turned 90 degrees
        struct Placement
        {
            public Block block;
            public Vector2 position;
            public bool turned;
        }

        readonly List<Block> placedBlocks = new List<Block>();
        readonly List<Target> targetList = new List<Target>();
        readonly List<SpriteRenderer> shotIcons = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> previewDotList = new List<SpriteRenderer>();
        readonly List<SkyGrabbable> skyList = new List<SkyGrabbable>();
        readonly List<MiniGameFigure> skyFigures = new List<MiniGameFigure>();
        MiniGameFigure fixedFigure;
        float projectileRadius;
        MiniGameFigure projectile;
        DemolitionBody projectileBody;
        SpriteRenderer backBand, frontBand;
        Vector2 backTip, frontTip;
        PhysicsMaterial2D blockMaterial, targetMaterial, projectileMaterial, groundMaterial, wallMaterial;
        Coroutine buildRoutine;
        Phase phase;
        int shotsLeft;
        int bonus;
        bool dragging;
        Vector2 pull;
        float flightTime;
        float slowTime;
        float settleTime;
        float endTimer;
        int knockedThisShot;
        // The camera: where it is (local units of Content), smoothed with some inertia. It only pans: the view is
        // always the normal one, so the field (wider than it) is partly out of the view
        Vector2 viewCenter, viewVelocity;
        // Where it rests while aiming: the slingshot, or where the player dragged the scene
        Vector2 restCenter;
        float introLeft;
        // Dragging the scene (a press that doesn't start on the thrown figure): the point of the stage under the finger
        bool panning;
        Vector2 panGrab;
        float grabRadius;
        // What stays still on the screen while the camera moves (the shots left)
        Transform onScreen;
        // The background, repeated side by side: it moves slower than the camera
        Transform parallax;

        float GravityScale => DemolitionGravity.Scale(gravity);
        float FieldLeft => -stage.CameraSize;
        // The bottom of every view: a bit of ground under the construction
        float ViewBottom => groundY - groundDepth * 0.6f;

        public override void Play()
        {
            KeepDefaults();
            StopBuilding();
            stage.Clear();
            background.Clear();
            placedBlocks.Clear();
            targetList.Clear();
            shotIcons.Clear();
            previewDotList.Clear();
            skyList.Clear();
            skyFigures.Clear();
            fixedFigure = null;
            projectile = null;
            projectileBody = null;
            dragging = false;

            // What stays put on the screen (the shots left)
            onScreen = new GameObject("OnScreen").transform;
            onScreen.SetParent(stage.Content, false);
            CreateParallax();

            CreateMaterials();
            CreateGround();
            CreateWalls();
            CreateSlingshot();
            shotsLeft = ClampShots(shots);
            CreateShotIcons();
            bonus = 0;
            ResetScore();

            // It starts on the construction (the right of the field), and pans to the slingshot once it is built
            viewCenter = ConstructionCenter;
            restCenter = SlingshotCenter;
            viewVelocity = Vector2.zero;
            introLeft = introTime;
            panning = false;
            ApplyView();
            phase = Phase.Loading;
            IsPlaying = true;
            if (isActiveAndEnabled)
                buildRoutine = StartCoroutine(Build());
        }

        public override void Stop()
        {
            base.Stop();
            StopBuilding();
            dragging = false;
            panning = false;
            ShowPreview(false);
        }

        void StopBuilding()
        {
            if (buildRoutine != null) StopCoroutine(buildRoutine);
            buildRoutine = null;
        }

        // The background (made for one view) is repeated side by side, as many times as the camera needs, in a layer
        // that moves slower than the camera: the parallax
        void CreateParallax()
        {
            parallax = new GameObject("Parallax").transform;
            parallax.SetParent(stage.Content, false);
            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            float travel = Mathf.Max(0, (fieldRight - stage.CameraSize) - (FieldLeft + stage.CameraSize));
            int copies = Mathf.Max(1, Mathf.CeilToInt(travel * (1 - ParallaxFactor) / ParallaxSpacing - 0.001f) + 1);
            for (int i = 0; i < copies; i++) {
                // Each Init makes a new copy in Content (the stage clears them all with the rest): moved to the layer
                HashSet<Transform> before = new HashSet<Transform>();
                foreach (Transform child in stage.Content) before.Add(child);
                background.Init(stage);
                List<Transform> added = new List<Transform>();
                foreach (Transform child in stage.Content)
                    if (!before.Contains(child)) added.Add(child);
                foreach (Transform child in added) {
                    child.SetParent(parallax, false);
                    child.localPosition += new Vector3(i * ParallaxSpacing, 0, 0);
                }
            }
        }

        float ParallaxFactor => Mathf.Clamp01(parallaxFactor);
        // One background is fitted to the width of the view
        float ParallaxSpacing => stage.CameraSize * 2;

        void CreateMaterials()
        {
            blockMaterial ??= new PhysicsMaterial2D("DemolitionBlock") { friction = 0.7f, bounciness = 0.05f };
            targetMaterial ??= new PhysicsMaterial2D("DemolitionTarget") { friction = 0.6f, bounciness = 0.1f };
            groundMaterial ??= new PhysicsMaterial2D("DemolitionGround") { friction = 0.8f, bounciness = 0 };
            wallMaterial ??= new PhysicsMaterial2D("DemolitionWall") { friction = 0.2f };
            wallMaterial.bounciness = Mathf.Clamp01(wallBounce);
            projectileMaterial ??= new PhysicsMaterial2D("DemolitionProjectile") { friction = 0.5f };
            projectileMaterial.bounciness = DemolitionBounce.Value(bounce);
        }

        void CreateGround()
        {
            // The whole field, and more on both sides (the widest view never shows its ends)
            float width = fieldRight - FieldLeft + 4;
            SpriteRenderer sr = stage.CreatePlaceholder("Ground", groundColor,
                new Vector3((FieldLeft + fieldRight) * 0.5f, groundY - groundDepth * 0.5f, 0), new Vector3(width, groundDepth, 1));
            sr.sortingOrder = sortingOrder - 5;
            BoxCollider2D box = sr.gameObject.AddComponent<BoxCollider2D>();
            box.size = Vector2.one; // the sprite is 1 x 1, scaled
            box.sharedMaterial = groundMaterial;
        }

        // Invisible walls at both edges of the field: the thrown figure and everything it hits bounce back in
        void CreateWalls()
        {
            CreateWall("WallLeft", FieldLeft - WallThickness * 0.5f);
            CreateWall("WallRight", fieldRight + WallThickness * 0.5f);
        }

        const float WallThickness = 1;

        void CreateWall(string name, float x)
        {
            // Tall enough that nothing flies over it
            const float Height = 80;
            GameObject go = new GameObject(name);
            go.transform.SetParent(stage.Content, false);
            go.transform.localPosition = new Vector3(x, groundY - groundDepth + Height * 0.5f, 0);
            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(WallThickness, Height);
            box.sharedMaterial = wallMaterial;
        }

        // A fork on a trunk, with two bands: the back one behind the figure, the front one over it
        void CreateSlingshot()
        {
            Transform parent = stage.Content;
            Vector2 a = slingshotAnchor;
            float forkY = a.y - 0.55f;
            float trunkHeight = Mathf.Max(0.2f, forkY - groundY);
            int figureOrder = sortingOrder + 30;
            MiniGameShapes.Create(parent, "SlingshotTrunk", MiniGameShapes.RoundedSquare,
                new Vector3(a.x, groundY + trunkHeight * 0.5f, 0), new Vector2(0.24f, trunkHeight + 0.1f), slingshotColor, figureOrder - 3);
            MiniGameShapes.Create(parent, "SlingshotFork", MiniGameShapes.RoundedSquare,
                new Vector3(a.x, forkY, 0), new Vector2(0.78f, 0.2f), slingshotColor, figureOrder - 3);
            backTip = a + new Vector2(-0.3f, 0.1f);
            frontTip = a + new Vector2(0.3f, 0.1f);
            Color dark = Color.Lerp(slingshotColor, Color.black, 0.2f);
            MiniGameShapes.Create(parent, "SlingshotBack", MiniGameShapes.RoundedSquare,
                new Vector3(backTip.x, (forkY + backTip.y) * 0.5f, 0), new Vector2(0.17f, backTip.y - forkY + 0.15f), dark, figureOrder - 2);
            MiniGameShapes.Create(parent, "SlingshotFront", MiniGameShapes.RoundedSquare,
                new Vector3(frontTip.x, (forkY + frontTip.y) * 0.5f, 0), new Vector2(0.17f, frontTip.y - forkY + 0.15f), slingshotColor, figureOrder + 2);
            backBand = stage.CreatePlaceholder("BandBack", bandColor, Vector3.zero, Vector3.one);
            backBand.sortingOrder = figureOrder - 1;
            frontBand = stage.CreatePlaceholder("BandFront", bandColor, Vector3.zero, Vector3.one);
            frontBand.sortingOrder = figureOrder + 1;
            UpdateBands(a, false);

            for (int i = 0; i < Mathf.Max(1, previewDots); i++) {
                SpriteRenderer dot = MiniGameShapes.Create(parent, "Aim", MiniGameShapes.Circle, Vector3.zero,
                    Vector2.one * Mathf.Lerp(0.2f, 0.1f, i / (float)Mathf.Max(1, previewDots)), new Color(1, 1, 1, 0.85f), figureOrder + 5);
                dot.gameObject.SetActive(false);
                previewDotList.Add(dot);
            }
        }

        void CreateShotIcons()
        {
            float half = stage.CameraSize;
            // On the screen: in the corner of the view, wherever the camera is
            for (int i = 0; i < shotsLeft; i++)
                shotIcons.Add(MiniGameShapes.Create(onScreen, "Shot", MiniGameShapes.Circle,
                    new Vector3(-half + 0.45f + i * 0.42f, half - 0.45f, 0), Vector2.one * 0.32f, Color.white, sortingOrder + 100));
            ShowShotIcons();
        }

        void ShowShotIcons()
        {
            for (int i = 0; i < shotIcons.Count; i++)
                shotIcons[i].color = i < shotsLeft ? Color.white : new Color(0.3f, 0.3f, 0.3f, 0.4f);
        }

        // --- Construction ---

        IEnumerator Build()
        {
            Transform loading = new GameObject("Loading").transform;
            loading.SetParent(stage.Content, false);
            loading.localPosition = new Vector3(0, -40, 0); // out of the view while they load

            // Blocks: Blocks Per Type copies of each kind (the ones that don't fit in the construction are removed)
            bool placeholders = blocks.Count == 0;
            int types = placeholders ? 2 : blocks.Count;
            int perType = Mathf.Max(1, Mathf.Min(blocksPerType, maxBlocks / types));
            List<List<Block>> pool = new List<List<Block>>();
            List<MiniGameFigure> all = new List<MiniGameFigure>();
            for (int t = 0; t < types; t++) {
                List<Block> ofType = new List<Block>();
                for (int k = 0; k < perType; k++) {
                    MiniGameFigure f = MiniGameFigure.Create(stage, placeholders ? null : blocks[t], "Block", loading,
                        Color.Lerp(placeholderBlockColor, Color.white, t * 0.15f), 1, charactersScale, objectsScale, sortingOrder);
                    // Planks and bricks
                    if (placeholders) f.content.localScale = new Vector3(1, t == 0 ? 0.22f : 0.55f, 1);
                    ofType.Add(new Block { figure = f, type = t });
                    all.Add(f);
                }
                pool.Add(ofType);
            }
            for (int i = 0; i < ClampTargets(targetCount); i++) {
                MiniGameObstacle source = targets.Count > 0 ? targets[i % targets.Count] : null;
                MiniGameFigure f = MiniGameFigure.Create(stage, source, "Target", loading, placeholderTargetColor, 1,
                    charactersScale, objectsScale, sortingOrder + 10);
                if (targetsFaceLeft && f.character != null) {
                    Vector3 s = f.content.localScale;
                    f.content.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z);
                }
                f.PlayAnim(charactersAnim);
                targetList.Add(new Target { figure = f });
                all.Add(f);
            }
            MiniGameObstacle thrown = !string.IsNullOrEmpty(PlayerObjectId)
                ? new MiniGameObstacle { objectId = PlayerObjectId }
                : !string.IsNullOrEmpty(characterId) ? new MiniGameObstacle { characterId = characterId } : null;
            projectile = MiniGameFigure.Create(stage, thrown, "Thrown", loading, placeholderProjectileColor, 1,
                charactersScale, objectsScale, sortingOrder + 30);
            all.Add(projectile);
            // The fixed object (a plain pillar without one)
            fixedFigure = MiniGameFigure.Create(stage,
                string.IsNullOrEmpty(fixedObjectId) ? null : new MiniGameObstacle { objectId = fixedObjectId },
                "Fixed", loading, placeholderFixedColor, 1, charactersScale, objectsScale, sortingOrder);
            if (string.IsNullOrEmpty(fixedObjectId)) fixedFigure.content.localScale = new Vector3(0.45f, 1, 1);
            all.Add(fixedFigure);
            // The grabbables of the sky
            if (!string.IsNullOrEmpty(grabbableObjectId)) {
                for (int i = 0; i < ClampSkyGrabbables(skyGrabbables); i++) {
                    MiniGameFigure f = MiniGameFigure.Create(stage, new MiniGameObstacle { objectId = grabbableObjectId },
                        "SkyGrabbable", loading, Color.yellow, 1, charactersScale, objectsScale, sortingOrder + 20);
                    skyFigures.Add(f);
                    all.Add(f);
                }
            }

            // Until every figure is drawn (the same pieces for a while), fitted to its size
            float time = 0, stable = 0;
            int lastCount = -1;
            while (time < loadMaxTime) {
                int count = 0;
                foreach (MiniGameFigure f in all) {
                    f.Fit(BoxOf(f), 1);
                    count += DrawnPieces(f);
                }
                stable = count > 0 && count == lastCount ? stable + Time.deltaTime : 0;
                lastCount = count;
                if (stable >= 0.4f) break;
                time += Time.deltaTime;
                yield return null;
            }

            // The pieces of the figures have physics of the editor: off (the game adds its own)
            foreach (MiniGameFigure f in all) TurnOffOwnPhysics(f);
            foreach (List<Block> ofType in pool)
                foreach (Block b in ofType) b.size = SizeOf(b.figure, BoxOf(b.figure));
            foreach (Target t in targetList) t.size = SizeOf(t.figure, BoxOf(t.figure));

            List<Placement> plan = new List<Placement>();
            List<Spot> spots = new List<Spot>();
            PlanConstruction(pool, plan, spots, new System.Random(seed));

            foreach (Placement p in plan) {
                Block b = p.block;
                b.body = MakeBody(b.figure, p.position, p.turned ? 90 : 0, "Block");
                BoxCollider2D box = b.body.gameObject.AddComponent<BoxCollider2D>();
                box.size = b.size * 0.98f;
                box.sharedMaterial = blockMaterial;
                box.density = 1;
                b.start = p.position;
                b.startAngle = p.turned ? 90 : 0;
                placedBlocks.Add(b);
            }
            // The rest of the blocks are not used
            foreach (List<Block> ofType in pool)
                foreach (Block b in ofType)
                    if (b.body == null) Destroy(b.figure.pivot.gameObject);

            PlaceTargets(spots, plan);
            Rect fixedRect = PlaceFixed();
            PlaceSkyGrabbables(fixedRect, new System.Random(seed + 7));
            CreateProjectileBody();
            Destroy(loading.gameObject);

            buildRoutine = null;
            ReadyProjectile();
        }

        Vector2 BoxOf(MiniGameFigure f)
        {
            if (f == projectile) return Vector2.one * projectileSize * playerScale;
            if (targetList.Exists(t => t.figure == f)) return new Vector2(targetHeight * 2, targetHeight) * charactersScale;
            if (f == fixedFigure) return Vector2.one * blockLength * ClampFixedScale(fixedScale) * f.configScale;
            if (skyFigures.Contains(f)) return Vector2.one * skyGrabbableSize * f.configScale;
            return Vector2.one * blockLength * f.configScale;
        }

        // The fixed object, standing on the ground halfway between the slingshot and the construction. It never moves
        // (a static body: things bounce on it). Returns where it is
        Rect PlaceFixed()
        {
            if (fixedFigure == null) return Rect.zero;
            Vector2 size = SizeOf(fixedFigure, BoxOf(fixedFigure));
            float left = slingshotAnchor.x + 1.6f + size.x * 0.5f;
            float right = constructionLeft - 0.6f - size.x * 0.5f;
            float x = (left + right) * 0.5f;
            Vector2 center = new Vector2(x, groundY + size.y * 0.5f);
            DemolitionBody body = MakeBody(fixedFigure, center, 0, "Fixed");
            body.Body.bodyType = RigidbodyType2D.Static;
            Collider2D shape = fixedFigure.character == null && fixedFigure.key != "square"
                ? PieceShapes(fixedFigure, body.gameObject) : null;
            if (shape == null) {
                BoxCollider2D box = body.gameObject.AddComponent<BoxCollider2D>();
                box.size = size;
                shape = box;
            }
            shape.sharedMaterial = blockMaterial;
            return new Rect(center - size * 0.5f, size);
        }

        // Scattered in the sky from past the slingshot to the right end of the field, over the construction too (the
        // same seed, the same places). Only in the sky: always above everything under it (the fixed object, the
        // blocks, the characters), never touching anything nor too close to each other
        void PlaceSkyGrabbables(Rect fixedRect, System.Random rng)
        {
            float xMin = slingshotAnchor.x + 2.2f, xMax = fieldRight - 0.6f;
            float yMin = groundY + skyLowest, yMax = ViewY + stage.CameraSize - 0.8f;
            List<Rect> solid = SolidRects();
            if (fixedRect.width > 0) solid.Add(fixedRect);
            List<Vector2> taken = new List<Vector2>();
            foreach (MiniGameFigure f in skyFigures) {
                Vector2 size = SizeOf(f, BoxOf(f));
                float radius = Mathf.Max(size.x, size.y) * 0.5f;
                float spacing = radius * 2 + 0.35f;
                Vector2 at = Vector2.zero;
                bool found = false;
                for (int attempt = 0; attempt < 60 && !found; attempt++) {
                    at = new Vector2(Mathf.Lerp(xMin, xMax, (float)rng.NextDouble()),
                        Mathf.Lerp(yMin, Mathf.Max(yMin, yMax), (float)rng.NextDouble()));
                    found = InTheSky(at, radius, solid) && !taken.Exists(p => Vector2.Distance(p, at) < spacing);
                }
                if (!found) {
                    Destroy(f.pivot.gameObject);
                    continue;
                }
                taken.Add(at);
                f.pivot.SetParent(stage.Content, false);
                f.pivot.localPosition = at;
                skyList.Add(new SkyGrabbable {
                    transform = f.pivot, position = at, radius = radius, phase = (float)rng.NextDouble() * 6.28f
                });
            }
        }

        // What the blocks and the characters take up where they were placed (local units, not turned)
        List<Rect> SolidRects()
        {
            List<Rect> rects = new List<Rect>();
            foreach (Block b in placedBlocks) {
                Vector2 size = Mathf.Abs(Mathf.DeltaAngle(0, b.startAngle)) > 45 ? new Vector2(b.size.y, b.size.x) : b.size;
                rects.Add(new Rect(b.start - size * 0.5f, size));
            }
            foreach (Target t in targetList) {
                if (t.body == null) continue;
                Vector2 center = t.body.transform.localPosition;
                rects.Add(new Rect(center - t.size * 0.5f, t.size));
            }
            return rects;
        }

        // Above everything under it, with room (the floating included), and touching nothing
        static bool InTheSky(Vector2 at, float radius, List<Rect> solid)
        {
            const float Room = 0.45f;
            foreach (Rect r in solid) {
                bool overIt = at.x + radius + Room > r.xMin && at.x - radius - Room < r.xMax;
                if (overIt && at.y - radius - Room < r.yMax) return false;
            }
            return true;
        }

        // The thrown figure takes the grabbables it touches; they float meanwhile
        void UpdateSkyGrabbables()
        {
            Vector2 thrown = projectileBody != null && projectileBody.gameObject.activeInHierarchy && phase == Phase.Flying
                ? (Vector2)projectileBody.transform.localPosition : new Vector2(float.MaxValue, 0);
            for (int i = skyList.Count - 1; i >= 0; i--) {
                SkyGrabbable g = skyList[i];
                if (g.transform == null) {
                    skyList.RemoveAt(i);
                    continue;
                }
                g.transform.localPosition = g.position + new Vector2(0, Mathf.Sin(Time.time * 2 + g.phase) * 0.08f);
                if (Vector2.Distance(thrown, g.position) > g.radius + projectileRadius) continue;
                Vector3 at = g.transform.position;
                stage.PlayEffect(MiniGameEffect.Grab, at, 1);
                bonus += MiniGameScoring.SkyGrabbable;
                ReportPointsWon(MiniGameScoring.SkyGrabbable, at);
                Destroy(g.transform.gameObject);
                skyList.RemoveAt(i);
            }
        }

        static int DrawnPieces(MiniGameFigure f)
        {
            int count = 0;
            foreach (SpriteRenderer sr in BottomPivot.GetRenderers(f.content, f.isObject && f.character == null && f.key != "square"))
                if (sr != null && sr.enabled && sr.sprite != null) count++;
            return count;
        }

        static void TurnOffOwnPhysics(MiniGameFigure f)
        {
            foreach (Rigidbody2D rb in f.content.GetComponentsInChildren<Rigidbody2D>(true))
                rb.simulated = false;
            foreach (Collider2D c in f.content.GetComponentsInChildren<Collider2D>(true))
                c.enabled = false;
        }

        // What it draws, in local units of the stage (not turned). fallback: nothing drawn
        Vector2 SizeOf(MiniGameFigure f, Vector2 fallback)
        {
            if (!CenterPivot.GetBounds(f.Renderers, out Bounds b)) return fallback;
            float s = Mathf.Max(0.0001f, Mathf.Abs(stage.Content.lossyScale.x));
            return new Vector2(Mathf.Max(0.1f, b.size.x / s), Mathf.Max(0.1f, b.size.y / s));
        }

        // Towers from left to right, each one floor over floor: an arch (two equal pillars and a slab, with room for a
        // target inside) or a lying block. The spots: the top of each tower, inside the arches, the ground between them
        void PlanConstruction(List<List<Block>> pool, List<Placement> plan, List<Spot> spots, System.Random rng)
        {
            // As many towers as fit, until the blocks run out
            int towers = Mathf.Max(1, maxTowers);
            float cursor = constructionLeft;
            float groupLeft = float.MaxValue, groupRight = float.MinValue;
            List<float> gapCenters = new List<float>();
            List<float> gapWidths = new List<float>();
            float lastRight = float.NaN;

            for (int t = 0; t < towers && plan.Count < maxBlocks; t++) {
                List<Placement> tower = new List<Placement>();
                List<Spot> towerSpots = new List<Spot>();
                float y = groundY;
                float width = 0, topWidth = 0;
                int towerFloors = Mathf.Max(1, ClampFloors(floors) - rng.Next(2));
                for (int f = 0; f < towerFloors && plan.Count + tower.Count < maxBlocks; f++) {
                    bool built = false;
                    if (rng.NextDouble() < 0.65 && plan.Count + tower.Count + 3 <= maxBlocks)
                        built = TryArch(pool, rng, tower, towerSpots, ref y, ref width, ref topWidth);
                    if (!built)
                        built = TryLying(pool, rng, tower, ref y, ref width, ref topWidth);
                    if (!built) break;
                }
                if (tower.Count == 0) break;
                // Does it fit on the right?
                if (cursor + width > constructionRight && t > 0) {
                    foreach (Placement p in tower) pool[p.block.type].Add(p.block);
                    break;
                }
                float center = cursor + width * 0.5f;
                foreach (Placement p in tower)
                    plan.Add(new Placement { block = p.block, position = p.position + new Vector2(center, 0), turned = p.turned });
                foreach (Spot s in towerSpots) {
                    s.bottom.x += center;
                    spots.Add(s);
                }
                spots.Add(new Spot { bottom = new Vector2(center, y), width = topWidth, height = float.MaxValue });
                if (!float.IsNaN(lastRight)) {
                    gapCenters.Add((lastRight + cursor) * 0.5f);
                    gapWidths.Add(cursor - lastRight);
                }
                groupLeft = Mathf.Min(groupLeft, cursor);
                groupRight = Mathf.Max(groupRight, cursor + width);
                lastRight = cursor + width;
                // Piles well apart: room on the ground between them for characters
                cursor += width + Mathf.Max(0.3f, pileGap) + (float)rng.NextDouble() * Mathf.Max(0, pileGapRandom);
            }
            for (int i = 0; i < gapCenters.Count; i++)
                spots.Add(new Spot { bottom = new Vector2(gapCenters[i], groundY), width = gapWidths[i], height = float.MaxValue, ground = true });
            if (plan.Count == 0) return;

            // The whole construction towards the right, leaving room in front of the slingshot
            float shift = Mathf.Max(0, constructionRight - groupRight) * (0.4f + 0.5f * (float)rng.NextDouble());
            for (int i = 0; i < plan.Count; i++) {
                Placement p = plan[i];
                p.position.x += shift;
                plan[i] = p;
            }
            foreach (Spot s in spots) s.bottom.x += shift;
            // The ground in front of the construction and behind it (if there is room before the wall)
            spots.Add(new Spot { bottom = new Vector2(groupLeft + shift - 0.7f, groundY), width = 1.1f, height = float.MaxValue, ground = true });
            float behind = groupRight + shift + 0.7f;
            if (behind + 0.6f < fieldRight)
                spots.Add(new Spot { bottom = new Vector2(behind, groundY), width = 1.1f, height = float.MaxValue, ground = true });

            // Shuffled (by the seed): the targets take the first ones they fit in
            for (int i = spots.Count - 1; i > 0; i--) {
                int j = rng.Next(i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }
        }

        // Two equal pillars standing and a slab lying on them
        bool TryArch(List<List<Block>> pool, System.Random rng, List<Placement> tower, List<Spot> towerSpots,
            ref float y, ref float width, ref float topWidth)
        {
            int pillarType = PickType(pool, rng, 2);
            if (pillarType < 0) return false;
            Block left = Take(pool, pillarType), right = Take(pool, pillarType);
            int slabType = PickType(pool, rng, 1);
            if (slabType < 0) {
                pool[pillarType].Add(left);
                pool[pillarType].Add(right);
                return false;
            }
            Block slab = Take(pool, slabType);
            Vector2 pillar = Oriented(left, tall: true, out bool pillarTurned);
            Vector2 top = Oriented(slab, tall: false, out bool slabTurned);
            float inner = top.x - pillar.x * 2;
            if (inner < 0.2f || y + pillar.y + top.y > constructionTop) {
                pool[pillarType].Add(left);
                pool[pillarType].Add(right);
                pool[slabType].Add(slab);
                return false;
            }
            float px = top.x * 0.5f - pillar.x * 0.5f;
            tower.Add(new Placement { block = left, position = new Vector2(-px, y + pillar.y * 0.5f), turned = pillarTurned });
            tower.Add(new Placement { block = right, position = new Vector2(px, y + pillar.y * 0.5f), turned = pillarTurned });
            tower.Add(new Placement { block = slab, position = new Vector2(0, y + pillar.y + top.y * 0.5f), turned = slabTurned });
            towerSpots.Add(new Spot { bottom = new Vector2(0, y), width = inner, height = pillar.y });
            y += pillar.y + top.y;
            width = Mathf.Max(width, top.x);
            topWidth = top.x;
            return true;
        }

        // One block lying
        bool TryLying(List<List<Block>> pool, System.Random rng, List<Placement> tower, ref float y, ref float width,
            ref float topWidth)
        {
            int type = PickType(pool, rng, 1);
            if (type < 0) return false;
            Block b = Take(pool, type);
            Vector2 size = Oriented(b, tall: false, out bool turned);
            if (y + size.y > constructionTop) {
                pool[type].Add(b);
                return false;
            }
            tower.Add(new Placement { block = b, position = new Vector2(0, y + size.y * 0.5f), turned = turned });
            y += size.y;
            width = Mathf.Max(width, size.x);
            topWidth = size.x;
            return true;
        }

        // A kind of block with at least that many left (at random). -1: none
        static int PickType(List<List<Block>> pool, System.Random rng, int need)
        {
            List<int> options = new List<int>();
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].Count >= need) options.Add(i);
            return options.Count == 0 ? -1 : options[rng.Next(options.Count)];
        }

        static Block Take(List<List<Block>> pool, int type)
        {
            Block b = pool[type][0];
            pool[type].RemoveAt(0);
            return b;
        }

        // Its size standing (tall: the longest side up) or lying; turned: it has to be turned 90 degrees for that
        static Vector2 Oriented(Block b, bool tall, out bool turned)
        {
            turned = tall ? b.size.x > b.size.y : b.size.y > b.size.x;
            return turned ? new Vector2(b.size.y, b.size.x) : b.size;
        }

        void PlaceTargets(List<Spot> spots, List<Placement> plan)
        {
            float extraX = 0;
            for (int i = 0; i < targetList.Count; i++) {
                Target t = targetList[i];
                Vector2 collider = TargetCollider(t);
                // Of every 3, On Ground Of Three on the ground and the rest on the piles (or inside the arches); any
                // other spot if none of those is left
                bool wantsGround = i % 3 >= 3 - Mathf.Clamp(onGroundOfThree, 0, 3);
                bool Fits(Spot s) => s.width >= collider.x + 0.05f && s.height >= collider.y;
                Spot spot = spots.Find(s => s.ground == wantsGround && Fits(s)) ?? spots.Find(Fits);
                Vector2 bottom;
                if (spot != null) {
                    spots.Remove(spot);
                    bottom = spot.bottom;
                } else {
                    // On the ground, in front of the construction
                    float x = (plan.Count > 0 ? MinX(plan) : constructionLeft + 1) - 0.5f - collider.x * 0.5f - extraX;
                    bottom = new Vector2(Mathf.Max(slingshotAnchor.x + 1.6f, x), groundY);
                    extraX += collider.x + 0.25f;
                }
                t.body = MakeBody(t.figure, bottom + new Vector2(0, t.size.y * 0.5f + 0.02f), 0, "Target");
                BoxCollider2D box = t.body.gameObject.AddComponent<BoxCollider2D>();
                box.edgeRadius = 0.04f;
                box.size = collider - Vector2.one * 0.08f;
                box.offset = new Vector2(0, (collider.y - t.size.y) * 0.5f); // its feet on the spot
                box.sharedMaterial = targetMaterial;
                box.density = 0.6f;
            }
        }

        Vector2 TargetCollider(Target t) => new Vector2(Mathf.Max(0.3f, t.size.x * 0.55f), t.size.y * 0.92f);

        static float MinX(List<Placement> plan)
        {
            float min = float.MaxValue;
            foreach (Placement p in plan) {
                Vector2 size = p.turned ? new Vector2(p.block.size.y, p.block.size.x) : p.block.size;
                min = Mathf.Min(min, p.position.x - size.x * 0.5f);
            }
            return min;
        }

        // A body of the physics with the figure in it (centered), asleep until something touches it
        DemolitionBody MakeBody(MiniGameFigure f, Vector2 position, float angle, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(stage.Content, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0, 0, angle);
            f.pivot.SetParent(go.transform, false);
            f.pivot.localPosition = Vector3.zero;
            f.pivot.localRotation = Quaternion.identity;
            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.useAutoMass = true;
            rb.sleepMode = RigidbodySleepMode2D.StartAsleep;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.gravityScale = GravityScale;
            rb.angularDamping = 0.3f;
            DemolitionBody body = go.AddComponent<DemolitionBody>();
            body.Init(rb);
            return body;
        }

        // The thrown one: the shape of its pieces (an object), or a ball (a character)
        void CreateProjectileBody()
        {
            projectileBody = MakeBody(projectile, slingshotAnchor, 0, "Thrown");
            Rigidbody2D rb = projectileBody.Body;
            rb.sleepMode = RigidbodySleepMode2D.StartAwake;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Collider2D shape = projectile.character == null ? PieceShapes(projectile, projectileBody.gameObject) : null;
            if (shape == null) {
                Vector2 size = SizeOf(projectile, BoxOf(projectile));
                CircleCollider2D circle = projectileBody.gameObject.AddComponent<CircleCollider2D>();
                circle.radius = Mathf.Max(0.15f, Mathf.Min(size.x, size.y) * 0.45f);
                shape = circle;
            }
            shape.sharedMaterial = projectileMaterial;
            shape.density = 3;
            // A press this close to it grabs it to aim (any other press drags the scene)
            Vector2 drawn = SizeOf(projectile, BoxOf(projectile));
            projectileRadius = Mathf.Max(drawn.x, drawn.y) * 0.45f;
            grabRadius = Mathf.Max(drawn.x, drawn.y) * 0.5f + Mathf.Max(0, grabMargin);
            if (projectile.character != null) projectile.SetSortingOrder(sortingOrder + 30);
        }

        // One path per piece: its physics shape (Generate Physics Shape of its sprite) or its box
        static PolygonCollider2D PieceShapes(MiniGameFigure f, GameObject go)
        {
            List<Vector2[]> paths = new List<Vector2[]>();
            List<Vector2> points = new List<Vector2>();
            const int MaxPaths = 32;
            foreach (SpriteRenderer sr in f.Renderers ?? new SpriteRenderer[0]) {
                if (sr == null || !sr.enabled || sr.sprite == null || paths.Count >= MaxPaths) continue;
                Sprite sprite = sr.sprite;
                int shapes = sprite.GetPhysicsShapeCount();
                if (shapes > 0) {
                    for (int i = 0; i < shapes && paths.Count < MaxPaths; i++) {
                        points.Clear();
                        sprite.GetPhysicsShape(i, points);
                        if (points.Count >= 3) paths.Add(ToBody(points, sr, go.transform));
                    }
                } else {
                    Bounds b = sprite.bounds;
                    points.Clear();
                    points.Add(new Vector2(b.min.x, b.min.y));
                    points.Add(new Vector2(b.min.x, b.max.y));
                    points.Add(new Vector2(b.max.x, b.max.y));
                    points.Add(new Vector2(b.max.x, b.min.y));
                    paths.Add(ToBody(points, sr, go.transform));
                }
            }
            if (paths.Count == 0) return null;
            PolygonCollider2D poly = go.AddComponent<PolygonCollider2D>();
            poly.pathCount = paths.Count;
            for (int i = 0; i < paths.Count; i++) poly.SetPath(i, paths[i]);
            return poly;
        }

        static Vector2[] ToBody(List<Vector2> points, SpriteRenderer sr, Transform body)
        {
            Vector2[] result = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++) {
                Vector3 p = new Vector3(sr.flipX ? -points[i].x : points[i].x, sr.flipY ? -points[i].y : points[i].y, 0);
                result[i] = body.InverseTransformPoint(sr.transform.TransformPoint(p));
            }
            return result;
        }

        // --- Shots ---

        void ReadyProjectile()
        {
            Rigidbody2D rb = projectileBody.Body;
            projectileBody.gameObject.SetActive(true);
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0;
            PlaceProjectile(slingshotAnchor);
            projectile.PlayAnim(null);
            dragging = false;
            pull = Vector2.zero;
            restCenter = SlingshotCenter; // back to the slingshot for the next shot
            phase = Phase.Aiming;
        }

        void PlaceProjectile(Vector2 local)
        {
            Transform t = projectileBody.transform;
            t.localPosition = local;
            t.localRotation = Quaternion.identity;
            projectileBody.Body.position = t.position;
            projectileBody.Body.rotation = 0;
        }

        Vector2 LaunchVelocity(Vector2 pulled) =>
            -pulled / Mathf.Max(0.01f, maxPull) * launchSpeed * Mathf.Sqrt(GravityScale);

        // A press on the thrown figure aims it; any other press drags the scene
        void Aim()
        {
            bool over = stage.ScreenToStage(Input.mousePosition, out Vector3 point);
            if (Input.GetMouseButtonDown(0) && over && !panning) {
                bool onFigure = introLeft <= 0
                    && Vector2.Distance(point, projectileBody.transform.localPosition) <= grabRadius;
                if (onFigure) dragging = true;
                else StartPan(point);
            }
            if (panning) {
                Pan(over, point);
                return;
            }
            if (!dragging) return;
            if (Input.GetMouseButton(0)) {
                if (over) {
                    pull = Vector2.ClampMagnitude((Vector2)point - slingshotAnchor, maxPull);
                    PlaceProjectile(slingshotAnchor + pull);
                }
                ShowPreview(pull.magnitude >= 0.25f);
            }
            if (Input.GetMouseButtonUp(0)) {
                dragging = false;
                ShowPreview(false);
                if (pull.magnitude < 0.25f) PlaceProjectile(slingshotAnchor);
                else Launch();
            }
        }

        void ShowPreview(bool show)
        {
            Vector2 start = slingshotAnchor + pull;
            Vector2 velocity = LaunchVelocity(pull);
            Vector2 g = Physics2D.gravity * GravityScale;
            for (int i = 0; i < previewDotList.Count; i++) {
                SpriteRenderer dot = previewDotList[i];
                if (dot == null) continue;
                dot.gameObject.SetActive(show);
                if (!show) continue;
                float t = (i + 1) * previewStep;
                dot.transform.localPosition = start + velocity * t + 0.5f * g * t * t;
            }
        }

        void Launch()
        {
            Rigidbody2D rb = projectileBody.Body;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = GravityScale;
            rb.linearVelocity = LaunchVelocity(pull);
            rb.angularVelocity = 0;
            rb.WakeUp();
            projectile.PlayAnim(flyAnim);
            shotsLeft--;
            ShowShotIcons();
            knockedThisShot = 0;
            flightTime = 0;
            slowTime = 0;
            pull = Vector2.zero;
            phase = Phase.Flying;
        }

        void Update()
        {
            if (!IsPlaying || phase == Phase.Loading) return;
            float dt = Time.deltaTime;
            switch (phase) {
                case Phase.Aiming:
                    Aim();
                    break;
                case Phase.Flying:
                    Fly(dt);
                    break;
                case Phase.Settling:
                    DragScene(); // the scene can be looked around while it settles
                    settleTime += dt;
                    if (AllStill() || settleTime >= settleMaxTime) NextShot();
                    break;
            }
            if (!IsPlaying) return;
            UpdateSkyGrabbables();
            CheckTargets();
            BlinkDownTargets();
            CheckBlocks();
            UpdateBands(projectileBody.transform.localPosition, phase == Phase.Aiming);
            SetScore(bonus);

            if (phase != Phase.Ending && targetList.Count > 0 && targetList.TrueForAll(t => t.down)) {
                phase = Phase.Ending;
                endTimer = 1.5f;
                dragging = false;
                ShowPreview(false);
            }
            if (phase == Phase.Ending) {
                endTimer -= dt;
                if (endTimer <= 0) Win();
            }
        }

        void Fly(float dt)
        {
            flightTime += dt;
            Rigidbody2D rb = projectileBody.Body;
            Vector2 local = projectileBody.transform.localPosition;
            bool gone = local.x > fieldRight + 1 || local.x < FieldLeft - 1 || local.y < groundY - 2;
            slowTime = rb.linearVelocity.sqrMagnitude < 0.04f ? slowTime + dt : 0;
            if (gone || slowTime >= 0.8f || flightTime >= shotMaxTime) EndShot(gone);
        }

        void EndShot(bool gone)
        {
            if (!gone) stage.PlayEffect(MiniGameEffect.Grab, projectileBody.transform.position, projectile.scale);
            projectileBody.gameObject.SetActive(false);
            PlayEmotion(projectile.character, knockedThisShot > 0);
            settleTime = 0;
            phase = Phase.Settling;
        }

        void NextShot()
        {
            RemoveDownTargets();
            if (shotsLeft > 0) ReadyProjectile();
            else Finish();
        }

        // The characters out of the game blink until the next shot
        void BlinkDownTargets()
        {
            // By the scale of what it draws (its body keeps its physics): its pieces turn on and off on their own
            // (expressions), so their renderers are not touched
            bool visible = Mathf.Repeat(Time.time * blinkSpeed, 1) < 0.5f;
            foreach (Target t in targetList) {
                if (!t.down || t.removed || t.figure.pivot == null) continue;
                t.figure.pivot.localScale = visible ? t.drawnScale : Vector3.zero;
            }
        }

        // Before the next shot, the characters out of the game go away (a puff where they were)
        void RemoveDownTargets()
        {
            foreach (Target t in targetList) {
                if (!t.down || t.removed) continue;
                t.removed = true;
                if (t.body == null || !t.body.gameObject.activeInHierarchy) continue;
                t.figure.pivot.localScale = t.drawnScale;
                stage.PlayEffect(MiniGameEffect.Grab, t.figure.pivot.position, t.figure.scale);
                t.body.gameObject.SetActive(false);
            }
        }

        void Win()
        {
            int left = Mathf.Max(0, shotsLeft) * MiniGameScoring.ShotLeft;
            if (left > 0) {
                bonus += left;
                ReportPointsWon(left, stage.Content.TransformPoint(slingshotAnchor));
            }
            SetScore(bonus);
            PlayEmotion(projectile?.character, true);
            Finish(true);
        }

        bool AllStill()
        {
            foreach (Block b in placedBlocks)
                if (!IsStill(b.body)) return false;
            foreach (Target t in targetList)
                if (!IsStill(t.body)) return false;
            return true;
        }

        static bool IsStill(DemolitionBody body)
        {
            if (body == null || !body.gameObject.activeInHierarchy) return true;
            Rigidbody2D rb = body.Body;
            return rb.IsSleeping() || (rb.linearVelocity.sqrMagnitude < 0.04f && Mathf.Abs(rb.angularVelocity) < 15);
        }

        bool OutOfView(Vector2 local)
        {
            return local.y < groundY - 1.5f || local.x > fieldRight + 1 || local.x < FieldLeft - 1;
        }

        // --- Camera ---

        // The camera only pans left and right, always at the height of the normal view (the ground at the bottom)
        float ViewY => ViewBottom + stage.CameraSize;
        // The right part of the field, where the construction is
        Vector2 ConstructionCenter => ClampToField(new Vector2(fieldRight, ViewY));
        // The left part of the field, where the slingshot is
        Vector2 SlingshotCenter => ClampToField(new Vector2(FieldLeft, ViewY));

        void LateUpdate()
        {
            if (!IsPlaying || stage == null || onScreen == null) return;
            float dt = Time.deltaTime;
            if (panning) return; // the finger moves it (Pan)
            if (phase == Phase.Loading) {
                SmoothView(ConstructionCenter, panTime, dt);
                return;
            }
            if (introLeft > 0) {
                // Shows the construction for a while, then pans to the slingshot
                introLeft -= dt;
                SmoothView(ConstructionCenter, panTime, dt);
                return;
            }
            if (phase == Phase.Aiming) {
                SmoothView(restCenter, panTime, dt);
                return;
            }
            if (phase == Phase.Flying && projectileBody != null) {
                // After the thrown figure, lazily; never past the edges of the field
                SmoothView(projectileBody.transform.localPosition, followTime, dt);
                return;
            }
            // Settling and ending: it stays where the shot ended
            SmoothView(viewCenter, followTime, dt);
        }

        void SmoothView(Vector2 center, float moveTime, float dt)
        {
            viewCenter = Vector2.SmoothDamp(viewCenter, ClampToField(center), ref viewVelocity,
                Mathf.Max(0.01f, moveTime), Mathf.Infinity, dt);
            viewCenter = ClampToField(viewCenter);
            ApplyView();
        }

        // Inside the field (the view never shows past its edges), at the height of the view
        Vector2 ClampToField(Vector2 center)
        {
            float half = stage.CameraSize;
            float minX = FieldLeft + half, maxX = fieldRight - half;
            float x = minX <= maxX ? Mathf.Clamp(center.x, minX, maxX) : (FieldLeft + fieldRight) * 0.5f;
            return new Vector2(x, ViewY);
        }

        void ApplyView()
        {
            stage.SetView(viewCenter, stage.CameraSize);
            // The shots left stay put on the screen
            onScreen.localPosition = new Vector3(viewCenter.x, viewCenter.y, 0);
            // The background follows the camera only in part: with the camera at the slingshot the first copy fills
            // the view; as the camera goes right, the copies slide in slower than it
            if (parallax != null) {
                float start = FieldLeft + stage.CameraSize;
                parallax.localPosition = new Vector3(start + (viewCenter.x - start) * ParallaxFactor, viewCenter.y, 0);
            }
        }

        // --- Dragging the scene ---

        // Outside of aiming (ex: while everything settles): any press drags the scene
        void DragScene()
        {
            bool over = stage.ScreenToStage(Input.mousePosition, out Vector3 point);
            if (Input.GetMouseButtonDown(0) && over && !panning) StartPan(point);
            if (panning) Pan(over, point);
        }

        void StartPan(Vector2 point)
        {
            panning = true;
            panGrab = point;
            introLeft = 0; // the player looks around: no more intro
            viewVelocity = Vector2.zero;
        }

        // The point grabbed stays under the finger, until the edges of the field
        void Pan(bool over, Vector2 point)
        {
            if (Input.GetMouseButton(0) && over) {
                viewCenter = ClampToField(viewCenter + new Vector2(panGrab.x - point.x, 0));
                ApplyView();
            }
            // It stays where it was left
            restCenter = viewCenter;
            if (!Input.GetMouseButton(0)) panning = false;
        }

        void CheckTargets()
        {
            foreach (Target t in targetList) {
                if (t.body == null) continue;
                Vector2 local = t.body.transform.localPosition;
                if (local.y < groundY - 8) t.body.gameObject.SetActive(false); // far below: out of the physics
                if (t.down) continue;
                float hit = t.body.HardestHit;
                t.body.HardestHit = 0;
                float angle = Mathf.Abs(Mathf.DeltaAngle(0, t.body.Body.rotation));
                if (hit >= knockSpeed || angle >= fallenAngle || OutOfView(local))
                    KnockDown(t);
            }
        }

        void KnockDown(Target t)
        {
            t.down = true;
            t.drawnScale = t.figure.pivot.localScale;
            knockedThisShot++;
            Vector3 at = t.figure.pivot.position;
            stage.PlayEffect(MiniGameEffect.Explosion, at, t.figure.scale);
            bonus += MiniGameScoring.TargetDown;
            ReportPointsWon(MiniGameScoring.TargetDown, at);
            if (!string.IsNullOrEmpty(downAnim)) t.figure.PlayAnim(downAnim);
            if (t.figure.character != null) t.figure.character.SetExpression(DefaultSad);
        }

        void CheckBlocks()
        {
            foreach (Block b in placedBlocks) {
                if (b.body == null) continue;
                Vector2 local = b.body.transform.localPosition;
                if (local.y < groundY - 8) b.body.gameObject.SetActive(false);
                if (b.down) continue;
                bool fell = local.y < b.start.y - 0.8f || OutOfView(local)
                    || Mathf.Abs(Mathf.DeltaAngle(b.startAngle, b.body.Body.rotation)) >= 40;
                if (!fell) continue;
                b.down = true;
                bonus += MiniGameScoring.BlockDown;
                ReportPointsWon(MiniGameScoring.BlockDown, b.figure.pivot.position);
            }
        }

        // The bands from the tips of the fork to the figure (aiming) or between the tips (after the shot)
        void UpdateBands(Vector2 figure, bool holding)
        {
            if (backBand == null || frontBand == null) return;
            Vector2 to = holding ? figure : (backTip + frontTip) * 0.5f;
            SetBand(backBand, backTip, to);
            SetBand(frontBand, frontTip, to);
        }

        static void SetBand(SpriteRenderer band, Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            band.transform.localPosition = (from + to) * 0.5f;
            band.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            band.transform.localScale = new Vector3(Mathf.Max(0.02f, d.magnitude), 0.09f, 1);
        }
    }
}
