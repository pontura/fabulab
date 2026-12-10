using BoardItems.Characters;
using System;
using System.Collections.Generic;
using MiniGames.Runner;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Shooter
{
    // How the enemies move (ShooterDesign.enemyPattern)
    public static class ShooterPatterns
    {
        public const string Straight = "straight";
        public const string Zigzag = "zigzag";
        // They go towards the X of the ship while they come down
        public const string Dive = "dive";
        // Each enemy one of the others, at random
        public const string Mixed = "mixed";

        public static readonly string[] Values = { Mixed, Straight, Zigzag, Dive };
        public static readonly string[] Labels = { "Mezclados", "Rectos", "Zigzag", "En picada" };
    }

    // The enemies of the shooter: they come down from the top, from the same list as the obstacles of the runner
    // (characters or objects; empty: placeholders), and the grabbable. Loaded the first time they are needed and then
    // reused, like the obstacles of the runner. Each one is centered on its pivot: its position is its center
    [Serializable]
    public class ShooterEnemies
    {
        [Tooltip("Max enemies kept loaded (active + reusable)")]
        [SerializeField] int maxPoolSize = 24;
        [Tooltip("Scale of every enemy (the scale of each object and Characters Scale go on top of it)")]
        [SerializeField] float scale = 0.5f;
        [Tooltip("Enemies that come together (random between min and max), side by side")]
        [SerializeField] int minPerSpawn = 1;
        [SerializeField] int maxPerSpawn = 3;
        [Tooltip("Seconds before the first enemies")]
        [SerializeField] float firstSpawnDelay = 1.5f;
        [Tooltip("Distance from the sides of the view where no enemy appears")]
        [SerializeField] float sideMargin = 0.8f;
        [Tooltip("Extra distance outside the view to spawn and remove them")]
        [SerializeField] float margin = 1.5f;
        [Tooltip("Fraction of their size that counts as a hit (1 = the whole drawing)")]
        [SerializeField] float hitFactor = 0.7f;
        [SerializeField] Color placeholderColor = new Color(0.9f, 0.45f, 0.35f);
        [SerializeField] int sortingOrder = 10;

        [Header("Patterns")]
        [SerializeField] float zigzagAmplitude = 1.5f;
        [Tooltip("Zigzags per second")]
        [SerializeField] float zigzagFrequency = 0.6f;
        [Tooltip("How fast the ones in dive go towards the ship in X (world units per second)")]
        [SerializeField] float diveSideSpeed = 2f;

        [Header("Grabbable (the object to collect)")]
        [Tooltip("Chance of each spawn to bring one")]
        [Range(0, 1)]
        [SerializeField] float grabbableChance = 0.25f;
        [Tooltip("Its speed, relative to the speed of the enemies")]
        [SerializeField] float grabbableSpeedFactor = 0.7f;

        struct Source
        {
            public string characterId;
            public string objectId;
            public float scale;
            public bool grabbable;
            public string Key => grabbable ? "grabbable_" + objectId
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
            public bool grabbable;
            public bool centered; // characters: centered once (their animations move their parts)
            public SpriteRenderer[] renderers;
            public string pattern;
            public float baseX;
            public float time;
            public int life;
            // Measured every frame: where it is drawn
            public Vector3 center;
            public float radius;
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
        public string GrabbableId { get; set; }
        // Animation the characters play while they come (a state of their animator). Empty = walk
        public string CharactersAnim { get; set; }
        public string Pattern { get; set; } = ShooterPatterns.Mixed;
        public float Speed { get; set; } = 2.5f;
        public float SpawnInterval { get; set; } = 1.2f;
        public int Life { get; set; } = 1;

        // False: no more enemies (the ones in the view keep moving). Ex: at the end of the level
        public bool Spawning { get; set; } = true;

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
            foreach (ObstacleCharacter c in Characters) {
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.objectId))
                    sources.Add(new Source { objectId = c.objectId, scale = c.scale > 0 ? c.scale : ObjectsScale });
                else if (!string.IsNullOrEmpty(c.characterId))
                    sources.Add(new Source { characterId = c.characterId, scale = 1 });
            }
        }

        public void Clear()
        {
            pool.Clear(); // the stage destroys the GameObjects
        }

        // targetX: the X of the ship (the dive ones go towards it)
        public void Tick(float deltaTime, float targetX)
        {
            foreach (Enemy e in pool) {
                if (!e.active) continue;
                Move(e, deltaTime, targetX);
                Measure(e);
                if (e.transform.localPosition.y < despawnY)
                    SetActive(e, false);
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
            Vector3 pos = e.transform.localPosition;
            float speed = e.grabbable ? Speed * grabbableSpeedFactor : Speed;
            pos.y -= speed * deltaTime;
            switch (e.grabbable ? ShooterPatterns.Straight : e.pattern) {
                case ShooterPatterns.Zigzag:
                    pos.x = e.baseX + zigzagAmplitude * Mathf.Sin(e.time * zigzagFrequency * Mathf.PI * 2);
                    break;
                case ShooterPatterns.Dive:
                    pos.x = Mathf.MoveTowards(pos.x, targetX, diveSideSpeed * deltaTime);
                    break;
            }
            pos.x = Mathf.Clamp(pos.x, -halfWidth + sideMargin, halfWidth - sideMargin);
            e.transform.localPosition = pos;
        }

        // Centers it on its pivot (objects every frame: their items load later) and measures where it is drawn
        void Measure(Enemy e)
        {
            bool isObject = e.character == null;
            if (isObject || e.renderers == null || e.renderers.Length == 0)
                e.renderers = BottomPivot.GetRenderers(e.content, itemsOnly: isObject);
            if (!e.centered || isObject)
                e.centered = CenterPivot.Align(e.transform, e.content, e.renderers, moveChildren: isObject) && !isObject;
            if (CenterPivot.GetBounds(e.renderers, out Bounds bounds)) {
                e.center = bounds.center;
                e.radius = Mathf.Min(bounds.extents.x, bounds.extents.y) * hitFactor;
            } else {
                e.center = e.transform.position;
                e.radius = 0.3f * e.baseScale;
            }
        }

        // A shot at that world position, with that radius: the first enemy it touches takes it (true). onDestroyed:
        // the center of the enemy and its character (null: an object), when it had no life left
        public bool Shoot(Vector3 position, float radius, Action<Vector3, CharacterManager> onDestroyed)
        {
            foreach (Enemy e in pool) {
                if (!e.active || e.grabbable || !Touches(e, position, radius)) continue;
                e.life--;
                if (e.life <= 0) {
                    SetActive(e, false);
                    onDestroyed(e.center, e.character);
                }
                return true;
            }
            return false;
        }

        // An enemy touches the ship (it is destroyed). character: the one touched (null: an object)
        public bool HitsShip(Vector3 position, float radius, out Vector3 center, out CharacterManager character)
        {
            foreach (Enemy e in pool) {
                if (!e.active || e.grabbable || !Touches(e, position, radius)) continue;
                center = e.center;
                character = e.character;
                SetActive(e, false);
                return true;
            }
            center = default;
            character = null;
            return false;
        }

        // Collects the grabbables the ship touches now. onCollected: the center of each one
        public void Collect(Vector3 position, float radius, Action<Vector3> onCollected)
        {
            foreach (Enemy e in pool) {
                if (!e.active || !e.grabbable || !Touches(e, position, radius)) continue;
                SetActive(e, false);
                onCollected(e.center);
            }
        }

        // Plays an animation on every enemy character in the view
        public void PlayOnCharacters(string anim)
        {
            foreach (Enemy e in pool)
                if (e.active && e.character != null)
                    e.character.SetAnim(anim);
        }

        static bool Touches(Enemy e, Vector3 position, float radius)
        {
            Vector2 d = (Vector2)(e.center - position);
            float r = e.radius + radius;
            return d.sqrMagnitude < r * r;
        }

        void Spawn()
        {
            int count = UnityEngine.Random.Range(Mathf.Max(1, minPerSpawn), Mathf.Max(1, maxPerSpawn) + 1);
            float width = (halfWidth - sideMargin) * 2;
            // Side by side, each one in its own part of the width
            float slot = width / count;
            int grabbableSlot = !string.IsNullOrEmpty(GrabbableId) && UnityEngine.Random.value < grabbableChance
                ? UnityEngine.Random.Range(0, count + 1) : -1;
            for (int i = 0; i < count; i++) {
                float x = -halfWidth + sideMargin + slot * (i + UnityEngine.Random.Range(0.25f, 0.75f));
                if (i == grabbableSlot) {
                    Place(GetFree(new Source { objectId = GrabbableId, scale = ObjectsScale, grabbable = true }), x);
                    continue;
                }
                Place(GetFree(PickSource()), x);
            }
            if (grabbableSlot == count)
                Place(GetFree(new Source { objectId = GrabbableId, scale = ObjectsScale, grabbable = true }),
                    UnityEngine.Random.Range(-halfWidth + sideMargin, halfWidth - sideMargin));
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
                name = (source.grabbable ? "Grabbable_" : "Enemy_object_") + source.objectId;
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
                grabbable = source.grabbable,
                baseScale = scale * (character != null ? CharactersScale : source.scale)
            };
            SetActive(e, false);
            pool.Add(e);
            return e;
        }

        void Place(Enemy e, float x)
        {
            if (e == null) return;
            e.baseX = x;
            e.time = 0;
            e.life = Mathf.Max(1, Life);
            e.pattern = Pattern == ShooterPatterns.Mixed || string.IsNullOrEmpty(Pattern)
                ? ShooterPatterns.Values[UnityEngine.Random.Range(1, ShooterPatterns.Values.Length)] : Pattern;
            e.transform.localPosition = new Vector3(x, spawnY, 0);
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
