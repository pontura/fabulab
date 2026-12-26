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
        // The animation of the main character during the whole game (the dash and the end aside). Empty: running
        public string playerAnim;
        // The power-up: an object to collect in the lanes. Collecting it makes the main one blink and go through
        // every obstacle for powerUpDuration seconds (1 to 5; 0: the default of the game). Empty: none
        public string powerUpObjectId;
        public float powerUpDuration;
        // True: while it changes lane the main one hits nothing (it still collects). False (the default): it hits
        // the obstacles of the lane it is closest to, as always
        public bool noHitsChangingLane;
        // Height of the line where every object of the parallax stands, from the default one of the game
        // (RunnerParallax.y, in the inspector): the editor shows the resulting Y. 0: the default
        public float parallaxOffsetY;
        // Distance between the edges of two objects of the parallax (0 = touching), saved as a difference from the
        // default one of the game (RunnerParallax.gap, in the inspector), so the minigames made before keep it.
        // The editor shows the resulting distance (0 to RunnerMiniGame.MaxParallaxGap)
        public float parallaxGapOffset;
        // How many obstacle objects, obstacle characters and grabbables come in about a screen of distance: at the
        // start, a random up to the min; it grows until, after difficultySeconds, it is random between the min and
        // the max (0 seconds: like that from the start). densitySet false: the defaults of the game (RunnerObstacles,
        // in the inspector), since 0 is a valid value
        public bool densitySet;
        public float objectsMin, objectsMax;
        public float charactersMin, charactersMax;
        public float grabbablesMin, grabbablesMax;
        public float difficultySeconds;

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

    // The game design of the memory game (MemotestMiniGame): MiniGameConfig.memotest. The figures of the pairs are the
    // obstacles of the config, in order (pair 1 = obstacles[0]...): a character or an object each one.
    // 0 (or empty): the default of the game (MiniGame.FillDefaults)
    [Serializable]
    public class MemotestDesign
    {
        // How many pairs (cards: twice as many)
        public int pairCount;
        // Seconds every card is shown face up when the game starts. Negative: none (0 is the default)
        public float previewTime;
        // Seconds two cards that are not a pair stay face up before turning back
        public float mismatchDelay;
        // Colors of the cards: names of UIPaletteColors. Empty: the ones of the game
        public string cardBackColor;
        public string cardFrontColor;
        // Animations of the characters of the cards (clips of CharacterAnimsManager.all). Empty: idle
        public string figuresAnim;
        // When its pair is found
        public string matchedAnim;

        public MemotestDesign Clone() => (MemotestDesign)MemberwiseClone();
    }

    // The game design of the catching game (FallingAssetsMiniGame): MiniGameConfig.falling. Things fall from the top
    // and the main character catches them moving left and right: the goods give points, the obstacles of the config
    // (the bad ones) take a life. 0 (or empty): the default of the game (MiniGame.FillDefaults)
    [Serializable]
    public class FallingDesign
    {
        // What has to be caught: a character or an object each one
        public List<MiniGameObstacle> goods = new List<MiniGameObstacle>();
        // Bad ones that can be caught before the game is over
        public int lives;
        // How fast the things fall (world units per second)
        public float fallSpeed;
        // Seconds between one thing falling and the next one
        public float spawnInterval;
        // Percentage of the things that fall that are bad (0..100). Negative: none (0 is the default)
        public float badPercent;
        // How fast the main character follows the finger (world units per second)
        public float playerSpeed;
        // Difficulty curve: from 1 to maxDifficulty in difficultyTime seconds (things fall more often and faster)
        public float maxDifficulty;
        public float difficultyTime;
        // The main character catches a good one (clip of CharacterAnimsManager.all). Empty: it keeps walking
        public string catchAnim;

        public FallingDesign Clone() {
            FallingDesign copy = (FallingDesign)MemberwiseClone();
            copy.goods = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in goods ?? new List<MiniGameObstacle>())
                if (o != null)
                    copy.goods.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            return copy;
        }
    }

    // The game design of the sequence game (SimonMiniGame): MiniGameConfig.simon. The figures are the obstacles of the
    // config, in order: they show a sequence (each one moves and its pad lights up) and it has to be repeated touching
    // them; each round it is one longer. 0 (or empty): the default of the game
    [Serializable]
    public class SimonDesign
    {
        // How many figures (3 to 6)
        public int buttonCount;
        // Mistakes before the game is over
        public int lives;
        // Seconds each step of the sequence is shown
        public float showTime;
        // The length of the sequence that wins the game. Negative: endless (0 is the default)
        public int winLength;
        // What the characters do when they are shown or touched (clip of CharacterAnimsManager.all). Empty: a jump
        public string showAnim;

        public SimonDesign Clone() => (SimonDesign)MemberwiseClone();
    }

    // The game design of the tower game (TowerMiniGame): MiniGameConfig.tower. A model tower is shown and it has to be
    // copied piece by piece, picking each one among the ones a machine offers (left / right, or left / center / right).
    // The pieces are the obstacles of the config (characters or objects). 0 (or empty): the default of the game
    [Serializable]
    public class TowerDesign
    {
        // Options the machine offers each time: 2 or 3
        public int choices;
        // Pieces of the first tower (each next one has one more, up to maxPieces)
        public int pieces;
        // The most pieces a tower can have: 10 to 30 (TowerMiniGame.MinMaxPieces, MaxMaxPieces). 0: 10
        public int maxPieces;
        // Mistakes before the game is over
        public int lives;
        // Memory mode: the model is shown memorySeconds at the start of each tower, then covered
        public bool memory;
        public float memorySeconds;
        // What the characters do when they are stacked (clip of CharacterAnimsManager.all). Empty: a jump
        public string stackAnim;

        public TowerDesign Clone() => (TowerDesign)MemberwiseClone();
    }

    // The game design of the balance tower (BalanceMiniGame): MiniGameConfig.balance. Items come one by one over a base
    // (sliding from side to side, or hanging from a swinging crane) and are dropped to make a tower with physics. An
    // item that falls under the level of the base takes a life. The items are the obstacles of the config (characters
    // or objects). 0 (or empty): the default of the game
    [Serializable]
    public class BalanceDesign
    {
        // BalanceMovement: slide, crane. Empty: slide
        public string movement;
        // Height of the tower that wins, in items (one item tall each). Negative: endless (0 is the default)
        public int targetHeight;
        public int lives;
        // Speed of the items before they are dropped (1: normal)
        public float speed;
        // Percent the speed grows with each item that stays. Negative: it doesn't grow (0 is the default)
        public float acceleration;
        // Width of the base, in local units of the stage
        public float baseWidth;
        // DemolitionGravity: moon, normal, heavy. Empty: normal
        public string gravity;
        // DemolitionBounce of the items: low, medium, high. Empty: low
        public string bounce;
        // Without the dotted line that shows where the item falls
        public bool hideGuide;
        // What the characters do when they land on the tower, and when they fall off it (clips of
        // CharacterAnimsManager.all). Empty: idle
        public string landAnim;
        public string fallAnim;

        public BalanceDesign Clone() => (BalanceDesign)MemberwiseClone();
    }

    // The game design of the jigsaw (PuzzleMiniGame): MiniGameConfig.puzzle. The picture is the background of the
    // config with the figure on it, cut in pieces that are swapped until it is right. 0: the default of the game
    [Serializable]
    public class PuzzleDesign
    {
        // Pieces per side (2 to 5)
        public int gridSize;
        // Seconds the whole picture is shown before it is cut. Negative: none (0 is the default)
        public float previewTime;
        // In the middle of the picture: a character or an object. Null: only the background
        public MiniGameObstacle figure;

        public PuzzleDesign Clone() {
            PuzzleDesign copy = (PuzzleDesign)MemberwiseClone();
            if (figure != null)
                copy.figure = new MiniGameObstacle { characterId = figure.characterId, objectId = figure.objectId, scale = figure.scale };
            return copy;
        }
    }

    // The game design of the hide and seek game (PeekabooMiniGame): MiniGameConfig.peekaboo. Figures come out of
    // hiding places for a while: the goods have to be touched (points) before they hide, the bad ones (the obstacles of
    // the config) never (a life). A good one that hides without being touched takes a life too. 0: the default
    [Serializable]
    public class PeekabooDesign
    {
        public List<MiniGameObstacle> goods = new List<MiniGameObstacle>();
        // Hiding places (4, 6 or 9)
        public int holes;
        public int lives;
        // Seconds a figure stays out
        public float upTime;
        // Seconds between one figure coming out and the next one
        public float spawnInterval;
        // Percentage of the figures that are bad (0..100). Negative: none (0 is the default)
        public float badPercent;
        // Difficulty curve: from 1 to maxDifficulty in difficultyTime seconds (they come out more often and for less)
        public float maxDifficulty;
        public float difficultyTime;
        // The hiding place: an object. Empty: a bush drawn by the game
        public string coverObjectId;
        // What the characters do when they are touched (clip of CharacterAnimsManager.all): the goods (hitAnim) and
        // the bad ones (badHitAnim). Empty: idle
        public string hitAnim;
        public string badHitAnim;

        public PeekabooDesign Clone() {
            PeekabooDesign copy = (PeekabooDesign)MemberwiseClone();
            copy.goods = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in goods ?? new List<MiniGameObstacle>())
                if (o != null)
                    copy.goods.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            return copy;
        }
    }

    // The game design of the flying game (FlyerMiniGame): MiniGameConfig.flyer. The main character flies to the right
    // (touching makes it go up; it falls on its own) through walls made of the obstacles of the config, each one with
    // a gap. The grabbable of the config comes in some gaps. 0: the default of the game
    [Serializable]
    public class FlyerDesign
    {
        public int lives;
        // How fast the world goes by (world units per second)
        public float scrollSpeed;
        // How fast it falls (world units per second per second) and the speed up a touch gives
        public float gravity;
        public float flapSpeed;
        // Seconds between one wall and the next one: at random between wallInterval and wallIntervalMax
        public float wallInterval;
        public float wallIntervalMax;
        // Size of the gap of the walls, in figures of the wall (1 to 4)
        public float gapSize;
        // Size of the grabbables (1 = most of a slot of the walls; times the scale of the object)
        public float grabbableScale;
        // A bonus zone (no walls, full of grabbables) every bonusEveryMin..bonusEveryMax walls (negative: none), for
        // bonusTime seconds
        public int bonusEveryMin;
        public int bonusEveryMax;
        public float bonusTime;
        // Difficulty curve: from 1 to maxDifficulty in difficultyTime seconds (faster, walls more often)
        public float maxDifficulty;
        public float difficultyTime;
        // What the main character does while it flies (clip of CharacterAnimsManager.all). Empty: idle
        public string flyAnim;
        // What it does standing on the tower of the start, until the first touch. Empty: idle
        public string startAnim;
        // What it does when it loses (the last life): it jumps a bit and falls out of the view. Empty: the crash one
        public string loseAnim;

        public FlyerDesign Clone() => (FlyerDesign)MemberwiseClone();
    }

    // The game design of the demolition game (DemolitionMiniGame): MiniGameConfig.demolition. The main figure (a
    // character or an object) is thrown with a slingshot at a construction made of the obstacles of the config (the
    // blocks), built on its own from seed, with the targets (characters or objects) on it: they have to be knocked down before
    // the shots are over. 0 (or empty): the default of the game
    [Serializable]
    public class DemolitionDesign
    {
        // The characters or objects to knock down: the construction has targetCount of them, taking these in turns
        public List<MiniGameObstacle> targets = new List<MiniGameObstacle>();
        public int targetCount;
        // The construction: the same seed always builds the same one (another number, another construction)
        public int seed;
        // Floors of each tower (1 to 4)
        public int floors;
        public int shots;
        // DemolitionGravity: moon, normal, heavy. Empty: normal
        public string gravity;
        // DemolitionBounce of the thrown figure: low, medium, high. Empty: low
        public string bounce;
        // What the thrown figure does while it flies, and the targets when they are knocked down (clips of
        // CharacterAnimsManager.all). Empty: idle / they keep theirs
        public string flyAnim;
        public string downAnim;
        // The fixed object: it doesn't move, always between the slingshot and the construction. Its size, times the
        // one of a block. Empty: a plain one
        public string fixedObjectId;
        public float fixedScale;
        // How many of the grabbable object (MiniGameConfig.grabbableObjectId) float in the sky, on the way to the
        // construction
        public int skyGrabbables;

        public DemolitionDesign Clone() {
            DemolitionDesign copy = (DemolitionDesign)MemberwiseClone();
            copy.targets = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in targets ?? new List<MiniGameObstacle>())
                if (o != null)
                    copy.targets.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            return copy;
        }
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
        public MemotestDesign memotest;
        public FallingDesign falling;
        public SimonDesign simon;
        public PuzzleDesign puzzle;
        public PeekabooDesign peekaboo;
        public FlyerDesign flyer;
        public DemolitionDesign demolition;
        public TowerDesign tower;
        public BalanceDesign balance;

        // The characters and objects of the designs of the mechanics (besides the obstacles)
        IEnumerable<MiniGameObstacle> DesignFigures() {
            if (demolition?.targets != null)
                foreach (MiniGameObstacle o in demolition.targets) if (o != null) yield return o;
            if (falling?.goods != null)
                foreach (MiniGameObstacle o in falling.goods) if (o != null) yield return o;
            if (peekaboo?.goods != null)
                foreach (MiniGameObstacle o in peekaboo.goods) if (o != null) yield return o;
            if (puzzle?.figure != null) yield return puzzle.figure;
        }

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
        // Font of every text of the UI: the id of a font of FontAssets (the ones of the balloons), as text. Empty: the
        // ones of the prefab
        public string uiFont;
        // Light over the background, like the one of the stories (MiniGameBackgroundLight): "<palette>:<step>" of
        // BackgroundLighting (ex: "default:1"). Empty: none
        public string backgroundLight;
        // The particle effects (MiniGameEffects): the name of the prefab picked for each one (ex: "crashFX_3"). Empty:
        // the default one
        public string crashEffect;
        public string grabEffect;
        public string explosionEffect;
        public string destroyEffect;
        public string tileWinEffect;

        public string GetEffect(MiniGameEffect effect) => effect switch {
            MiniGameEffect.Grab => grabEffect,
            MiniGameEffect.Explosion => explosionEffect,
            MiniGameEffect.Destroy => destroyEffect,
            MiniGameEffect.TileWin => tileWinEffect,
            _ => crashEffect
        };

        public void SetEffect(MiniGameEffect effect, string prefabName) {
            switch (effect) {
                case MiniGameEffect.Grab: grabEffect = prefabName; break;
                case MiniGameEffect.Explosion: explosionEffect = prefabName; break;
                case MiniGameEffect.Destroy: destroyEffect = prefabName; break;
                case MiniGameEffect.TileWin: tileWinEffect = prefabName; break;
                default: crashEffect = prefabName; break;
            }
        }

        // Expressions of the main character (clips of CharacterAnimsManager.emojis) when it does something right / wrong.
        // Empty: the default one (MiniGame.DefaultHappy / DefaultSad). MiniGame.NoEmotion: none
        public string happyEmotion;
        public string sadEmotion;
        public string playerCharacterId;
        // The main one can be an object instead of a character (it has no animations). Set: it plays with it
        public string playerObjectId;
        public bool PlayerIsObject => !string.IsNullOrEmpty(playerObjectId);
        public List<MiniGameObstacle> obstacles = new List<MiniGameObstacle>();
        public List<string> parallaxObjectIds = new List<string>();
        // The object to collect in the lanes: going through it gives points (MiniGameScoring). Empty: none
        public string grabbableObjectId;
        // The poster (splash): shown with PLAY before the intro. Empty: the first frame of the intro is the poster
        public string splashStoryId;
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
            foreach (MiniGameObstacle o in DesignFigures())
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
            foreach (MiniGameObstacle o in DesignFigures())
                if (o.IsObject) yield return o.objectId;
            if (!string.IsNullOrEmpty(peekaboo?.coverObjectId)) yield return peekaboo.coverObjectId;
            if (!string.IsNullOrEmpty(demolition?.fixedObjectId)) yield return demolition.fixedObjectId;
            if (!string.IsNullOrEmpty(runner?.powerUpObjectId)) yield return runner.powerUpObjectId;
        }

        public MiniGameConfig Clone() {
            MiniGameConfig copy = (MiniGameConfig)MemberwiseClone();
            copy.obstacles = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in obstacles ?? new List<MiniGameObstacle>())
                copy.obstacles.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            copy.parallaxObjectIds = new List<string>(parallaxObjectIds ?? new List<string>());
            copy.runner = runner?.Clone();
            copy.shooter = shooter?.Clone();
            copy.memotest = memotest?.Clone();
            copy.falling = falling?.Clone();
            copy.simon = simon?.Clone();
            copy.puzzle = puzzle?.Clone();
            copy.peekaboo = peekaboo?.Clone();
            copy.flyer = flyer?.Clone();
            copy.demolition = demolition?.Clone();
            copy.tower = tower?.Clone();
            copy.balance = balance?.Clone();
            return copy;
        }

        // Lists the server leaves out when they are empty, and the design of the runners saved in the old way
        public void Normalize() {
            MoveLegacyDesign();
            obstacles ??= new List<MiniGameObstacle>();
            obstacles.RemoveAll(o => o == null);
            parallaxObjectIds ??= new List<string>();
            parallaxObjectIds.RemoveAll(string.IsNullOrEmpty);
            if (falling != null) {
                falling.goods ??= new List<MiniGameObstacle>();
                falling.goods.RemoveAll(o => o == null || (string.IsNullOrEmpty(o.characterId) && string.IsNullOrEmpty(o.objectId)));
            }
            if (peekaboo != null) {
                peekaboo.goods ??= new List<MiniGameObstacle>();
                peekaboo.goods.RemoveAll(o => o == null || (string.IsNullOrEmpty(o.characterId) && string.IsNullOrEmpty(o.objectId)));
            }
            if (demolition != null) {
                demolition.targets ??= new List<MiniGameObstacle>();
                demolition.targets.RemoveAll(o => o == null || (string.IsNullOrEmpty(o.characterId) && string.IsNullOrEmpty(o.objectId)));
            }
            if (puzzle?.figure != null && string.IsNullOrEmpty(puzzle.figure.characterId) && string.IsNullOrEmpty(puzzle.figure.objectId))
                puzzle.figure = null;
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
