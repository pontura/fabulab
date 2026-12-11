using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace MiniGames
{
    // An obstacle of the lanes: a character (it always walks towards the player), or an object (objectId set, it only
    // moves with the game)
    [Serializable]
    public class MiniGameObstacle
    {
        public string characterId;
        public string objectId;
        // Objects only: its own scale. 0: the general one of the objects (MiniGameConfig.objectsScale).
        // The characters use MiniGameConfig.charactersScale
        public float scale;

        public bool HasOwnScale => scale > 0;
        public float GetScale(float generalScale) => scale > 0 ? scale : generalScale;

        public bool IsObject => !string.IsNullOrEmpty(objectId);
    }

    // The game design of the runner (RunnerMiniGame): MiniGameConfig.runner
    [Serializable]
    public class RunnerDesign
    {
        // Lanes. 0: the default of the game (MiniGame.FillDefaults)
        public int laneCount;
        // Speed of the game when it starts, and the one it accelerates up to (world units per second).
        // 0: the default of the game
        public float startSpeed;
        public float maxSpeed;
        // Seconds of the whole dash (swipe right): it starts at dashSpeed and slows down to the speed of the game,
        // going through the characters (not the objects). 0: no dash
        public float dashDuration;
        // Speed the dash starts at (world units per second). 0: the default of the game
        public float dashSpeed;
        // Speed of the characters of the obstacles walking towards the player (world units per second, on top of the
        // speed of the game; the objects only move with the game). 0: they walk in place
        public float charactersSpeed;
        // Where the characters and the objects of the obstacles move on their own (RunnerDirections: left = towards
        // the player, right, both = each one at random, still). They always come in by the same side, with the game.
        // Empty: the default (characters: left; objects: still)
        public string charactersDirection;
        public string objectsDirection;
        // Speed of the objects that move on their own (world units per second, on top of the speed of the game).
        // 0: the default of the game
        public float objectsSpeed;
        // How the lanes look: the name of one of the presets of the runner (RunnerMiniGame.lanePresets, in the
        // inspector). Empty or no longer there: the first one
        public string lanePreset;
        // A character of the obstacles is gone through by the dash of the main character (default: it keeps walking)
        public string characterDashedAnim;

        public RunnerDesign Clone() => (RunnerDesign)MemberwiseClone();
    }

    // The game design of the ship shooter (ShooterMiniGame): MiniGameConfig.shooter. 0 (or empty): the default of the
    // game (MiniGame.FillDefaults)
    [Serializable]
    public class ShooterDesign
    {
        // How fast the world goes by (world units per second): the backgrounds and the distance points
        public float scrollSpeed;
        // How fast the ship follows the finger, or moves with the keys (world units per second)
        public float shipSpeed;
        // Shots per second (it always shoots)
        public float fireRate;
        public float bulletSpeed;
        // Seconds between enemies (one or a small group)
        public float spawnInterval;
        // How fast the enemies come down (world units per second)
        public float enemySpeed;
        // Not used any more: how each enemy moves depends on its slot (ShooterPatterns.ForSlot). Kept for the saved ones
        public string enemyPattern;
        // Shots an enemy takes before it is destroyed
        public int enemyLife;
        // Difficulty curve: it goes from 1 to maxDifficulty in difficultyTime seconds, and stays there. At difficulty 2
        // twice as many enemies come, and faster (ShooterMiniGame). 1: it doesn't grow. 0: the default of the game
        public float maxDifficulty;
        public float difficultyTime;
        // Colors of the shots of the ship and of the enemies: names of UIPaletteColors. Empty: the ones of the game
        public string playerShotColor;
        public string enemyShotColor;
        // The ships of the upgrades (power-up strong): the first one is the main object of the config (playerObjectId).
        // Empty: it keeps the one it had
        public string ship2ObjectId;
        public string ship3ObjectId;
        // The power-ups that come down with the enemies (empty: that one doesn't come). ShooterPowerUps
        // Bomb: destroys every enemy in the view
        public string bombObjectId;
        // Teleport: the ship goes up a whole background very fast, without losing lives
        public string teleportObjectId;
        // Strong: the next ship (ship 1 -> 2 -> 3), that shoots more
        public string strongObjectId;

        public IEnumerable<string> ObjectIds() {
            foreach (string id in new[] { ship2ObjectId, ship3ObjectId, bombObjectId, teleportObjectId, strongObjectId })
                if (!string.IsNullOrEmpty(id)) yield return id;
        }

        public ShooterDesign Clone() => (ShooterDesign)MemberwiseClone();
    }

    // What a minigame shows, saved in minigames/{uid}/{id}. The mechanic (ex: runner) is the game that plays it
    // (MiniGame.Id): every minigame is a copy, made by a user, of one of the minigames Fabulab makes of each mechanic.
    // The fields are the ones every mechanic uses; the game design of each mechanic is in its own object (runner...),
    // only the one of its mechanic is set
    [Serializable]
    public class MiniGameConfig
    {
        public string mechanic;
        // The background that loops during the whole level
        public string backgroundId;
        // Shown once at the start of the level, before the loop one (empty: the level starts with the loop one)
        public string startBackgroundId;
        // Shown once the level time is over: when the character reaches its center, the game ends (outro story)
        public string endBackgroundId;
        // Length of the level in seconds. 0: endless, it only ends when the character loses
        public float levelDuration;
        // Scale of the main character and of the characters of the obstacles (1: the default size; 0: 1, saved before
        // they existed)
        public float playerScale;
        public float charactersScale;
        // General scale of the objects of the obstacles and the grabbable: the ones without a scale of their own use
        // it (1: the default size; 0: 1, saved before it existed)
        public float objectsScale;

        public float ObjectsScale => objectsScale > 0 ? objectsScale : 1;
        // Animations (names of the clips of CharacterAnimsManager.all). Empty: the default one
        // The main character hits an obstacle (default: idle)
        public string playerHitAnim;
        // A character of the obstacles is hit by the main character (default: idle)
        public string characterHitAnim;
        // What the characters of the obstacles play while they come (default: walk)
        public string charactersAnim;
        // The other characters of the obstacles when the main character crashes (default: they keep going)
        public string othersOnCrashAnim;

        // Game design of each mechanic (only the one of its mechanic is set)
        public RunnerDesign runner;
        public ShooterDesign shooter;

        // The runners saved before there were mechanics had their design in these fields: read only, moved to
        // runner by Normalize (never written again: their defaults are left out)
        [JsonProperty("laneCount", DefaultValueHandling = DefaultValueHandling.Ignore)] int legacyLaneCount;
        [JsonProperty("startSpeed", DefaultValueHandling = DefaultValueHandling.Ignore)] float legacyStartSpeed;
        [JsonProperty("maxSpeed", DefaultValueHandling = DefaultValueHandling.Ignore)] float legacyMaxSpeed;
        [JsonProperty("dashDuration", DefaultValueHandling = DefaultValueHandling.Ignore)] float legacyDashDuration;
        [JsonProperty("dashSpeed", DefaultValueHandling = DefaultValueHandling.Ignore)] float legacyDashSpeed;
        [JsonProperty("charactersSpeed", DefaultValueHandling = DefaultValueHandling.Ignore)] float legacyCharactersSpeed;
        [JsonProperty("characterDashedAnim", DefaultValueHandling = DefaultValueHandling.Ignore)] string legacyCharacterDashedAnim;

        void MoveLegacyDesign() {
            bool hasLegacy = legacyLaneCount != 0 || legacyStartSpeed != 0 || legacyMaxSpeed != 0 || legacyDashDuration != 0
                || legacyDashSpeed != 0 || legacyCharactersSpeed != 0 || !string.IsNullOrEmpty(legacyCharacterDashedAnim);
            if (!hasLegacy) return;
            if (runner == null)
                runner = new RunnerDesign {
                    laneCount = legacyLaneCount,
                    startSpeed = legacyStartSpeed,
                    maxSpeed = legacyMaxSpeed,
                    dashDuration = legacyDashDuration,
                    dashSpeed = legacyDashSpeed,
                    charactersSpeed = legacyCharactersSpeed,
                    characterDashedAnim = legacyCharacterDashedAnim
                };
            legacyLaneCount = 0;
            legacyStartSpeed = legacyMaxSpeed = legacyDashDuration = legacyDashSpeed = legacyCharactersSpeed = 0;
            legacyCharacterDashedAnim = null;
        }
        // Colors of the UI: names of PalettesManager.colorNames (UIPaletteColors). Empty: the one of the prefab.
        // Backgrounds and texts of the points won ("+50", MiniGamePointsPopup) and of every MinigameUIContainer
        public string uiBackgroundColor;
        public string uiFontColor;
        public string playerCharacterId;
        // The main one can be an object instead of a character (it has no animations). Set: it plays with it
        public string playerObjectId;
        public bool PlayerIsObject => !string.IsNullOrEmpty(playerObjectId);
        public List<MiniGameObstacle> obstacles = new List<MiniGameObstacle>();
        public List<string> parallaxObjectIds = new List<string>();
        // The object to collect in the lanes: going through it gives points (MiniGameScoring). Empty: none
        public string grabbableObjectId;
        public string introStoryId;
        // Played after losing (game over)
        public string outroStoryId;
        // Played after reaching the end of the level (game win)
        public string winStoryId;
        // Copies of every character and object it shows (and of the objects inside them), by the id of the original:
        // the game shows these, never the originals, so it doesn't change if they are edited or deleted.
        // Made when it is saved (MiniGamesData.Save); a copy, once made, is kept
        public BoardItems.BoardData.StoryAssetsData works;

        // The editor shows the obstacles as a fixed number of slots of characters and of objects: the index-th one of
        // each kind (null: that slot is empty)
        public string GetObstacleId(bool isObject, int index) {
            List<MiniGameObstacle> ofKind = obstacles.FindAll(o => o != null && o.IsObject == isObject);
            if (index < 0 || index >= ofKind.Count) return null;
            return isObject ? ofKind[index].objectId : ofKind[index].characterId;
        }

        // Sets the index-th one of that kind (an object keeps its scale). Empty id: removed (the next ones move up)
        public void SetObstacleId(bool isObject, int index, string id) {
            List<MiniGameObstacle> ofKind = obstacles.FindAll(o => o != null && o.IsObject == isObject);
            bool empty = string.IsNullOrEmpty(id);
            if (index >= 0 && index < ofKind.Count) {
                if (empty) obstacles.Remove(ofKind[index]);
                else if (isObject) ofKind[index].objectId = id;
                else ofKind[index].characterId = id;
            } else if (!empty) {
                obstacles.Add(isObject ? new MiniGameObstacle { objectId = id } : new MiniGameObstacle { characterId = id });
            }
        }

        // The ids of the characters and objects it shows (the ones with a copy in works)
        public IEnumerable<string> CharacterIds() {
            if (!string.IsNullOrEmpty(playerCharacterId)) yield return playerCharacterId;
            foreach (MiniGameObstacle o in obstacles)
                if (!o.IsObject && !string.IsNullOrEmpty(o.characterId)) yield return o.characterId;
        }

        public IEnumerable<string> ObjectIds() {
            if (!string.IsNullOrEmpty(backgroundId)) yield return backgroundId;
            if (!string.IsNullOrEmpty(startBackgroundId)) yield return startBackgroundId;
            if (!string.IsNullOrEmpty(endBackgroundId)) yield return endBackgroundId;
            if (!string.IsNullOrEmpty(grabbableObjectId)) yield return grabbableObjectId;
            if (PlayerIsObject) yield return playerObjectId;
            foreach (string id in parallaxObjectIds)
                if (!string.IsNullOrEmpty(id)) yield return id;
            foreach (MiniGameObstacle o in obstacles)
                if (o.IsObject) yield return o.objectId;
            if (shooter != null)
                foreach (string id in shooter.ObjectIds())
                    yield return id;
        }

        public MiniGameConfig Clone() {
            MiniGameConfig copy = (MiniGameConfig)MemberwiseClone();
            copy.obstacles = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in obstacles ?? new List<MiniGameObstacle>())
                copy.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            copy.parallaxObjectIds = new List<string>(parallaxObjectIds ?? new List<string>());
            copy.runner = runner?.Clone();
            copy.shooter = shooter?.Clone();
            return copy;
        }

        // Lists the server leaves out when they are empty, and the design of the runners saved in the old way
        public void Normalize() {
            MoveLegacyDesign();
            obstacles ??= new List<MiniGameObstacle>();
            obstacles.RemoveAll(o => o == null);
            parallaxObjectIds ??= new List<string>();
            parallaxObjectIds.RemoveAll(string.IsNullOrEmpty);
        }
    }

    // metadata/minigames/{id}. The thumbnail is in Storage: images/{userID}/minigames/{id}.jpg
    [Serializable]
    public class MiniGameMetaData
    {
        public string id;
        public string userID;
        public string name;
        public string mechanic;
        public bool isPublic;
        // Changes every time the minigame is saved (the cache of the thumbnail uses it)
        public string timestamp;
        // The minigame this one was copied from (empty: made from scratch by Fabulab)
        public string sourceId;
        // An original of Fabulab, uploaded from the Unity editor (MiniGame: "Subir como minijuego oficial"). The
        // users make their versions of it. Only an admin can set it (database.rules.json)
        public bool isOfficial;
        // The users that made it, the one that modified it last at the end (BoardItems.BoardData.WorkCreators)
        public List<string> creators;
        [NonSerialized] public Texture2D thumb;
    }
}
