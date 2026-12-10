using BoardItems.Characters;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // An obstacle: a character (it always walks towards the player), or an object (objectId set, it only moves with
    // the game)
    [Serializable]
    public class ObstacleCharacter
    {
        public string characterId;
        public string objectId;
        [Tooltip("Objects only: its own scale. 0 = Objects Scale (the general one). The characters use Characters Scale")]
        public float scale;
    }

    // Spawns obstacles in waves on random lanes and moves them towards the character (the characters also walk
    // towards it, faster than the objects).
    // Each obstacle is a random entry of the characters list. If the list is empty, the objects
    // of the user are used. Obstacles are loaded the first time they are needed and then reused;
    // the pool has a max size so it doesn't grow with long lists
    [Serializable]
    public class RunnerObstacles
    {
        [Tooltip("Characters used as obstacles. Empty = the objects of the user")]
        [SerializeField] List<ObstacleCharacter> characters = new List<ObstacleCharacter>();
        [Tooltip("The characters look towards the player")]
        [SerializeField] bool charactersFaceLeft = true;

        [Tooltip("Max obstacles kept loaded (active + reusable)")]
        [SerializeField] int maxPoolSize = 32;
        [Tooltip("Scale of every obstacle (the scale of each object and Characters Scale go on top of it)")]
        [SerializeField] float scale = 1;
        [Tooltip("Scale of the characters (1 = the default size)")]
        [SerializeField] float charactersScale = 1;
        [Tooltip("General scale of the objects (and of the grabbable): the ones without a scale of their own use it")]
        [SerializeField] float objectsScale = 1;
        [Tooltip("Vertical offset relative to the lane Y")]
        [SerializeField] float offsetY = 0;
        [Tooltip("Horizontal offset per lane: lane 0 (bottom) = 0, and it grows towards the top lanes, " +
                 "so obstacles of the same wave never share the same X")]
        [SerializeField] float laneOffsetX = 0.6f;
        [Tooltip("Distance traveled between waves (random between min and max)")]
        [SerializeField] float minSpacing = 4;
        [SerializeField] float maxSpacing = 7;
        [Tooltip("Max obstacles at the same time in one wave. There is always at least one free lane")]
        [SerializeField] int maxPerWave = 2;
        [SerializeField] float firstWaveDistance = 3;
        [Tooltip("Extra distance outside the view to spawn and remove obstacles")]
        [SerializeField] float margin = 2;
        [Tooltip("Part of each of their pieces that counts as a hit (1 = the whole piece; less forgives the edges)")]
        [SerializeField] float pieceHitFactor = 0.85f;
        [Tooltip("Shown when there are no characters nor objects")]
        [SerializeField] Color placeholderColor = new Color(0.9f, 0.45f, 0.35f);

        [Header("Grabbable (the object to collect)")]
        [Tooltip("Id of the object to collect. Empty = none")]
        [SerializeField] string grabbableId;
        [Tooltip("Chance of a wave to bring one, in one of its free lanes")]
        [Range(0, 1)]
        [SerializeField] float grabbableChance = 1;
        [Tooltip("Besides the waves: distance traveled between grabbables (random between min and max)")]
        [SerializeField] float grabbableMinSpacing = 1.5f;
        [SerializeField] float grabbableMaxSpacing = 3;
        [Tooltip("A grabbable is not placed in a lane with an obstacle closer than this (on X)")]
        [SerializeField] float grabbableClearance = 1.5f;

        // What an obstacle shows: a character, an object (with its scale), or a placeholder (both empty)
        struct Source
        {
            public string characterId;
            public string objectId;
            public float scale;
            public bool grabbable;
            public string Key => grabbable ? "grabbable_" + objectId
                : characterId != null ? "character_" + characterId : "object_" + objectId + "_" + scale;
        }

        class Obstacle
        {
            public string key;
            public Transform transform; // pivot: at the bottom of the obstacle
            public Transform content;   // the loaded character/object, moved so its lowest point is on the pivot
            public CharacterManager character; // null when it is an object
            public SortingGroup sorting;
            public float baseScale;
            public int lane;
            public bool active;
            public bool pivotReady;
            public SpriteRenderer[] renderers; // the ones measured to put it on the floor (objects: its items)
            public bool dashed; // a dash already went through it (since it was placed)
            public bool grabbable; // collected instead of hit
            public readonly HitShape shape = new HitShape(); // its pieces, measured every frame
            public SpriteRenderer[] pieces; // what it is made of (objects: its items; characters: all their sprites)
        }

        public List<ObstacleCharacter> Characters {
            get => characters;
            set => characters = value ?? new List<ObstacleCharacter>();
        }

        // Scale of every obstacle, before its own (the main object uses it too, so both look the same size)
        public float Scale => scale;

        public float CharactersScale {
            get => charactersScale;
            set => charactersScale = value > 0 ? value : 1;
        }

        public float ObjectsScale {
            get => objectsScale;
            set => objectsScale = value > 0 ? value : 1;
        }

        // Animation the characters play while they come (a state of their animator). Empty = walk
        public string CharactersAnim { get; set; }

        public string GrabbableId {
            get => grabbableId;
            set => grabbableId = value;
        }

        readonly List<Obstacle> pool = new List<Obstacle>();
        readonly List<int> laneOrder = new List<int>();
        readonly List<Source> sources = new List<Source>();
        MiniGameStage stage;
        RunnerLanes lanes;
        float distanceToNextWave;
        float distanceToNextGrabbable;
        float spawnX;
        float despawnX;

        // False: no more waves (the ones already in the view keep moving). Ex: at the end of the level
        public bool Spawning { get; set; } = true;

        public void Init(MiniGameStage stage, RunnerLanes lanes, List<string> userObjectIds)
        {
            this.stage = stage;
            Spawning = true;
            this.lanes = lanes;
            pool.Clear();
            spawnX = stage.CameraSize + margin;
            despawnX = -spawnX;
            distanceToNextWave = firstWaveDistance;
            distanceToNextGrabbable = grabbableMinSpacing;

            sources.Clear();
            foreach (ObstacleCharacter c in characters) {
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.objectId))
                    sources.Add(new Source { objectId = c.objectId, scale = c.scale > 0 ? c.scale : objectsScale });
                else if (!string.IsNullOrEmpty(c.characterId))
                    sources.Add(new Source { characterId = c.characterId, scale = 1 });
            }
            if (sources.Count == 0 && userObjectIds != null) {
                foreach (string id in userObjectIds)
                    sources.Add(new Source { objectId = id, scale = objectsScale });
            }
        }

        // Plays an animation on every character in the lanes now, except one (null: none excepted)
        public void PlayOnCharacters(string anim, CharacterManager except)
        {
            foreach (Obstacle o in pool)
                if (o.active && o.character != null && o.character != except)
                    o.character.SetAnim(anim);
        }

        public void Clear()
        {
            pool.Clear(); // the stage destroys the GameObjects
        }

        // distance: what the game moved. characterDistance: what the characters walked on their own, towards the player
        public void Tick(float distance, float characterDistance = 0)
        {
            foreach (Obstacle o in pool) {
                if (!o.active) continue;
                if (!o.pivotReady)
                    SetPivotAtBottom(o);
                Vector3 pos = o.transform.localPosition;
                pos.x -= distance + (o.character != null ? characterDistance : 0);
                o.transform.localPosition = pos;
                if (pos.x < despawnX)
                    SetActive(o, false);
                else
                    MeasurePieces(o);
            }

            if (!Spawning)
                return;
            distanceToNextWave -= distance;
            if (distanceToNextWave <= 0) {
                SpawnWave();
                distanceToNextWave = UnityEngine.Random.Range(minSpacing, maxSpacing);
            }

            // Grabbables also between the waves
            if (!string.IsNullOrEmpty(grabbableId)) {
                distanceToNextGrabbable -= distance;
                if (distanceToNextGrabbable <= 0) {
                    SpawnGrabbable();
                    distanceToNextGrabbable = UnityEngine.Random.Range(grabbableMinSpacing, Mathf.Max(grabbableMinSpacing, grabbableMaxSpacing));
                }
            }
        }

        // A grabbable in a random lane without an obstacle near where it appears (none if all of them have one)
        void SpawnGrabbable()
        {
            laneOrder.Clear();
            for (int i = 0; i < lanes.Count; i++)
                laneOrder.Add(i);
            for (int i = laneOrder.Count - 1; i > 0; i--) {
                int j = UnityEngine.Random.Range(0, i + 1);
                (laneOrder[i], laneOrder[j]) = (laneOrder[j], laneOrder[i]);
            }
            foreach (int lane in laneOrder) {
                if (!IsLaneClear(lane)) continue;
                Obstacle g = GetFree(new Source { objectId = grabbableId, scale = objectsScale, grabbable = true });
                if (g != null)
                    Place(g, lane);
                return;
            }
        }

        void RemoveGrabbablesNearSpawn(int lane)
        {
            float x = spawnX + lane * laneOffsetX;
            foreach (Obstacle o in pool)
                if (o.grabbable && o.active && o.lane == lane && Mathf.Abs(o.transform.localPosition.x - x) < grabbableClearance)
                    SetActive(o, false);
        }

        // Nothing (obstacle or grabbable) in that lane near the place where the new ones appear
        bool IsLaneClear(int lane)
        {
            float x = spawnX + lane * laneOffsetX;
            foreach (Obstacle o in pool)
                if (o.active && o.lane == lane && Mathf.Abs(o.transform.localPosition.x - x) < grabbableClearance)
                    return false;
            return true;
        }

        // True if a piece of an obstacle in that lane touches a piece of the player.
        // ignoreCharacters: only the objects hit (ex: during a dash the player goes through the characters).
        // hitCharacter: the character hit (null when it is an object)
        public bool Hits(int lane, HitShape player, bool ignoreCharacters, out CharacterManager hitCharacter)
        {
            hitCharacter = null;
            foreach (Obstacle o in pool) {
                if (o.grabbable || (ignoreCharacters && o.character != null)) continue;
                if (IsTouching(o, lane, player)) {
                    hitCharacter = o.character;
                    return true;
                }
            }
            return false;
        }

        // The characters a dash goes through now (in that lane, touching the player), each one once
        public void Dash(int lane, HitShape player, Action<CharacterManager> onDashed)
        {
            foreach (Obstacle o in pool) {
                if (o.character == null || o.dashed || !IsTouching(o, lane, player)) continue;
                o.dashed = true;
                onDashed(o.character);
            }
        }

        // Collects the grabbables the player touches now (in that lane): they disappear.
        // onCollected: the world position of each one (the center of what it shows), before it disappears
        public void Collect(int lane, HitShape player, Action<Vector3> onCollected)
        {
            foreach (Obstacle o in pool) {
                if (!o.grabbable || !IsTouching(o, lane, player)) continue;
                Rect box = o.shape.Bounds;
                Vector3 center = o.shape.IsEmpty ? o.transform.position
                    : new Vector3(box.center.x, box.center.y, o.transform.position.z);
                SetActive(o, false);
                onCollected(center);
            }
        }

        // The lanes are the depth: only the ones of the same lane can touch, piece against piece
        static bool IsTouching(Obstacle o, int lane, HitShape player)
        {
            return o.active && o.lane == lane && o.shape.Overlaps(player);
        }

        // Its pieces where they are drawn now. Objects: their items (looked for every frame: the ones of other users
        // load later); characters: all their sprites, looked for once
        void MeasurePieces(Obstacle o)
        {
            bool isObject = o.character == null;
            if (isObject || o.pieces == null || o.pieces.Length == 0)
                o.pieces = isObject && o.renderers != null && o.renderers.Length > 0
                    ? o.renderers : BottomPivot.GetRenderers(o.content, itemsOnly: isObject);
            o.shape.Measure(o.pieces, pieceHitFactor);
        }

        void SpawnWave()
        {
            int max = Mathf.Clamp(maxPerWave, 1, lanes.Count - 1);
            int count = UnityEngine.Random.Range(1, max + 1);

            // Random distinct lanes
            laneOrder.Clear();
            for (int i = 0; i < lanes.Count; i++)
                laneOrder.Add(i);
            for (int i = laneOrder.Count - 1; i > 0; i--) {
                int j = UnityEngine.Random.Range(0, i + 1);
                (laneOrder[i], laneOrder[j]) = (laneOrder[j], laneOrder[i]);
            }

            for (int i = 0; i < count; i++) {
                RemoveGrabbablesNearSpawn(laneOrder[i]); // never one stuck to an obstacle
                Obstacle o = GetFree(PickSource());
                if (o == null) return;
                Place(o, laneOrder[i]);
            }

            // Sometimes the grabbable, in one of the free lanes of the wave (there is always at least one)
            if (!string.IsNullOrEmpty(grabbableId) && count < laneOrder.Count && UnityEngine.Random.value < grabbableChance) {
                Obstacle g = GetFree(new Source { objectId = grabbableId, scale = objectsScale, grabbable = true });
                if (g != null)
                    Place(g, laneOrder[UnityEngine.Random.Range(count, laneOrder.Count)]);
            }
        }

        Source PickSource()
        {
            if (sources.Count == 0) return new Source { objectId = "", scale = 1 };
            return sources[UnityEngine.Random.Range(0, sources.Count)];
        }

        // Reuses an inactive obstacle of that source, or loads a new one.
        // When the pool is full, an inactive obstacle of another source is removed to make room
        Obstacle GetFree(Source source)
        {
            string key = source.Key;
            Obstacle free = pool.Find(o => !o.active && o.key == key);
            if (free != null)
                return free;

            if (pool.Count >= maxPoolSize) {
                Obstacle unused = pool.Find(o => !o.active);
                if (unused == null)
                    return null;
                pool.Remove(unused);
                UnityEngine.Object.Destroy(unused.transform.gameObject);
            }
            return Create(source);
        }

        Obstacle Create(Source source)
        {
            CharacterManager character = null;
            Transform content;
            string name;
            if (source.characterId != null) {
                character = stage.SpawnCharacter(source.characterId, Vector3.zero);
                content = character.transform;
                name = "Obstacle_character_" + source.characterId;
            } else if (!string.IsNullOrEmpty(source.objectId)) {
                content = stage.SpawnObject(source.objectId, Vector3.zero).transform;
                name = (source.grabbable ? "Grabbable_" : "Obstacle_object_") + source.objectId;
            } else {
                content = stage.CreatePlaceholder("Placeholder", placeholderColor, Vector3.zero, Vector3.one).transform;
                name = "Obstacle_placeholder";
            }

            // Parent used as pivot: placing it on the lane Y leaves the obstacle standing on the lane
            Transform pivot = BottomPivot.Wrap(content, name);
            SortingGroup sorting = DepthSortedGroup.AddTo(pivot.gameObject);

            Obstacle o = new Obstacle {
                key = source.Key,
                transform = pivot,
                content = content,
                character = character,
                grabbable = source.grabbable,
                sorting = sorting,
                baseScale = scale * (character != null ? charactersScale : source.scale)
            };
            SetActive(o, false);
            pool.Add(o);
            return o;
        }

        // Puts its lowest point on the floor of the lane. The characters once, on their first active frame (their
        // walk moves the feet). The objects every frame, against the lowest point of their items: they always
        // stand on the floor, whatever pose, size or loading their items have
        static void SetPivotAtBottom(Obstacle o)
        {
            bool isObject = o.character == null;
            // Objects look for their items every frame: the ones of other users load later, and until then only
            // the container would be found (measuring it would leave the items centered on the floor)
            if (isObject || o.renderers == null || o.renderers.Length == 0)
                o.renderers = BottomPivot.GetRenderers(o.content, itemsOnly: isObject);
            // Objects: their pieces move, so the origin of the object itself is at its base
            bool aligned = BottomPivot.Align(o.transform, o.content, o.renderers, moveChildren: isObject);
            if (!aligned)
                o.renderers = null; // nothing drawn yet: looked for again next frame
            o.pivotReady = aligned && !isObject;
        }

        void Place(Obstacle o, int lane)
        {
            o.lane = lane;
            o.dashed = false;
            o.transform.localPosition = new Vector3(spawnX + lane * laneOffsetX, lanes.GetY(lane) + offsetY, 0);
            float s = o.baseScale * lanes.GetScale(lane);
            bool flip = o.character != null && charactersFaceLeft;
            o.transform.localScale = new Vector3(flip ? -s : s, s, s);
            o.sorting.sortingOrder = lanes.GetSortingOrder(lane) - 1; // behind the player of the same lane
            SetActive(o, true);
            // Activating a GameObject restarts its animator: its animation is played every time
            if (o.character != null)
                o.character.SetAnim(string.IsNullOrEmpty(CharactersAnim)
                    ? Data.Instance.characterAnimsManager.defaultWalk.name : CharactersAnim);
        }

        static void SetActive(Obstacle o, bool active)
        {
            o.active = active;
            if (!active)
                o.shape.Clear();
            o.transform.gameObject.SetActive(active);
        }
    }
}
