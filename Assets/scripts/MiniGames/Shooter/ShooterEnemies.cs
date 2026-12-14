using BoardItems.Characters;
using System;
using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Shooter
{
    // How the enemies move. It depends on their slot in the editor (ForSlot): enemy 1 straight down, enemy 2 a small
    // ship (zigzag, dive or crossing from a side), enemy 3 a U, enemy 4 an 8
    public static class ShooterPatterns
    {
        public const string Straight = "straight";
        public const string Zigzag = "zigzag";
        // They go towards the X of the ship while they come down
        public const string Dive = "dive";
        // They cross the view from one side to the other, going down a little
        public const string Side = "side";
        // Down one side, a curve at the bottom and up the other side
        public const string UTurn = "uturn";
        // Down one side to the height the ship had when it appeared, across to the other side and down again
        public const string Sweep = "sweep";
        // The power-ups: down a bit past the middle, up almost to the top, down to the middle and out by the top,
        // always in zigzag
        public const string PowerUp = "powerup";
        // Old value of ShooterDesign.enemyPattern (no longer used: the pattern depends on the slot)
        public const string Mixed = "mixed";

        static readonly string[] SmallShip = { Zigzag, Dive, Side };

        // The pattern of an enemy of that slot (0: the first object of the enemies)
        public static string ForSlot(int slot)
        {
            switch (slot) {
                case 1: return SmallShip[UnityEngine.Random.Range(0, SmallShip.Length)];
                case 2: return UTurn;
                case 3: return Sweep;
                default: return Straight;
            }
        }

        // The ones that follow a fixed path (their position is computed from the distance they went)
        public static bool FollowsPath(string pattern) => pattern == UTurn || pattern == Sweep || pattern == PowerUp;
    }

    // The power-ups of the shooter (ShooterDesign): what each one does is in ShooterMiniGame
    public static class ShooterPowerUps
    {
        // Destroys every enemy in the view
        public const string Bomb = "bomb";
        // The ship goes up a whole background very fast, without losing lives
        public const string Teleport = "teleport";
        // The next ship (1 -> 2 -> 3), that shoots more
        public const string Strong = "strong";
    }

    // The enemies of the shooter: they come down from the top, from the same list as the obstacles of the runner
    // (characters or objects; empty: placeholders), and the power-ups. Loaded the first time they are needed and then
    // reused, like the obstacles of the runner. Each one is centered on its pivot: its position is its center
    [Serializable]
    public class ShooterEnemies
    {
        [Tooltip("Max enemies kept loaded (active + reusable)")]
        [SerializeField] int maxPoolSize = 24;
        [Tooltip("Scale of every enemy (the scale of each object and Characters Scale go on top of it)")]
        [SerializeField] float scale = 0.5f;
        [Tooltip("Enemies that come together (random between min and max), side by side. Max grows with the " +
                 "difficulty curve (Progress): at the start only Min come")]
        [SerializeField] int minPerSpawn = 1;
        [SerializeField] int maxPerSpawn = 5;
        [Tooltip("Seconds before the first enemies")]
        [SerializeField] float firstSpawnDelay = 1.5f;
        [Tooltip("Distance from the sides of the view where no enemy appears")]
        [SerializeField] float sideMargin = 0.8f;
        [Tooltip("Extra distance outside the view to spawn and remove them")]
        [SerializeField] float margin = 1.5f;
        [Tooltip("Part of each of their pieces that counts as a hit (1 = the whole piece; less forgives the edges)")]
        [SerializeField] float pieceHitFactor = 0.85f;
        [SerializeField] Color placeholderColor = new Color(0.9f, 0.45f, 0.35f);
        [SerializeField] int sortingOrder = 10;

        [Header("Patterns")]
        [SerializeField] float zigzagAmplitude = 1.5f;
        [Tooltip("Zigzags per second")]
        [SerializeField] float zigzagFrequency = 0.6f;
        [Tooltip("How fast the ones in dive go towards the ship in X (world units per second)")]
        [SerializeField] float diveSideSpeed = 2f;
        [Tooltip("The ones that cross from a side: their speed across, relative to the speed of the enemies")]
        [SerializeField] float sideSpeedFactor = 1.5f;
        [Tooltip("The ones that cross from a side: how fast they go down meanwhile, relative to the speed of the enemies")]
        [SerializeField] float sideFallFactor = 0.3f;
        [Tooltip("The ones that cross from a side: they appear between these heights (part of the half of the view above the center)")]
        [SerializeField] Vector2 sideStartHeight = new Vector2(0.1f, 0.8f);
        [Tooltip("U: Y of the center of its curve (its bottom is one radius below)")]
        [SerializeField] float uTurnCenterY = -1.3f;
        [Tooltip("U: smallest radius (its radius is the distance from the center where it appears)")]
        [SerializeField] float uTurnMinRadius = 1f;
        [Tooltip("Sweep: it comes down by a side at least this part of the way from the center to the edge (0.5: half)")]
        [Range(0, 1)]
        [SerializeField] float sweepMinSide = 0.5f;
        [Tooltip("How fast they turn towards where they go (0: they don't turn)")]
        [SerializeField] float turnSpeed = 10f;

        [Header("Shots of the enemies (the ones that go straight down shoot 3 down; the others one where they look)")]
        [Tooltip("Seconds between the shots of each enemy (each time random between 0.6 and 1.4 times this). 0: they don't shoot")]
        [SerializeField] float fireInterval = 2.5f;
        [Tooltip("They only shoot while they are this far inside the view (from its edges)")]
        [SerializeField] float fireInsideMargin = 0.5f;

        [Header("Power-ups (collected by the ship)")]
        [Tooltip("Chance of each spawn to bring one (one of the power-ups of the config, at random)")]
        [Range(0, 1)]
        [SerializeField] float grabbableChance = 0.25f;
        [Tooltip("Their speed, relative to the speed of the enemies")]
        [SerializeField] float grabbableSpeedFactor = 0.233f;
        [Tooltip("The heights they go to, in order, before going out by the top (part of the half of the view: " +
                 "-1 bottom, 0 middle, 1 top)")]
        [SerializeField] float[] powerUpStops = { -0.2f, 0.8f, 0f };
        [Tooltip("Their zigzag: how far to each side (world units) and how many per second")]
        [SerializeField] float powerUpZigzagAmplitude = 1f;
        [SerializeField] float powerUpZigzagFrequency = 0.167f;

        struct Source
        {
            public string characterId;
            public string objectId;
            public float scale;
            public int slot; // of the enemies in the editor: its pattern (ShooterPatterns.ForSlot)
            public string powerUp; // ShooterPowerUps; null: an enemy
            public bool grabbable => powerUp != null;
            public string Key => grabbable ? "powerup_" + powerUp + "_" + objectId
                : characterId != null ? "character_" + characterId : "object_" + objectId + "_" + scale;
        }

        class Enemy
        {
            public string key;
            public Transform transform; // pivot: at the center of the enemy
            public Transform content;
            public CharacterManager character; // null when it is an object or a placeholder
            public float baseScale;
            public bool active;
            public string powerUp; // ShooterPowerUps; null: an enemy
            public bool grabbable => powerUp != null;
            public bool centered; // characters: centered once (their animations move their parts)
            public SpriteRenderer[] renderers;
            public string pattern;
            public float baseX;
            public float time;
            public float side; // 1 or -1: the side it starts on (Side, UTurn, Sweep)
            public float turnY; // Sweep: the height where it goes across (the one of the ship when it appeared)
            public float fallShift; // what the world made it go down besides its path (FollowsPath)
            public float pathDistance; // how far it went along its path (FollowsPath): the speed may change meanwhile
            public bool done; // it left the view by the top or a side
            public float fireTimer; // seconds to its next shot
            public int life;
            // Measured every frame: its pieces
            public readonly HitShape shape = new HitShape();
            public Vector3 Center => shape.IsEmpty ? transform.position : shape.Center;
        }

        readonly List<Enemy> pool = new List<Enemy>();
        readonly List<Source> sources = new List<Source>();
        MiniGameStage stage;
        float spawnY;
        float despawnY;
        float halfWidth;
        float timeToSpawn;

        public List<ObstacleCharacter> Characters { get; set; } = new List<ObstacleCharacter>();
        public float CharactersScale { get; set; } = 1;
        public float ObjectsScale { get; set; } = 1;
        // The power-ups that come down (ShooterPowerUps -> id of its object). Empty: none
        public Dictionary<string, string> PowerUps { get; set; } = new Dictionary<string, string>();
        readonly List<string> powerUpKinds = new List<string>();
        // Animation the characters play while they come (a state of their animator). Empty = walk
        public string CharactersAnim { get; set; }
        public float Speed { get; set; } = 2.5f;
        public float SpawnInterval { get; set; } = 1.2f;
        public int Life { get; set; } = 1;
        // How far the difficulty curve went (0: the start, 1: the end): more enemies come together as it grows
        public float Progress { get; set; } = 1;

        // False: no more enemies (the ones in the view keep moving). Ex: at the end of the level
        public bool Spawning { get; set; } = true;

        // An enemy shoots: from where (world space), the direction (normalized) and whether it is the triple shot
        // (the ones that go straight down: 3 shots down, like the ship 3)
        public event Action<Vector3, Vector3, bool> OnFire;

        public void Init(MiniGameStage stage)
        {
            this.stage = stage;
            pool.Clear();
            Spawning = true;
            halfWidth = stage.CameraSize;
            spawnY = stage.CameraSize + margin;
            despawnY = -spawnY;
            timeToSpawn = firstSpawnDelay;

            sources.Clear();
            for (int i = 0; i < Characters.Count; i++) {
                ObstacleCharacter c = Characters[i];
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.objectId))
                    sources.Add(new Source { objectId = c.objectId, scale = c.scale > 0 ? c.scale : ObjectsScale, slot = i });
                else if (!string.IsNullOrEmpty(c.characterId))
                    sources.Add(new Source { characterId = c.characterId, scale = 1, slot = i });
            }
            powerUpKinds.Clear();
            if (PowerUps != null)
                foreach (KeyValuePair<string, string> p in PowerUps)
                    if (!string.IsNullOrEmpty(p.Value)) powerUpKinds.Add(p.Key);
        }

        public void Clear()
        {
            pool.Clear(); // the stage destroys the GameObjects
        }

        // Y of the ship in the last Tick: the sweep ones go across at the one it had when they appeared
        float shipY;

        // targetX, targetY: where the ship is (the dive ones go towards its X, the sweep ones go across at its Y).
        // extraFall: what they go down besides their own movement (ex: the teleport makes the world go by faster)
        public void Tick(float deltaTime, float targetX, float targetY, float extraFall = 0)
        {
            shipY = targetY;
            foreach (Enemy e in pool) {
                if (!e.active) continue;
                // The ones that follow a path get their position from it every frame: the extra fall goes on top
                bool path = ShooterPatterns.FollowsPath(e.pattern);
                if (path) e.fallShift += extraFall;
                Move(e, deltaTime, targetX);
                if (extraFall != 0 && !path)
                    e.transform.localPosition += Vector3.down * extraFall;
                Measure(e);
                if (e.done || e.transform.localPosition.y < despawnY) {
                    SetActive(e, false);
                    continue;
                }
                UpdateFire(e, deltaTime);
            }

            if (!Spawning)
                return;
            timeToSpawn -= deltaTime;
            if (timeToSpawn <= 0) {
                Spawn();
                timeToSpawn = Mathf.Max(0.1f, SpawnInterval);
            }
        }

        void Move(Enemy e, float deltaTime, float targetX)
        {
            e.time += deltaTime;
            Vector3 from = e.transform.localPosition;
            Vector3 pos = from;
            float speed = e.grabbable ? Speed * grabbableSpeedFactor : Speed;
            string pattern = e.pattern;
            switch (pattern) {
                case ShooterPatterns.Zigzag:
                    pos.y -= speed * deltaTime;
                    pos.x = e.baseX + zigzagAmplitude * Mathf.Sin(e.time * zigzagFrequency * Mathf.PI * 2);
                    pos.x = ClampX(pos.x);
                    break;
                case ShooterPatterns.Dive:
                    pos.y -= speed * deltaTime;
                    pos.x = ClampX(Mathf.MoveTowards(pos.x, targetX, diveSideSpeed * deltaTime));
                    break;
                case ShooterPatterns.Side:
                    pos.x += e.side * speed * sideSpeedFactor * deltaTime;
                    pos.y -= speed * sideFallFactor * deltaTime;
                    if (pos.x * e.side > halfWidth + margin)
                        e.done = true;
                    break;
                case ShooterPatterns.UTurn:
                case ShooterPatterns.Sweep:
                case ShooterPatterns.PowerUp:
                    e.pathDistance += speed * deltaTime;
                    pos = PathAt(e, e.pathDistance);
                    break;
                default:
                    pos.y -= speed * deltaTime;
                    pos.x = ClampX(pos.x);
                    break;
            }
            e.transform.localPosition = pos;
            // The power-ups don't turn
            if (pattern != ShooterPatterns.Straight && pattern != ShooterPatterns.PowerUp)
                Face(e, pos - from, deltaTime);
        }

        // Each enemy shoots from time to time while it is inside the view: the ones that go straight down 3 shots down,
        // the others one straight where they look. From its edge, in that direction
        void UpdateFire(Enemy e, float deltaTime)
        {
            if (e.grabbable || fireInterval <= 0 || OnFire == null) return;
            Vector3 p = e.transform.localPosition;
            float inside = halfWidth - fireInsideMargin;
            if (Mathf.Abs(p.x) > inside || Mathf.Abs(p.y) > inside) return;
            e.fireTimer -= deltaTime;
            if (e.fireTimer > 0) return;
            e.fireTimer = NextFireTime();
            bool triple = e.pattern == ShooterPatterns.Straight;
            Vector3 direction = triple ? Vector3.down : e.transform.rotation * Vector3.down;
            direction.z = 0;
            direction.Normalize();
            Vector3 from = e.Center;
            if (!e.shape.IsEmpty) {
                Rect b = e.shape.Bounds;
                from += direction * Mathf.Min(b.width, b.height) * 0.5f;
            }
            OnFire(from, direction, triple);
        }

        float NextFireTime() => fireInterval * UnityEngine.Random.Range(0.6f, 1.4f);

        float ClampX(float x) => Mathf.Clamp(x, -halfWidth + sideMargin, halfWidth - sideMargin);

        // Turns it towards where it goes (drawn looking down: going straight down it is not turned)
        void Face(Enemy e, Vector3 velocity, float deltaTime)
        {
            if (turnSpeed <= 0 || velocity.sqrMagnitude < 0.0000001f) return;
            float target = Mathf.Atan2(velocity.x, -velocity.y) * Mathf.Rad2Deg;
            float angle = Mathf.LerpAngle(e.transform.localEulerAngles.z, target, 1 - Mathf.Exp(-turnSpeed * deltaTime));
            e.transform.localRotation = Quaternion.Euler(0, 0, angle);
        }

        // Where an enemy that follows a path (UTurn, Sweep, PowerUp) is after going that distance
        Vector3 PathAt(Enemy e, float distance)
        {
            Vector3 pos;
            if (e.pattern == ShooterPatterns.PowerUp) {
                pos = PowerUpAt(e, distance);
            } else if (e.pattern == ShooterPatterns.UTurn) {
                // Down one side, half a circle at the bottom, up the other side and out by the top
                float r = URadius(e);
                float down = spawnY - uTurnCenterY;
                float arc = Mathf.PI * r;
                if (distance < down)
                    pos = new Vector3(e.side * r, spawnY - distance, 0);
                else if (distance < down + arc) {
                    float a = (distance - down) / r;
                    pos = new Vector3(e.side * r * Mathf.Cos(a), uTurnCenterY - r * Mathf.Sin(a), 0);
                } else {
                    pos = new Vector3(-e.side * r, uTurnCenterY + distance - down - arc, 0);
                    if (pos.y > spawnY) e.done = true;
                }
            } else {
                // Down its side to turnY, across to the other edge and down again (out by the bottom)
                float w = Mathf.Max(0, halfWidth - sideMargin);
                float fromX = e.side * Mathf.Clamp(Mathf.Abs(e.baseX), w * sweepMinSide, w);
                float toX = -e.side * w;
                float down = spawnY - e.turnY;
                float across = Mathf.Abs(toX - fromX);
                if (distance < down)
                    pos = new Vector3(fromX, spawnY - distance, 0);
                else if (distance < down + across)
                    pos = new Vector3(Mathf.MoveTowards(fromX, toX, distance - down), e.turnY, 0);
                else
                    pos = new Vector3(toX, e.turnY - (distance - down - across), 0);
            }
            pos.y -= e.fallShift;
            return pos;
        }

        // A power-up: from the top through its stops (powerUpStops) and out by the top. The distance counts only the
        // vertical way; the zigzag goes on top of it, in time
        Vector3 PowerUpAt(Enemy e, float distance)
        {
            float y = spawnY;
            float left = distance;
            bool arrived = false;
            int count = (powerUpStops != null ? powerUpStops.Length : 0) + 1;
            for (int i = 0; i < count; i++) {
                float target = i < count - 1 ? Mathf.Clamp(powerUpStops[i], -1, 1) * halfWidth : spawnY;
                float length = Mathf.Abs(target - y);
                if (left <= length) {
                    y = Mathf.MoveTowards(y, target, left);
                    arrived = true;
                    break;
                }
                left -= length;
                y = target;
            }
            if (!arrived) e.done = true; // out by the top
            float limit = Mathf.Max(0, halfWidth - sideMargin - powerUpZigzagAmplitude);
            float x = Mathf.Clamp(e.baseX, -limit, limit)
                + powerUpZigzagAmplitude * Mathf.Sin(e.time * powerUpZigzagFrequency * Mathf.PI * 2);
            return new Vector3(x, y, 0);
        }

        // The U is as wide as the distance from the center where it appeared, and fits in the view
        float URadius(Enemy e)
        {
            float max = Mathf.Min(halfWidth - sideMargin, uTurnCenterY + halfWidth - sideMargin);
            return Mathf.Clamp(Mathf.Abs(e.baseX), Mathf.Min(uTurnMinRadius, max), Mathf.Max(0.1f, max));
        }

        // Centers it on its pivot (objects every frame: their items load later) and measures its pieces
        void Measure(Enemy e)
        {
            bool isObject = e.character == null;
            if (isObject || e.renderers == null || e.renderers.Length == 0)
                e.renderers = BottomPivot.GetRenderers(e.content, itemsOnly: isObject);
            if (!e.centered || isObject)
                e.centered = CenterPivot.Align(e.transform, e.content, e.renderers, moveChildren: isObject) && !isObject;
            e.shape.Measure(e.renderers, pieceHitFactor);
        }

        // A shot (its box in world space): the first enemy one of whose pieces it touches takes it (true).
        // onDestroyed: the center of the enemy and its character (null: an object), when it had no life left
        public bool Shoot(Rect shot, Action<Vector3, CharacterManager> onDestroyed)
        {
            foreach (Enemy e in pool) {
                if (!e.active || e.grabbable || !e.shape.Overlaps(shot)) continue;
                e.life--;
                if (e.life <= 0) {
                    Vector3 center = e.Center;
                    SetActive(e, false);
                    onDestroyed(center, e.character);
                }
                return true;
            }
            return false;
        }

        // A piece of an enemy touches a piece of the ship (the enemy is destroyed). character: the one touched
        // (null: an object)
        public bool HitsShip(HitShape ship, out Vector3 center, out CharacterManager character)
        {
            foreach (Enemy e in pool) {
                if (!e.active || e.grabbable || !e.shape.Overlaps(ship)) continue;
                center = e.Center;
                character = e.character;
                SetActive(e, false);
                return true;
            }
            center = default;
            character = null;
            return false;
        }

        // Collects the power-ups the ship touches now. onCollected: the center of each one and its kind
        // (ShooterPowerUps)
        public void Collect(HitShape ship, Action<Vector3, string> onCollected)
        {
            foreach (Enemy e in pool) {
                if (!e.active || !e.grabbable || !e.shape.Overlaps(ship)) continue;
                Vector3 center = e.Center;
                string powerUp = e.powerUp;
                SetActive(e, false);
                onCollected(center, powerUp);
            }
        }

        // The bomb: every enemy in the view is destroyed (not the power-ups). onDestroyed: as Shoot
        public void DestroyAllInView(Action<Vector3, CharacterManager> onDestroyed)
        {
            foreach (Enemy e in pool) {
                if (!e.active || e.grabbable || e.shape.IsEmpty) continue;
                // Still above the view or beside it: not seen yet
                Vector3 p = e.transform.localPosition;
                if (p.y - e.shape.Bounds.height * 0.5f > halfWidth) continue;
                if (Mathf.Abs(p.x) - e.shape.Bounds.width * 0.5f > halfWidth) continue;
                Vector3 center = e.Center;
                SetActive(e, false);
                onDestroyed(center, e.character);
            }
        }

        // Plays an animation on every enemy character in the view
        public void PlayOnCharacters(string anim)
        {
            foreach (Enemy e in pool)
                if (e.active && e.character != null)
                    e.character.SetAnim(anim);
        }

        void Spawn()
        {
            // The most that can come together grows from Min to Max along the difficulty curve
            int min = Mathf.Max(1, minPerSpawn);
            int max = Mathf.Max(min, Mathf.RoundToInt(Mathf.Lerp(min, Mathf.Max(min, maxPerSpawn), Mathf.Clamp01(Progress))));
            int count = UnityEngine.Random.Range(min, max + 1);
            float width = (halfWidth - sideMargin) * 2;
            // Side by side, each one in its own part of the width
            float slot = width / count;
            int grabbableSlot = powerUpKinds.Count > 0 && UnityEngine.Random.value < grabbableChance
                ? UnityEngine.Random.Range(0, count + 1) : -1;
            for (int i = 0; i < count; i++) {
                float x = -halfWidth + sideMargin + slot * (i + UnityEngine.Random.Range(0.25f, 0.75f));
                if (i == grabbableSlot) {
                    Place(GetFree(PickPowerUp()), x, ShooterPatterns.PowerUp);
                    continue;
                }
                Source source = PickSource();
                Place(GetFree(source), x, ShooterPatterns.ForSlot(source.slot));
            }
            if (grabbableSlot == count)
                Place(GetFree(PickPowerUp()), UnityEngine.Random.Range(-halfWidth + sideMargin, halfWidth - sideMargin),
                    ShooterPatterns.PowerUp);
        }

        // One of the power-ups of the config, at random
        Source PickPowerUp()
        {
            string kind = powerUpKinds[UnityEngine.Random.Range(0, powerUpKinds.Count)];
            return new Source { objectId = PowerUps[kind], scale = ObjectsScale, powerUp = kind };
        }

        Source PickSource()
        {
            if (sources.Count == 0) return new Source { objectId = "", scale = 1 };
            return sources[UnityEngine.Random.Range(0, sources.Count)];
        }

        Enemy GetFree(Source source)
        {
            string key = source.Key;
            Enemy free = pool.Find(e => !e.active && e.key == key);
            if (free != null)
                return free;
            if (pool.Count >= maxPoolSize) {
                Enemy unused = pool.Find(e => !e.active);
                if (unused == null)
                    return null;
                pool.Remove(unused);
                UnityEngine.Object.Destroy(unused.transform.gameObject);
            }
            return Create(source);
        }

        Enemy Create(Source source)
        {
            CharacterManager character = null;
            Transform content;
            string name;
            if (source.characterId != null) {
                character = stage.SpawnCharacter(source.characterId, Vector3.zero);
                content = character.transform;
                name = "Enemy_character_" + source.characterId;
            } else if (!string.IsNullOrEmpty(source.objectId)) {
                content = stage.SpawnObject(source.objectId, Vector3.zero).transform;
                name = (source.grabbable ? "PowerUp_" + source.powerUp + "_" : "Enemy_object_") + source.objectId;
            } else {
                content = stage.CreatePlaceholder("Placeholder", placeholderColor, Vector3.zero, Vector3.one).transform;
                name = "Enemy_placeholder";
            }
            Transform pivot = BottomPivot.Wrap(content, name);
            SortingGroup sorting = DepthSortedGroup.AddTo(pivot.gameObject);
            sorting.sortingOrder = source.grabbable ? sortingOrder - 1 : sortingOrder;

            Enemy e = new Enemy {
                key = source.Key,
                transform = pivot,
                content = content,
                character = character,
                powerUp = source.powerUp,
                baseScale = scale * (character != null ? CharactersScale : source.scale)
            };
            SetActive(e, false);
            pool.Add(e);
            return e;
        }

        void Place(Enemy e, float x, string pattern)
        {
            if (e == null) return;
            e.baseX = x;
            e.time = 0;
            e.fallShift = 0;
            e.pathDistance = 0;
            e.done = false;
            // The first shot a while after it comes in
            e.fireTimer = NextFireTime() * 0.5f;
            e.life = Mathf.Max(1, Life);
            e.pattern = pattern;
            Vector3 pos = new Vector3(x, spawnY, 0);
            switch (pattern) {
                case ShooterPatterns.Side:
                    // From outside one of the sides, in the upper part of the view
                    e.side = UnityEngine.Random.value < 0.5f ? 1 : -1;
                    pos = new Vector3(-e.side * (halfWidth + margin),
                        halfWidth * UnityEngine.Random.Range(sideStartHeight.x, sideStartHeight.y), 0);
                    break;
                case ShooterPatterns.UTurn:
                    // Down by the side it appeared on (its X gives the size of the U)
                    e.side = x >= 0 ? 1 : -1;
                    pos = PathAt(e, 0);
                    break;
                case ShooterPatterns.Sweep:
                    // Down by the side it appeared on, to the height of the ship now (inside the view)
                    e.side = x >= 0 ? 1 : -1;
                    e.turnY = Mathf.Clamp(shipY, -halfWidth + sideMargin, halfWidth - sideMargin);
                    pos = PathAt(e, 0);
                    break;
                case ShooterPatterns.PowerUp:
                    pos = PathAt(e, 0);
                    break;
            }
            e.transform.localPosition = pos;
            // Side: already looking where it goes
            e.transform.localRotation = pattern == ShooterPatterns.Side
                ? Quaternion.Euler(0, 0, e.side * 90) : Quaternion.identity;
            e.transform.localScale = Vector3.one * e.baseScale;
            SetActive(e, true);
            Measure(e);
            if (e.character != null)
                e.character.SetAnim(string.IsNullOrEmpty(CharactersAnim)
                    ? Data.Instance.characterAnimsManager.defaultWalk.name : CharactersAnim);
        }

        static void SetActive(Enemy e, bool active)
        {
            e.active = active;
            if (!active)
                e.shape.Clear();
            e.transform.gameObject.SetActive(active);
        }
    }

    // Like BottomPivot, but leaves the center of what it draws on the pivot (the shooter moves in every direction)
    public static class CenterPivot
    {
        public static bool GetBounds(SpriteRenderer[] renderers, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            if (renderers == null) return false;
            foreach (SpriteRenderer sr in renderers) {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                if (!found) {
                    bounds = sr.bounds;
                    found = true;
                } else
                    bounds.Encapsulate(sr.bounds);
            }
            return found;
        }

        // False when nothing is drawn yet: call it again later
        public static bool Align(Transform pivot, Transform content, SpriteRenderer[] renderers, bool moveChildren)
        {
            if (!GetBounds(renderers, out Bounds bounds))
                return false;
            Vector3 local = pivot.InverseTransformPoint(bounds.center);
            local.z = 0;
            if (local.sqrMagnitude < 0.00000001f)
                return true;
            Vector3 worldDelta = pivot.TransformVector(-local);
            if (moveChildren && content.childCount > 0) {
                Vector3 localDelta = content.InverseTransformVector(worldDelta);
                foreach (Transform child in content)
                    child.localPosition += localDelta;
            } else {
                content.position += worldDelta;
            }
            return true;
        }
    }
}
