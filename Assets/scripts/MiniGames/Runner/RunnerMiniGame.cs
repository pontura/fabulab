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
        [SerializeField] RunnerBackground background = new RunnerBackground();
        [SerializeField] RunnerParallax parallax = new RunnerParallax();
        [SerializeField] float characterX = -2;
        [SerializeField] int startLane = 1;
        [SerializeField] float laneChangeDuration = 0.18f;

        [Header("Speed (world units per second)")]
        [SerializeField] float startSpeed = 6;
        [SerializeField] float maxSpeed = 14;
        [SerializeField] float acceleration = 0.2f;
        [Tooltip("Seconds walking before the character starts to run")]
        [SerializeField] float runAfterSeconds = 4;

        [Header("Level")]
        [Tooltip("Length of the level in seconds. When it is over the end background comes in, and reaching its " +
                 "center ends the game. 0 = endless (it only ends when the character loses)")]
        [SerializeField] float levelDuration = 0;

        [Header("Obstacles")]
        [Tooltip("Speed of the characters walking towards the player (world units per second, on top of the speed " +
                 "of the game). 0 = they walk in place")]
        [SerializeField] float charactersSpeed = 2;

        [Header("Animations (clip names of CharacterAnimsManager.all, empty = default)")]
        [Tooltip("The main character hits an obstacle. Empty = idle")]
        [SerializeField] string playerHitAnim;
        [Tooltip("A character of the obstacles is hit by the main character. Empty = idle")]
        [SerializeField] string characterHitAnim;
        [Tooltip("A character of the obstacles is gone through by the dash. Empty = it keeps walking")]
        [SerializeField] string characterDashedAnim;

        [Header("Dash (swipe right / Right key)")]
        [Tooltip("Seconds of the dash at full speed. 0 = no dash")]
        [SerializeField] float dashDuration = 0.6f;
        [Tooltip("Speed during the dash, relative to the current speed")]
        [SerializeField] float dashSpeedFactor = 2.2f;
        [Tooltip("Seconds to reach the full speed of the dash")]
        [SerializeField] float dashRampUp = 0.08f;
        [Tooltip("Seconds after the dash to slow down back to the current speed")]
        [SerializeField] float dashSlowDown = 0.6f;
        [Tooltip("How much the character moves forward during the dash (it comes back while slowing down)")]
        [SerializeField] float dashForwardX = 1.2f;

        [Header("Collision and score")]
        [Tooltip("Horizontal distance between the character and an obstacle of the same lane that counts as a hit")]
        [SerializeField] float hitDistance = 0.8f;
        [SerializeField] float scorePerUnit = 1;

        [Header("Lane guides")]
        [SerializeField] bool showLaneGuides = true;
        [Tooltip("Vertical offset of the guides relative to the lane Y (the character pivot)")]
        [SerializeField] float guideOffsetY = 0;
        [SerializeField] Color guideColorA = new Color(1, 1, 1, 0.35f);
        [SerializeField] Color guideColorB = new Color(1, 1, 1, 0.15f);

        CharacterManager character;
        SortingGroup characterSorting;
        float baseScale;

        int lane;
        float fromY, toY;
        float fromScale, toScale;
        float moveTime = 1; // normalized progress of the lane change (1 = done)

        float speed;
        float distance;
        bool running;
        float playTime;

        // Time since the dash started. < 0: no dash
        float dashTime = -1;
        // 0..1: how much of the dash is applied now (1 = full speed, 0 = the current speed)
        float dashAmount;

        // During the dash itself (not while slowing down): goes through the characters
        bool IsDashing => dashTime >= 0 && dashTime < dashDuration;
        // X of the character now (forward during the dash)
        float CharacterX => characterX + dashForwardX * dashAmount;

        // The inspector values, before any config is applied: the defaults of the values a config can leave at 0
        bool defaultsKept;
        int defaultLaneCount;
        float defaultStartSpeed, defaultMaxSpeed;

        void KeepDefaults()
        {
            if (defaultsKept) return;
            defaultsKept = true;
            defaultLaneCount = lanes.Count;
            defaultStartSpeed = startSpeed;
            defaultMaxSpeed = maxSpeed;
        }

        public override void FillDefaults(MiniGameConfig config)
        {
            KeepDefaults();
            if (config.laneCount <= 0) config.laneCount = defaultLaneCount;
            if (config.startSpeed <= 0) config.startSpeed = defaultStartSpeed;
            if (config.maxSpeed <= 0) config.maxSpeed = defaultMaxSpeed;
        }

        public override void Apply(MiniGameConfig config)
        {
            KeepDefaults();
            base.Apply(config);
            lanes.Count = config.laneCount > 0 ? config.laneCount : defaultLaneCount;
            startSpeed = config.startSpeed > 0 ? config.startSpeed : defaultStartSpeed;
            maxSpeed = config.maxSpeed > 0 ? config.maxSpeed : defaultMaxSpeed;
            background.BackgroundId = config.backgroundId;
            background.StartBackgroundId = config.startBackgroundId;
            background.EndBackgroundId = config.endBackgroundId;
            levelDuration = Mathf.Max(0, config.levelDuration);
            dashDuration = Mathf.Max(0, config.dashDuration);
            charactersSpeed = Mathf.Max(0, config.charactersSpeed);
            playerHitAnim = config.playerHitAnim;
            characterHitAnim = config.characterHitAnim;
            characterDashedAnim = config.characterDashedAnim;
            parallax.ObjectIds = config.parallaxObjectIds;
            List<ObstacleCharacter> list = new List<ObstacleCharacter>();
            foreach (MiniGameObstacle o in config.obstacles)
                list.Add(new ObstacleCharacter { characterId = o.characterId, objectId = o.objectId });
            obstacles.Characters = list;
        }

        public override MiniGameConfig GetConfig()
        {
            MiniGameConfig config = base.GetConfig();
            config.backgroundId = background.BackgroundId;
            config.startBackgroundId = background.StartBackgroundId;
            config.endBackgroundId = background.EndBackgroundId;
            config.levelDuration = levelDuration;
            config.dashDuration = dashDuration;
            config.charactersSpeed = charactersSpeed;
            config.laneCount = lanes.Count;
            config.startSpeed = startSpeed;
            config.maxSpeed = maxSpeed;
            config.playerHitAnim = playerHitAnim;
            config.characterHitAnim = characterHitAnim;
            config.characterDashedAnim = characterDashedAnim;
            config.parallaxObjectIds = new List<string>(parallax.ObjectIds);
            foreach (ObstacleCharacter o in obstacles.Characters)
                config.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId });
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
            parallax.Init(stage);

            character = stage.SpawnCharacter(characterId, Vector3.zero);
            // Starts walking and runs after runAfterSeconds
            character.SetAnim(Data.Instance.characterAnimsManager.defaultWalk.name);
            running = false;
            playTime = 0;
            characterSorting = character.GetComponent<SortingGroup>();
            if (characterSorting == null)
                characterSorting = character.gameObject.AddComponent<SortingGroup>();
            baseScale = character.transform.localScale.x;

            obstacles.Init(stage, lanes, GetObstacleIds());

            swipe.Reset();
            SetLane(lanes.Clamp(startLane), true);
            speed = startSpeed;
            distance = 0;
            dashTime = -1;
            dashAmount = 0;
            ResetScore();
            IsPlaying = true;
        }

        public override void Stop()
        {
            base.Stop();
            character = null;
            characterSorting = null;
        }

        void Update()
        {
            if (!IsPlaying || character == null)
                return;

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
            if (!running && playTime >= runAfterSeconds) {
                running = true;
                character.SetAnim(Data.Instance.characterAnimsManager.defaultRun.name);
            }
            float step = speed * Mathf.Lerp(1, dashSpeedFactor, dashAmount) * Time.deltaTime;
            distance += step;
            obstacles.Tick(step, charactersSpeed * Time.deltaTime);
            background.Tick(step);
            parallax.Tick(step, background.LoopLeft, background.LoopRight);
            SetScore(Mathf.FloorToInt(distance * scorePerUnit));

            // During the dash it goes through the characters, but an object kills it anyway
            int currentLane = GetCurrentLane();
            if (obstacles.Hits(currentLane, CharacterX, hitDistance, IsDashing, out CharacterManager hitCharacter)) {
                OnHit(hitCharacter);
                return;
            }
            if (IsDashing && !string.IsNullOrEmpty(characterDashedAnim))
                obstacles.Dash(currentLane, CharacterX, hitDistance, c => c.SetAnim(characterDashedAnim));

            // The time of the level is over: no more obstacles, and the end background comes in
            if (levelDuration > 0 && !background.IsEnding && playTime >= levelDuration) {
                obstacles.Spawning = false;
                background.ShowEnd();
            }
            if (background.ReachedEnd(CharacterX))
                OnLevelEnd();
        }

        // --- Dash ---

        // Not again until the dash itself is over (it can while slowing down)
        void StartDash()
        {
            if (dashDuration <= 0 || IsDashing)
                return;
            dashTime = 0;
            if (!running) {
                running = true;
                character.SetAnim(Data.Instance.characterAnimsManager.defaultRun.name);
            }
        }

        // Up to full speed in dashRampUp, full speed until dashDuration, then slowing down during dashSlowDown
        void UpdateDash()
        {
            if (dashTime < 0)
                return;
            dashTime += Time.deltaTime;
            float rampUp = dashRampUp > 0 ? Mathf.Clamp01(dashTime / dashRampUp) : 1;
            if (dashTime < dashDuration) {
                // From what it had (ex: a new dash while slowing down), never less
                dashAmount = Mathf.Max(dashAmount, Mathf.SmoothStep(0, 1, rampUp));
            } else {
                float t = dashSlowDown > 0 ? Mathf.Clamp01((dashTime - dashDuration) / dashSlowDown) : 1;
                dashAmount = Mathf.SmoothStep(1, 0, t);
                if (t >= 1) {
                    dashTime = -1;
                    dashAmount = 0;
                }
            }
            Vector3 pos = character.transform.localPosition;
            pos.x = CharacterX;
            character.transform.localPosition = pos;
        }

        // hitCharacter: the character of the obstacles it hit (null: an object)
        void OnHit(CharacterManager hitCharacter)
        {
            string idle = Data.Instance.characterAnimsManager.defaultIdle.name;
            character.SetAnim(string.IsNullOrEmpty(playerHitAnim) ? idle : playerHitAnim);
            if (hitCharacter != null)
                hitCharacter.SetAnim(string.IsNullOrEmpty(characterHitAnim) ? idle : characterHitAnim);
            Finish();
        }

        // The character reached the center of the end background (or the time is over, without one)
        void OnLevelEnd()
        {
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
            float y = character.transform.localPosition.y;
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
            fromY = character.transform.localPosition.y;
            fromScale = character.transform.localScale.x;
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
            Transform tr = character.transform;
            tr.localPosition = new Vector3(CharacterX, Mathf.Lerp(fromY, toY, t), 0);
            tr.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            // Changes the drawing order halfway, when the character is between both lanes
            if (t >= 0.5f || moveTime >= 1)
                characterSorting.sortingOrder = lanes.GetSortingOrder(lane);
        }

        void CreateLaneGuides()
        {
            float width = stage.CameraSize * 2 + 2;
            float height = lanes.LaneHeight * 0.9f;
            for (int i = 0; i < lanes.Count; i++) {
                SpriteRenderer sr = stage.CreatePlaceholder(
                    "LaneGuide_" + i,
                    i % 2 == 0 ? guideColorA : guideColorB,
                    new Vector3(0, lanes.GetY(i) + guideOffsetY, 1),
                    new Vector3(width, height, 1));
                sr.sortingOrder = -100;
            }
        }
    }
}
