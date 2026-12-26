using BoardItems.Characters;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Runner
{
    // An obstacle: a character, or an object (objectId set). Both come with the game, and may also move on their own
    // (RunnerObstacles.CharactersDirection / ObjectsDirection)
    [Serializable]
    public class ObstacleCharacter
    {
        public string characterId;
        public string objectId;
        [Tooltip("Objects only: its own scale. 0 = Objects Scale (the general one). The characters use Characters Scale")]
        public float scale;
    }

    // Where the obstacles move on their own (RunnerDesign.charactersDirection / objectsDirection)
    public static class RunnerDirections
    {
        public const string Left = "left";
        public const string Right = "right";
        public const string Both = "both";
        public const string Still = "still";

        public static readonly string[] Values = { Left, Right, Both, Still };
        public static readonly string[] Labels = { "Hacia la izquierda", "Hacia la derecha", "Ambas (al azar)", "Quietos" };

        // A saved value, or the default when it is empty or unknown
        public static string Resolve(string value, string defaultValue) =>
            Array.IndexOf(Values, value) >= 0 ? value : defaultValue;

        // -1: left, 1: right, 0: still. Both: one of the two at random
        public static int Pick(string direction)
        {
            switch (direction) {
                case Left: return -1;
                case Right: return 1;
                case Both: return UnityEngine.Random.value < 0.5f ? -1 : 1;
                default: return 0;
            }
        }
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
        [Header("How many come in a screen of distance, about (the defaults: each minigame sets its own, RunnerDesign)")]
        [Tooltip("Objects as obstacles: x = min, y = max. Each time one comes, how many per screen is random between " +
                 "the min and a top that goes from the min (at the start) to the max (after Ramp Seconds)")]
        [SerializeField] Vector2 objectsPerScreen = new Vector2(1, 3);
        [Tooltip("Characters as obstacles, the same way")]
        [SerializeField] Vector2 charactersPerScreen = new Vector2(0.5f, 2);
        [Tooltip("Grabbables, the same way")]
        [SerializeField] Vector2 grabbablesPerScreen = new Vector2(2, 4);
        [Tooltip("Seconds until the top reaches the max (0: the max from the start)")]
        [SerializeField] float rampSeconds = 60;
        [Tooltip("An obstacle makes its lane busy this far around where the new ones come in: one lane is always left " +
                 "free there, so they never make a wall")]
        [SerializeField] float freeLaneWindow = 3;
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
        [Tooltip("Distance traveled before the first one")]
        [SerializeField] float firstGrabbableDistance = 1.5f;
        [Tooltip("A grabbable is not placed in a lane with an obstacle closer than this (on X)")]
        [SerializeField] float grabbableClearance = 1.5f;

        [Header("Power-up (collected like a grabbable: the player can't be hit for a while)")]
        [Tooltip("Distance traveled before the first one")]
        [SerializeField] float firstPowerUpDistance = 25;
        [Tooltip("Distance traveled between power-ups (random between min and max)")]
        [SerializeField] float powerUpMinSpacing = 40;
        [SerializeField] float powerUpMaxSpacing = 70;

        // What an obstacle shows: a character, an object (with its scale), or a placeholder (both empty).
        // grabbable: collected instead of hit; powerUp: a grabbable that is the power-up
        struct Source
        {
            public string characterId;
            public string objectId;
            public float scale;
            public bool grabbable;
            public bool powerUp;
            public string Key => powerUp ? "powerup_" + objectId : grabbable ? "grabbable_" + objectId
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
            public int direction; // where it moves on its own: -1 left, 1 right, 0 still (Place)
            public bool active;
            public bool pivotReady;
            public SpriteRenderer[] renderers; // the ones measured to put it on the floor (objects: its items)
            public bool dashed; // a dash already went through it (since it was placed)
            public bool grabbable; // collected instead of hit
            public bool powerUp;   // a grabbable that is the power-up
            public readonly HitShape shape = new HitShape(); // its pieces, measured every frame
            public SpriteRenderer[] pieces; // what it is made of (objects: its items; characters: all their sprites)
            public RunnerShadow shadow; // null: the shadows are off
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

        // Animation the characters play while they come (a state of their animator). Empty = walk (idle when still)
        public string CharactersAnim { get; set; }

        // Where the characters and the objects move on their own (RunnerDirections)
        public string CharactersDirection { get; set; } = RunnerDirections.Left;
        public string ObjectsDirection { get; set; } = RunnerDirections.Still;

        public string GrabbableId {
            get => grabbableId;
            set => grabbableId = value;
        }

        // Id of the object of the power-up. Empty = none
        public string PowerUpId { get; set; }

        // How many per screen of distance (x = min, y = max) of the objects, the characters and the grabbables, and
        // the seconds until the top of the random reaches the max (see the fields)
        public Vector2 ObjectsPerScreen { get => objectsPerScreen; set => objectsPerScreen = PerScreen(value); }
        public Vector2 CharactersPerScreen { get => charactersPerScreen; set => charactersPerScreen = PerScreen(value); }
        public Vector2 GrabbablesPerScreen { get => grabbablesPerScreen; set => grabbablesPerScreen = PerScreen(value); }
        public float RampSeconds { get => rampSeconds; set => rampSeconds = Mathf.Max(0, value); }

        // 0..1: how far the game is towards the max (the game sets it from the time played and RampSeconds)
        public float Difficulty { get; set; }

        static Vector2 PerScreen(Vector2 v) {
            float min = Mathf.Max(0, v.x);
            return new Vector2(min, Mathf.Max(min, v.y));
        }

        readonly List<Obstacle> pool = new List<Obstacle>();
        readonly List<int> laneOrder = new List<int>();
        // What comes as an obstacle: objects (or the placeholder, without any) and characters, each with its own count
        readonly List<Source> objectSources = new List<Source>();
        readonly List<Source> characterSources = new List<Source>();
        MiniGameStage stage;
        RunnerLanes lanes;
        RunnerShadowStyle shadowStyle;
        float distanceToNextObject;
        float distanceToNextCharacter;
        float distanceToNextGrabbable;
        float distanceToNextPowerUp;
        float spawnX;
        float despawnX;

        // False: no more waves (the ones already in the view keep moving). Ex: at the end of the level
        public bool Spawning { get; set; } = true;

        // shadowStyle: the shadow under each one (null: none)
        public void Init(MiniGameStage stage, RunnerLanes lanes, List<string> userObjectIds, RunnerShadowStyle shadowStyle)
        {
            this.stage = stage;
            this.shadowStyle = shadowStyle;
            Spawning = true;
            this.lanes = lanes;
            pool.Clear();
            spawnX = stage.CameraSize + margin;
            despawnX = -spawnX;
            distanceToNextObject = firstWaveDistance;
            distanceToNextCharacter = firstWaveDistance;
            distanceToNextGrabbable = firstGrabbableDistance;
            distanceToNextPowerUp = firstPowerUpDistance;
            Difficulty = 0;

            objectSources.Clear();
            characterSources.Clear();
            foreach (ObstacleCharacter c in characters) {
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.objectId))
                    objectSources.Add(new Source { objectId = c.objectId, scale = c.scale > 0 ? c.scale : objectsScale });
                else if (!string.IsNullOrEmpty(c.characterId))
                    characterSources.Add(new Source { characterId = c.characterId, scale = 1 });
            }
            if (objectSources.Count == 0 && characterSources.Count == 0) {
                if (userObjectIds != null)
                    foreach (string id in userObjectIds)
                        objectSources.Add(new Source { objectId = id, scale = objectsScale });
                // Nothing at all: placeholders
                if (objectSources.Count == 0)
                    objectSources.Add(new Source { objectId = "", scale = 1 });
            }
        }

        // About a screen of distance: what the view shows
        float ScreenDistance => stage != null ? stage.CameraSize * 2 : 10;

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

        // distance: what the game moved. characterDistance / objectDistance: what the characters / objects moved on
        // their own, each one to its side (Obstacle.direction)
        public void Tick(float distance, float characterDistance = 0, float objectDistance = 0)
        {
            // The ones that go right faster than the game never come in: removed once far from the view
            float farRight = spawnX + lanes.Count * laneOffsetX + margin;
            foreach (Obstacle o in pool) {
                if (!o.active) continue;
                if (!o.pivotReady)
                    SetPivotAtBottom(o);
                Vector3 pos = o.transform.localPosition;
                pos.x += o.direction * (o.character != null ? characterDistance : objectDistance) - distance;
                o.transform.localPosition = pos;
                if (pos.x < despawnX || pos.x > farRight)
                    SetActive(o, false);
                else {
                    MeasurePieces(o);
                    o.shadow?.Place(o.transform, o.pieces, lanes.GetScale(o.lane), lanes.GetSortingOrder(o.lane));
                }
            }

            if (!Spawning)
                return;
            if (objectSources.Count > 0)
                TickSpawn(ref distanceToNextObject, distance, objectsPerScreen, () => SpawnObstacle(objectSources));
            if (characterSources.Count > 0)
                TickSpawn(ref distanceToNextCharacter, distance, charactersPerScreen, () => SpawnObstacle(characterSources));
            if (!string.IsNullOrEmpty(grabbableId))
                TickSpawn(ref distanceToNextGrabbable, distance, grabbablesPerScreen,
                    () => SpawnCollectable(new Source { objectId = grabbableId, scale = objectsScale, grabbable = true }));

            // The power-up, much less often
            if (!string.IsNullOrEmpty(PowerUpId)) {
                distanceToNextPowerUp -= distance;
                if (distanceToNextPowerUp <= 0) {
                    SpawnCollectable(new Source { objectId = PowerUpId, scale = objectsScale, grabbable = true, powerUp = true });
                    distanceToNextPowerUp = UnityEngine.Random.Range(powerUpMinSpacing, Mathf.Max(powerUpMinSpacing, powerUpMaxSpacing));
                }
            }
        }

        // One of a kind comes when its distance is over. How many per screen is random between the min and a top that
        // grows with the difficulty from the min to the max: the distance to the next one is a screen divided by it.
        // spawn: false when there was no room now (it tries again soon)
        void TickSpawn(ref float toNext, float distance, Vector2 perScreen, Func<bool> spawn)
        {
            toNext -= distance;
            if (toNext > 0)
                return;
            float top = Mathf.Lerp(perScreen.x, perScreen.y, Mathf.Clamp01(Difficulty));
            float count = UnityEngine.Random.Range(perScreen.x, Mathf.Max(perScreen.x, top));
            if (count < 0.05f) {
                toNext = ScreenDistance; // none for now: asked again in a screen
                return;
            }
            if (!spawn()) {
                toNext = 0.5f;
                return;
            }
            toNext = ScreenDistance / count;
        }

        // An obstacle of these in a random lane that is not busy where the new ones come in, always leaving one lane
        // free there. False: no room now
        bool SpawnObstacle(List<Source> from)
        {
            ShuffleLanes();
            int free = 0;
            foreach (int lane in laneOrder)
                if (!IsLaneBusy(lane)) free++;
            if (free < 2)
                return false;
            foreach (int lane in laneOrder) {
                if (IsLaneBusy(lane)) continue;
                RemoveGrabbablesNearSpawn(lane); // never one stuck to an obstacle
                Obstacle o = GetFree(from[UnityEngine.Random.Range(0, from.Count)]);
                if (o == null) return false;
                Place(o, lane);
                return true;
            }
            return false;
        }

        // An obstacle (not a grabbable) in that lane near where the new ones come in
        bool IsLaneBusy(int lane)
        {
            float x = spawnX + lane * laneOffsetX;
            foreach (Obstacle o in pool)
                if (o.active && !o.grabbable && o.lane == lane && Mathf.Abs(o.transform.localPosition.x - x) < freeLaneWindow)
                    return true;
            return false;
        }

        void ShuffleLanes()
        {
            laneOrder.Clear();
            for (int i = 0; i < lanes.Count; i++)
                laneOrder.Add(i);
            for (int i = laneOrder.Count - 1; i > 0; i--) {
                int j = UnityEngine.Random.Range(0, i + 1);
                (laneOrder[i], laneOrder[j]) = (laneOrder[j], laneOrder[i]);
            }
        }

        // A grabbable or the power-up in a random lane without anything near where it appears (none if all of them
        // have something: false)
        bool SpawnCollectable(Source source)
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
                Obstacle g = GetFree(source);
                if (g == null) return false;
                Place(g, lane);
                return true;
            }
            return false;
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

        // Collects the grabbables (and power-ups) the player touches now (in that lane): they disappear.
        // onCollected: the world position of each one (the center of what it shows), before it disappears, and
        // whether it was the power-up
        public void Collect(int lane, HitShape player, Action<Vector3, bool> onCollected)
        {
            foreach (Obstacle o in pool) {
                if (!o.grabbable || !IsTouching(o, lane, player)) continue;
                Rect box = o.shape.Bounds;
                Vector3 center = o.shape.IsEmpty ? o.transform.position
                    : new Vector3(box.center.x, box.center.y, o.transform.position.z);
                SetActive(o, false);
                onCollected(center, o.powerUp);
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
                unused.shadow?.Destroy();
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
                name = (source.powerUp ? "PowerUp_" : source.grabbable ? "Grabbable_" : "Obstacle_object_") + source.objectId;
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
                powerUp = source.powerUp,
                sorting = sorting,
                shadow = shadowStyle?.Create(stage, name + "_shadow"),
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
            // Its own way, picked again every time it comes (Both: at random). The grabbables never move on their own
            o.direction = o.grabbable ? 0
                : RunnerDirections.Pick(o.character != null ? CharactersDirection : ObjectsDirection);
            float s = o.baseScale * lanes.GetScale(lane);
            // Looking where it goes. Characters: towards the player (charactersFaceLeft) unless they go right.
            // Objects: drawn looking right, so mirrored when they go left (as drawn when still or going right)
            bool flip = o.character != null ? (o.direction > 0 ? !charactersFaceLeft : charactersFaceLeft)
                : o.direction < 0;
            o.transform.localScale = new Vector3(flip ? -s : s, s, s);
            o.sorting.sortingOrder = lanes.GetSortingOrder(lane) - 1; // behind the player of the same lane
            SetActive(o, true);
            // Activating a GameObject restarts its animator: its animation is played every time
            if (o.character != null)
                o.character.SetAnim(!string.IsNullOrEmpty(CharactersAnim) ? CharactersAnim
                    : o.direction == 0 ? Data.Instance.characterAnimsManager.defaultIdle.name
                    : Data.Instance.characterAnimsManager.defaultWalk.name);
        }

        static void SetActive(Obstacle o, bool active)
        {
            o.active = active;
            if (!active)
                o.shape.Clear();
            o.transform.gameObject.SetActive(active);
            o.shadow?.SetActive(active);
        }
    }
}
