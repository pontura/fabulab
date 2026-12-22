using System.Collections.Generic;
using MiniGames.Demolition;
using MiniGames.Runner;
using UnityEngine;

namespace MiniGames.Balance
{
    // BalanceDesign.movement: how the items come before they are dropped
    public static class BalanceMovement
    {
        // Sliding from one side to the other (and back), each one from the other side
        public const string Slide = "slide";
        // Hanging from a crane that swings
        public const string Crane = "crane";
    }

    // Balance tower: items come one by one over a base (sliding from side to side, or hanging from a swinging crane);
    // a touch (or Space / Down) drops the item, with the speed it had. Everything has physics: the items pile up on the
    // base and on each other. An item that stays: points (times the streak), more if it fell centered on the one under
    // it, and more for each new level of height. An item under the level of the base (it fell, or the tower fell
    // down) takes a life. The camera goes up with the tower. The height that wins reached: won (it can be endless).
    // Without lives: lost. The items are the obstacles of the config, in turns at random; without them, planks and
    // bricks drawn by the game
    public class BalanceMiniGame : MiniGame
    {
        [Tooltip("The background, still: it stays on the screen while the camera goes up")]
        [SerializeField] RunnerBackground background = new RunnerBackground(vertical: true, speedFactor: 0);

        [Header("Items (a config replaces them)")]
        [Tooltip("Characters or objects, in turns at random. Empty: planks and bricks drawn by the game")]
        [SerializeField] List<MiniGameObstacle> figures = new List<MiniGameObstacle>();

        // Slots of items in the editor
        public const int MaxKinds = 6;

        [Header("Game design (defaults: a config with 0 uses these)")]
        [Tooltip("BalanceMovement: slide, crane")]
        [SerializeField] string movement = BalanceMovement.Slide;
        [Tooltip("Height that wins, in items (one item tall each). 0: endless")]
        [SerializeField] int targetHeight = 8;
        [SerializeField] int lives = 3;
        [Tooltip("Speed of the items before they are dropped (1: normal)")]
        [SerializeField] float speed = 1;
        [Tooltip("Percent the speed grows with each item that stays (0: it doesn't grow)")]
        [SerializeField] float acceleration = 4;
        [Tooltip("Width of the base (local units of the stage)")]
        [SerializeField] float baseWidth = 3;
        [Tooltip("DemolitionGravity: moon, normal, heavy")]
        [SerializeField] string gravity = DemolitionGravity.Normal;
        [Tooltip("DemolitionBounce of the items: low, medium, high")]
        [SerializeField] string bounce = DemolitionBounce.Low;
        [Tooltip("The dotted line that shows where the item falls")]
        [SerializeField] bool showGuide = true;
        [Tooltip("Animation of the characters when they land on the tower. Empty: idle")]
        [SerializeField] string landAnim;
        [Tooltip("Animation of the characters when they fall off. Empty: idle")]
        [SerializeField] string fallAnim;

        [Header("Items")]
        [Tooltip("Side of the box each item is fitted in (times its scale of the config): one level of height")]
        [SerializeField] float itemSize = 1.2f;
        [Tooltip("Sliding speed with speed 1 (local units per second)")]
        [SerializeField] float slideSpeed = 2.4f;
        [Tooltip("The most the speed grows (times the starting one)")]
        [SerializeField] float maxSpeedGrowth = 2.5f;
        [Tooltip("A drop is perfect when its center is this close to the center of the one under it (part of its width)")]
        [SerializeField] float perfectTolerance = 0.15f;

        [Header("Crane")]
        [SerializeField] float ropeLength = 2f;
        [Tooltip("Degrees to each side")]
        [SerializeField] float craneAngle = 32;
        [Tooltip("Swings (there and back) per second, with speed 1")]
        [SerializeField] float craneSwings = 0.35f;

        [Header("Layout (local units of the stage: the view is 2 x CameraSize)")]
        [Tooltip("Extra space at the top of the view (the score and the lives are shown there)")]
        [SerializeField] float topMargin = 1.3f;
        [Tooltip("Top of the base, from the bottom of the first view")]
        [SerializeField] float baseHeight = 1.6f;
        [SerializeField] float baseThickness = 0.45f;
        [Tooltip("Room between the top of the tower and the bottom of the item that comes")]
        [SerializeField] float clearance = 1.8f;
        [Tooltip("Seconds the camera takes to go up (smoothed)")]
        [SerializeField] float cameraTime = 0.6f;
        [SerializeField] Color baseColor = new Color(0.45f, 0.35f, 0.28f);
        [SerializeField] Color pillarColor = new Color(0.33f, 0.26f, 0.21f);
        [SerializeField] Color ropeColor = new Color(0.25f, 0.25f, 0.3f);
        [SerializeField] Color craneColor = new Color(1f, 0.75f, 0.2f);
        [SerializeField] Color guideColor = new Color(1f, 1f, 1f, 0.8f);
        [SerializeField] Color goalColor = new Color(1f, 0.85f, 0.25f, 0.9f);
        [Tooltip("The planks and bricks drawn when there are no items")]
        [SerializeField] Color[] placeholderColors = {
            new Color(0.8f, 0.6f, 0.35f), new Color(0.75f, 0.4f, 0.35f), new Color(0.5f, 0.7f, 0.45f), new Color(0.45f, 0.6f, 0.85f)
        };
        [SerializeField] int sortingOrder = 10;

        [Header("Physics")]
        [Tooltip("A dropped item is still below this speed")]
        [SerializeField] float stillSpeed = 0.12f;
        [Tooltip("Seconds it has to stay still to count (then the next one comes)")]
        [SerializeField] float stillTime = 0.35f;
        [Tooltip("Seconds it waits at most for a dropped item to stop")]
        [SerializeField] float settleMaxTime = 3.5f;
        [Tooltip("Seconds it waits at most for the pieces of an item to load")]
        [SerializeField] float loadMaxTime = 5;

        [Header("Rewards")]
        [SerializeField] float rewardTime = 1.8f;
        [SerializeField] int fireworks = 5;

        [Header("Lives")]
        [SerializeField] MiniGameHearts hearts = new MiniGameHearts();

        bool defaultsKept;
        BalanceDesign defaults;
        MiniGameConfig kept;
        float charactersScale = 1;
        float objectsScale = 1;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaults = new BalanceDesign {
                movement = movement,
                targetHeight = targetHeight > 0 ? targetHeight : -1,
                lives = lives,
                speed = speed,
                acceleration = acceleration > 0 ? acceleration : -1,
                baseWidth = baseWidth,
                gravity = gravity,
                bounce = bounce,
                hideGuide = !showGuide,
                landAnim = landAnim,
                fallAnim = fallAnim
            };
        }

        static BalanceDesign Design(MiniGameConfig config) => config.balance ??= new BalanceDesign();

        static float ClampSpeed(float v) => Mathf.Clamp(v, 0.3f, 3f);
        static float ClampBaseWidth(float v) => Mathf.Clamp(v, 1f, 8f);

        // --- Editor ---

        public override void DescribeParts(MiniGameConfig config, IMiniGameParts parts)
        {
            DescribeFigures(parts, "Ítem", config.obstacles, MaxKinds);
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            base.FillDefaults(config);
            BalanceDesign d = Design(config);
            if (string.IsNullOrEmpty(d.movement)) d.movement = defaults.movement;
            if (d.targetHeight == 0) d.targetHeight = defaults.targetHeight;
            if (d.lives <= 0) d.lives = defaults.lives;
            d.speed = ClampSpeed(d.speed <= 0 ? defaults.speed : d.speed);
            if (d.acceleration == 0) d.acceleration = defaults.acceleration;
            d.baseWidth = ClampBaseWidth(d.baseWidth <= 0 ? defaults.baseWidth : d.baseWidth);
            if (string.IsNullOrEmpty(d.gravity)) d.gravity = defaults.gravity;
            if (string.IsNullOrEmpty(d.bounce)) d.bounce = defaults.bounce;
        }

        public override MiniGameEffect[] UsedEffects => new[] { MiniGameEffect.TileWin, MiniGameEffect.Crash, MiniGameEffect.Explosion };

        public override void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings)
        {
            BalanceDesign d = Design(config);
            settings.Choice("Cómo vienen los ítems", new[] { "Se deslizan de lado a lado", "Cuelgan de una grúa" },
                new[] { BalanceMovement.Slide, BalanceMovement.Crane },
                () => d.movement == BalanceMovement.Crane ? BalanceMovement.Crane : BalanceMovement.Slide, v => d.movement = v);
            // 0 is the default: endless is saved as a negative number
            settings.Number("Altura para ganar, en ítems (0 = sin fin)",
                () => Mathf.Max(0, d.targetHeight), v => d.targetHeight = v >= 1 ? Mathf.RoundToInt(v) : -1);
            settings.Number("Vidas", () => d.lives, v => d.lives = Mathf.Max(1, Mathf.RoundToInt(v)));
            settings.Range("Velocidad", 0.3f, 3f, 0.1f, () => d.speed, v => d.speed = ClampSpeed(v));
            settings.Range("Cuánto se acelera con cada ítem (%)", 0, 15, 1, () => Mathf.Max(0, d.acceleration),
                v => d.acceleration = v > 0 ? v : -1);
            settings.Range("Ancho de la base", 1, 8, 0.5f, () => d.baseWidth, v => d.baseWidth = ClampBaseWidth(v));
            settings.Choice("Gravedad", new[] { "Luna", "Normal", "Pesada" },
                new[] { DemolitionGravity.Moon, DemolitionGravity.Normal, DemolitionGravity.Heavy },
                () => string.IsNullOrEmpty(d.gravity) ? DemolitionGravity.Normal : d.gravity, v => d.gravity = v);
            settings.Choice("Rebote de los ítems", new[] { "Poco", "Medio", "Mucho" },
                new[] { DemolitionBounce.Low, DemolitionBounce.Medium, DemolitionBounce.High },
                () => string.IsNullOrEmpty(d.bounce) ? DemolitionBounce.Low : d.bounce, v => d.bounce = v);
            settings.Choice("Guía de caída", new[] { "Sí: se ve dónde cae", "No" }, new[] { "si", "no" },
                () => d.hideGuide ? "no" : "si", v => d.hideGuide = v == "no");
            settings.Animation("Animación de los personajes al aterrizar", "Quieto", () => d.landAnim, v => d.landAnim = v);
            settings.Animation("Animación de los personajes al caerse", "Quieto", () => d.fallAnim, v => d.fallAnim = v);
        }

        public override bool UsesCharacterAnims => false;
        public override bool UsesLevelDuration => false;
        protected override bool OneBackgroundByDefault => true;

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            kept = config.Clone();
            BalanceDesign d = config.balance ?? new BalanceDesign();
            movement = string.IsNullOrEmpty(d.movement) ? defaults.movement : d.movement;
            targetHeight = d.targetHeight == 0 ? Mathf.Max(0, defaults.targetHeight) : Mathf.Max(0, d.targetHeight);
            lives = d.lives > 0 ? d.lives : defaults.lives;
            speed = ClampSpeed(d.speed > 0 ? d.speed : defaults.speed);
            acceleration = d.acceleration == 0 ? Mathf.Max(0, defaults.acceleration) : Mathf.Max(0, d.acceleration);
            baseWidth = ClampBaseWidth(d.baseWidth > 0 ? d.baseWidth : defaults.baseWidth);
            gravity = string.IsNullOrEmpty(d.gravity) ? defaults.gravity : d.gravity;
            bounce = string.IsNullOrEmpty(d.bounce) ? defaults.bounce : d.bounce;
            showGuide = !d.hideGuide;
            landAnim = d.landAnim;
            fallAnim = d.fallAnim;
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
            config.balance = new BalanceDesign {
                movement = movement,
                targetHeight = targetHeight > 0 ? targetHeight : -1,
                lives = lives,
                speed = speed,
                acceleration = acceleration > 0 ? acceleration : -1,
                baseWidth = baseWidth,
                gravity = gravity,
                bounce = bounce,
                hideGuide = !showGuide,
                landAnim = landAnim,
                fallAnim = fallAnim
            };
            config.obstacles = CopyFigures(figures);
            config.Normalize();
            return config;
        }

        // --- Play ---

        class Item
        {
            public MiniGameFigure figure;
            public Transform root;
            public Rigidbody2D body;
            public Collider2D shape;
            public DemolitionBody contact;
            // What it draws (local units), once loaded
            public Vector2 size;
            // Loading: the same pieces drawn for a while
            public bool ready;
            public int lastCount = -1;
            public float stable, loadTime;
            // Dropped and after
            public bool dropped, landed, settled, fallen, frozen;
            public float still, airTime;
        }

        enum Phase { Loading, Moving, Falling, Reward, Ending }

        readonly List<Item> items = new List<Item>();
        readonly List<SpriteRenderer> guideDots = new List<SpriteRenderer>();
        Item current, next;
        Item lastCounted;
        Phase phase;
        float phaseTime;
        Transform onScreen;
        Transform loadingHolder;
        PhysicsMaterial2D itemMaterial, baseMaterial;
        SpriteRenderer rope, trolley;

        float baseTop;
        float towerTop;
        int bestLevel;
        int placed;
        int streak;
        int livesLeft;
        int bonus;
        int itemCount;
        int fromRight;      // the side the next one comes from (slide); the side the crane starts (crane)
        float viewY, viewVelocity;
        // Slide
        float slideX, slideDirection;
        // Crane
        float swingPhase;
        Vector2 lastPosition;
        Vector2 motion;
        int fireworksLeft;
        float nextFirework;

        float Half => stage.CameraSize;
        float GravityScale => DemolitionGravity.Scale(gravity);
        float SpeedFactor => speed * Mathf.Min(Mathf.Max(1, maxSpeedGrowth), 1 + acceleration * 0.01f * placed);
        bool IsCrane => movement == BalanceMovement.Crane;
        float GoalY => baseTop + targetHeight * itemSize;

        public override void Play()
        {
            KeepDefaults();
            stage.Clear();
            background.Clear();
            hearts.Clear();
            items.Clear();
            guideDots.Clear();
            current = next = lastCounted = null;

            onScreen = new GameObject("OnScreen").transform;
            onScreen.SetParent(stage.Content, false);
            CreateBackground();
            loadingHolder = new GameObject("Loading").transform;
            loadingHolder.SetParent(stage.Content, false);
            loadingHolder.localPosition = new Vector3(0, -60, 0); // out of the view while they load

            CreateMaterials();
            baseTop = -Half + baseHeight;
            CreateBase();
            CreateGoal();
            CreateCrane();
            CreateGuide();

            livesLeft = Mathf.Max(1, lives);
            hearts.Create(stage, livesLeft, onScreen);
            hearts.Show(livesLeft);
            bonus = 0;
            streak = 0;
            placed = 0;
            itemCount = 0;
            bestLevel = 0;
            towerTop = baseTop;
            // Spawn turns it: the first one comes from the right
            fromRight = -1;
            viewY = 0;
            viewVelocity = 0;
            ApplyView();
            ResetScore();
            next = CreateItem();
            phase = Phase.Loading;
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            items.Clear();
            guideDots.Clear();
            hearts.Clear();
            current = next = lastCounted = null;
        }

        // The background stays on the screen: it goes up with the camera
        void CreateBackground()
        {
            background.Vertical = true;
            background.StartBackgroundId = null;
            background.EndBackgroundId = null;
            HashSet<Transform> before = new HashSet<Transform>();
            foreach (Transform child in stage.Content) before.Add(child);
            background.Init(stage);
            List<Transform> added = new List<Transform>();
            foreach (Transform child in stage.Content)
                if (!before.Contains(child)) added.Add(child);
            foreach (Transform child in added) child.SetParent(onScreen, false);
        }

        void CreateMaterials()
        {
            itemMaterial ??= new PhysicsMaterial2D("BalanceItem") { friction = 0.9f };
            itemMaterial.bounciness = DemolitionBounce.Value(bounce);
            baseMaterial ??= new PhysicsMaterial2D("BalanceBase") { friction = 1f, bounciness = 0 };
        }

        SpriteRenderer Shape(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order)
        {
            return MiniGameShapes.Create(parent, name, stage.ContainerSprite, new Vector3(center.x, center.y, 0), size, color, order);
        }

        // A platform with a pillar under it, down out of the view: nothing else to land on
        void CreateBase()
        {
            float width = ClampBaseWidth(baseWidth);
            Vector2 center = new Vector2(0, baseTop - baseThickness * 0.5f);
            SpriteRenderer top = Shape(stage.Content, "Base", center, new Vector2(width, baseThickness), baseColor, sortingOrder + 5);
            BoxCollider2D box = top.gameObject.AddComponent<BoxCollider2D>();
            box.size = Vector2.one; // the sprite is 1 x 1, scaled
            box.sharedMaterial = baseMaterial;
            const float PillarHeight = 20;
            Shape(stage.Content, "Pillar", new Vector2(0, baseTop - baseThickness - PillarHeight * 0.5f),
                new Vector2(width * 0.55f, PillarHeight), pillarColor, sortingOrder + 4);
        }

        // A dashed line across the view at the height that wins
        void CreateGoal()
        {
            if (targetHeight <= 0) return;
            const int Dashes = 14;
            float width = Half * 2;
            float dash = width / Dashes;
            for (int i = 0; i < Dashes; i++)
                Shape(stage.Content, "Goal", new Vector2(-Half + dash * (i + 0.5f), GoalY), new Vector2(dash * 0.6f, 0.1f),
                    goalColor, sortingOrder + 2);
        }

        void CreateCrane()
        {
            rope = Shape(stage.Content, "Rope", Vector2.zero, Vector2.one, ropeColor, sortingOrder + 49);
            trolley = Shape(stage.Content, "Crane", Vector2.zero, new Vector2(0.9f, 0.35f), craneColor, sortingOrder + 50);
            rope.gameObject.SetActive(false);
            trolley.gameObject.SetActive(false);
        }

        void CreateGuide()
        {
            const int Dots = 10;
            for (int i = 0; i < Dots; i++) {
                SpriteRenderer dot = MiniGameShapes.Create(stage.Content, "Guide", MiniGameShapes.Circle, Vector3.zero,
                    Vector2.one * 0.11f, guideColor, sortingOrder + 3);
                dot.gameObject.SetActive(false);
                guideDots.Add(dot);
            }
        }

        // --- Items ---

        // The next item, loading out of the view (its pieces load later): ready once it draws the same for a while
        Item CreateItem()
        {
            List<MiniGameObstacle> valid = figures.FindAll(f => f != null && !string.IsNullOrEmpty(FigureId(f)));
            MiniGameObstacle source = valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
            Color color = placeholderColors != null && placeholderColors.Length > 0
                ? placeholderColors[Random.Range(0, placeholderColors.Length)] : Color.gray;
            Item item = new Item();
            item.root = new GameObject("Item_" + (++itemCount)).transform;
            item.root.SetParent(loadingHolder, false);
            item.figure = MiniGameFigure.Create(stage, source, "Figure", item.root, color, 1, charactersScale, objectsScale,
                sortingOrder + 10 + itemCount % 40);
            if (source == null) {
                // Planks and bricks
                Vector2[] shapes = { new Vector2(1.8f, 0.45f), new Vector2(1f, 1f), new Vector2(0.6f, 1.2f), new Vector2(1.3f, 0.7f) };
                Vector2 s = shapes[Random.Range(0, shapes.Length)];
                item.figure.content.localScale = new Vector3(s.x, s.y, 1);
            }
            item.figure.PlayAnim(null);
            return item;
        }

        Vector2 Box(Item item) => Vector2.one * itemSize;

        void UpdateLoading(Item item, float dt)
        {
            if (item == null || item.ready) return;
            item.figure.Fit(Box(item), item.figure.configScale);
            int count = MiniGamePhysics.DrawnPieces(item.figure);
            item.stable = count > 0 && count == item.lastCount ? item.stable + dt : 0;
            item.lastCount = count;
            item.loadTime += dt;
            if (item.stable < 0.3f && item.loadTime < loadMaxTime) return;
            item.ready = true;
            MiniGamePhysics.TurnOffOwnPhysics(item.figure);
            item.size = MiniGamePhysics.SizeOf(stage, item.figure, Box(item) * 0.8f);
        }

        // The ready one comes: from the side it is its turn (slide), or hanging from the crane
        void Spawn()
        {
            current = next;
            next = CreateItem();
            current.root.SetParent(stage.Content, false);
            fromRight = -fromRight;
            if (IsCrane) {
                swingPhase = fromRight > 0 ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f;
            } else {
                slideDirection = fromRight > 0 ? -1 : 1;
                slideX = fromRight * SlideLimit(current);
            }
            lastPosition = MovingPosition(0);
            current.root.localPosition = lastPosition;
            motion = Vector2.zero;
            phase = Phase.Moving;
            phaseTime = 0;
        }

        float SpawnY(Item item) => towerTop + clearance + item.size.y * 0.5f;
        float SlideLimit(Item item) => Mathf.Max(0.5f, Half - 0.3f - item.size.x * 0.5f);
        Vector2 CranePivot(Item item) => new Vector2(0, SpawnY(item) + item.size.y * 0.5f + ropeLength);

        // Where the coming item is after dt more seconds of moving
        Vector2 MovingPosition(float dt)
        {
            if (IsCrane) {
                swingPhase += Mathf.PI * 2 * craneSwings * SpeedFactor * dt;
                float a = Mathf.Sin(swingPhase) * craneAngle * Mathf.Deg2Rad;
                Vector2 pivot = CranePivot(current);
                // The rope reaches the top of the item
                float reach = ropeLength + current.size.y * 0.5f;
                return pivot + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * reach;
            }
            float limit = SlideLimit(current);
            slideX += slideDirection * slideSpeed * SpeedFactor * dt;
            if (slideX > limit) { slideX = limit; slideDirection = -1; }
            if (slideX < -limit) { slideX = -limit; slideDirection = 1; }
            return new Vector2(slideX, SpawnY(current));
        }

        void UpdateMoving(float dt)
        {
            Vector2 position = MovingPosition(dt);
            if (dt > 0) motion = (position - lastPosition) / dt;
            lastPosition = position;
            current.root.localPosition = position;
            // Hanging: a bit turned with the rope
            current.root.localRotation = IsCrane
                ? Quaternion.Euler(0, 0, Mathf.Sin(swingPhase) * craneAngle * 0.3f) : Quaternion.identity;
            if (WantsDrop()) Drop(current);
        }

        // A touch on the game, Space or Down
        bool WantsDrop()
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                return true;
            return Input.GetMouseButtonDown(0) && stage.ScreenToStage(Input.mousePosition, out _);
        }

        // The item gets a body of the physics, with the speed it was moving at
        void Drop(Item item)
        {
            item.dropped = true;
            Rigidbody2D rb = item.root.gameObject.AddComponent<Rigidbody2D>();
            rb.useAutoMass = true;
            rb.gravityScale = GravityScale;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.angularDamping = 0.5f;
            Collider2D shape = item.figure.character == null ? MiniGamePhysics.PieceShapes(item.figure, item.root.gameObject) : null;
            if (shape == null) {
                // A character (or nothing drawn): a box, narrower than what it draws (the arms)
                BoxCollider2D box = item.root.gameObject.AddComponent<BoxCollider2D>();
                bool character = item.figure.character != null;
                // The figure is centered on the body (its pivot is at the center of what it draws)
                box.size = new Vector2(item.size.x * (character ? 0.6f : 1f), item.size.y * (character ? 0.95f : 1f));
                shape = box;
            }
            shape.sharedMaterial = itemMaterial;
            shape.density = 1;
            rb.linearVelocity = motion;
            item.body = rb;
            item.shape = shape;
            item.contact = item.root.gameObject.AddComponent<DemolitionBody>();
            item.contact.Init(rb);
            items.Add(item);
            phase = Phase.Falling;
            phaseTime = 0;
        }

        void UpdateFalling(float dt)
        {
            Item item = current;
            if (item == null || item.fallen) {
                NextItem();
                return;
            }
            item.airTime += dt;
            if (!item.landed && item.contact.HardestHit > 0) {
                item.landed = true;
                if (!string.IsNullOrEmpty(landAnim)) item.figure.PlayAnim(landAnim);
            }
            bool moving = item.body.linearVelocity.magnitude > stillSpeed || Mathf.Abs(item.body.angularVelocity) > 8;
            item.still = moving ? 0 : item.still + dt;
            if ((item.landed && item.still >= stillTime) || item.airTime >= settleMaxTime)
                OnSettled(item);
        }

        // The dropped item stopped on the tower: its points, the height, and the next one (or the height that wins)
        void OnSettled(Item item)
        {
            item.settled = true;
            Vector3 at = item.root.position;
            int points = MiniGameScoring.BalanceItemPoints(streak);
            // Centered on the one under it (the first one: on the base)
            float underX = lastCounted != null && !lastCounted.fallen ? CenterOf(lastCounted).x : 0;
            float width = Mathf.Min(item.size.x, lastCounted != null ? lastCounted.size.x : baseWidth);
            bool perfect = Mathf.Abs(CenterOf(item).x - underX) <= width * Mathf.Clamp01(perfectTolerance);
            if (perfect) {
                points += MiniGameScoring.BalancePerfect;
                stage.PlayEffect(MiniGameEffect.TileWin, at, item.size.y);
            }
            streak++;
            placed++;
            lastCounted = item;
            AddPoints(points, at);

            UpdateTowerTop();
            int level = Mathf.FloorToInt((towerTop - baseTop) / itemSize + 0.01f);
            if (level > bestLevel) {
                AddPoints(MiniGameScoring.BalancePerLevel * (level - bestLevel), OnStage(0, towerTop));
                bestLevel = level;
            }
            if (targetHeight > 0 && towerTop >= GoalY) {
                StartReward();
                return;
            }
            NextItem();
        }

        // A local position of the stage, in the world
        Vector3 OnStage(float x, float y) => stage.Content.TransformPoint(new Vector3(x, y, 0));

        void AddPoints(int points, Vector3 at)
        {
            bonus += points;
            SetScore(bonus);
            ReportPointsWon(points, at);
        }

        void NextItem()
        {
            current = null;
            phase = Phase.Loading;
            phaseTime = 0;
        }

        // Local position of the center of what it draws now
        Vector2 CenterOf(Item item)
        {
            if (item.shape != null) return stage.Content.InverseTransformPoint(item.shape.bounds.center);
            return item.root.localPosition;
        }

        float TopOf(Item item)
        {
            if (item.shape != null) return stage.Content.InverseTransformPoint(item.shape.bounds.max).y;
            return item.root.localPosition.y + item.size.y * 0.5f;
        }

        // The highest point of the items on the tower (the base, without them)
        void UpdateTowerTop()
        {
            towerTop = baseTop;
            foreach (Item i in items)
                if (i.settled && !i.fallen) towerTop = Mathf.Max(towerTop, TopOf(i));
        }

        // An item all under the level of the base fell: a life (the tower falling down can take several). Far under
        // the view: removed. The ones far under the view while on the tower: frozen, the physics stays light
        void CheckItems()
        {
            float viewBottom = viewY - Half;
            for (int k = items.Count - 1; k >= 0; k--) {
                Item item = items[k];
                if (item.root == null) {
                    items.RemoveAt(k);
                    continue;
                }
                if (!item.fallen && TopOf(item) < baseTop - 0.1f) OnFallen(item);
                if (item.fallen && TopOf(item) < viewBottom - 6) {
                    Destroy(item.root.gameObject);
                    items.RemoveAt(k);
                    continue;
                }
                if (item.settled && !item.fallen && !item.frozen && TopOf(item) < viewBottom - 1) {
                    item.frozen = true;
                    item.body.bodyType = RigidbodyType2D.Static;
                }
            }
        }

        void OnFallen(Item item)
        {
            item.fallen = true;
            stage.PlayEffect(MiniGameEffect.Crash, OnStage(CenterOf(item).x, baseTop), item.size.y);
            if (!string.IsNullOrEmpty(fallAnim)) item.figure.PlayAnim(fallAnim);
            if (phase == Phase.Reward || phase == Phase.Ending) return;
            streak = 0;
            livesLeft--;
            hearts.Show(livesLeft);
            if (lastCounted == item) lastCounted = null;
            if (livesLeft <= 0) {
                phase = Phase.Ending;
                phaseTime = 0;
            }
        }

        // --- End ---

        void StartReward()
        {
            phase = Phase.Reward;
            phaseTime = 0;
            fireworksLeft = Mathf.Max(0, fireworks);
            nextFirework = 0.1f;
        }

        void UpdateReward()
        {
            if (fireworksLeft > 0 && phaseTime >= nextFirework) {
                fireworksLeft--;
                nextFirework += Mathf.Max(0.1f, (rewardTime - 0.5f) / Mathf.Max(1, fireworks));
                Vector2 at = new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(baseTop, towerTop + 0.5f));
                stage.PlayEffect(Random.value < 0.5f ? MiniGameEffect.Explosion : MiniGameEffect.TileWin,
                    OnStage(at.x, at.y), itemSize);
            }
            if (phaseTime >= rewardTime) Finish(true);
        }

        // --- Update ---

        void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.deltaTime;
            phaseTime += dt;
            hearts.Tick(dt);
            UpdateLoading(next, dt);
            CheckItems();

            switch (phase) {
                case Phase.Loading:
                    if (next != null && next.ready) Spawn();
                    break;
                case Phase.Moving:
                    UpdateMoving(dt);
                    break;
                case Phase.Falling:
                    UpdateFalling(dt);
                    break;
                case Phase.Reward:
                    UpdateReward();
                    break;
                case Phase.Ending:
                    // The fall is seen before the end
                    if (phaseTime >= 1.2f) Finish();
                    break;
            }
            if (!IsPlaying) return;
            UpdateCrane();
            UpdateGuide();
            FollowTower(dt);
        }

        void UpdateCrane()
        {
            bool show = IsCrane && phase == Phase.Moving && current != null;
            rope.gameObject.SetActive(show);
            trolley.gameObject.SetActive(show);
            if (!show) return;
            Vector2 pivot = CranePivot(current);
            Vector2 tip = current.root.localPosition;
            Vector2 top = tip + (pivot - tip).normalized * current.size.y * 0.5f;
            Vector2 middle = (pivot + top) * 0.5f;
            float length = Vector2.Distance(pivot, top);
            rope.transform.localPosition = new Vector3(middle.x, middle.y, 0);
            rope.transform.localScale = new Vector3(0.07f, Mathf.Max(0.01f, length), 1);
            rope.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (Vector3)(pivot - top));
            trolley.transform.localPosition = new Vector3(pivot.x, pivot.y + 0.1f, 0);
        }

        // Dots from the coming item straight down to the tower
        void UpdateGuide()
        {
            bool show = showGuide && phase == Phase.Moving && current != null;
            Vector3 at = show ? current.root.localPosition : Vector3.zero;
            float fromY = at.y - (show ? current.size.y * 0.5f + 0.15f : 0);
            float x = at.x;
            for (int i = 0; i < guideDots.Count; i++) {
                SpriteRenderer dot = guideDots[i];
                dot.gameObject.SetActive(show);
                if (!show) continue;
                float y = Mathf.Lerp(fromY, towerTop + 0.1f, (i + 0.5f) / guideDots.Count);
                dot.transform.localPosition = new Vector3(x, y, 0);
            }
        }

        // The camera goes up so the coming item (or the top of the tower) is always in the view; it never goes under
        // the first view
        void FollowTower(float dt)
        {
            float wantedTop = towerTop + clearance + itemSize * 1.2f + (IsCrane ? ropeLength + 0.6f : 0);
            float target = Mathf.Max(0, wantedTop + topMargin - Half);
            viewY = Mathf.SmoothDamp(viewY, target, ref viewVelocity, Mathf.Max(0.05f, cameraTime), Mathf.Infinity, dt);
            ApplyView();
        }

        void ApplyView()
        {
            stage.SetView(new Vector2(0, viewY), Half);
            if (onScreen != null) onScreen.localPosition = new Vector3(0, viewY, 0);
        }
    }
}
