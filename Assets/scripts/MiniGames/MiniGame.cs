using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniGames
{
    // Where a mechanic adds the settings of its game design (MiniGame.DescribeSettings): the minigame editor shows
    // one field per setting, in this order. Every change restarts the preview
    public interface IMiniGameSettings
    {
        // A number typed in a field. set gets what was typed (empty: 0) and may adjust it (ex: a minimum)
        void Number(string title, Func<float> get, Action<float> set);
        // An animation of the characters (CharacterAnimsManager.all), by the name of its clip. The first option is
        // defaultLabel, saved empty
        void Animation(string title, string defaultLabel, Func<string> get, Action<string> set);
        // One of a list: the labels shown, and the value saved of each one
        void Choice(string title, string[] labels, string[] values, Func<string> get, Action<string> set);
        // A color of the palettes (UIPaletteColors), by its name. The first option is defaultLabel, saved empty (the
        // game uses its own color)
        void Color(string title, string defaultLabel, Func<string> get, Action<string> set);
    }

    // What a mechanic lets edit in the tab "Juego" of the minigame editor (MiniGame.DescribeParts): the editor shows
    // one part (a title + a slot, or a title + a list) per call, in this order, and nothing else
    public interface IMiniGameParts
    {
        // A character (picked or edited). clearable: it can be left empty (set(null))
        void Character(string title, Func<string> get, Action<string> set, bool clearable = false);
        // An object (picked or edited). clearable: it can be left empty (set(null))
        void Object(string title, Func<string> get, Action<string> set, bool clearable = true);
        // A character or an object, whichever is picked: getIsObject tells which one get is; set gets the id and
        // whether it is an object (null: left empty, only if clearable)
        void Figure(string title, Func<string> get, Func<bool> getIsObject, Action<string, bool> set, bool clearable = true);
    }

    // Base class for every minigame. The screen gives it the stage and the character to play with
    public abstract class MiniGame : MonoBehaviour
    {
        [Tooltip("Id of the game in the web URLs (?minigame=<id>). Empty = the class name without \"MiniGame\", lowercase (RunnerMiniGame: runner)")]
        [SerializeField] string id;

        public string Id => string.IsNullOrEmpty(id) ? GetType().Name.Replace("MiniGame", "").ToLowerInvariant() : id;

        [Header("Official minigame (uploaded from the Unity editor)")]
        [Tooltip("Name of the original of Fabulab made with this inspector (click derecho > Subir como minijuego oficial)")]
        [SerializeField] string officialName;
        [Tooltip("Id of that original once uploaded: uploading again updates it. Empty = uploading makes a new one")]
        [SerializeField] string officialId;

        [Header("Presentation (ids of the user's content, empty = skipped)")]
        [Tooltip("Character that plays the game. Empty = the first character of the user")]
        [SerializeField] string playerCharacterId;
        [Tooltip("Object that plays the game instead of a character (no animations). Empty = a character")]
        [SerializeField] string playerObjectId;
        [Tooltip("Story played before the game. Its first frame is the game poster")]
        [SerializeField] string introStoryId;
        [Tooltip("Story played after losing (game over)")]
        [SerializeField] string outroStoryId;
        [Tooltip("Story played after reaching the end of the level (game win)")]
        [SerializeField] string winStoryId;

        [Header("UI colors (names of PalettesManager.colorNames, empty = the color of the prefab)")]
        [Tooltip("Backgrounds of the UI: the points won (\"+50\") and every MinigameUIContainer")]
        [SerializeField] string uiBackgroundColor;
        [Tooltip("Texts of the UI: the points won (\"+50\") and every MinigameUIContainer")]
        [SerializeField] string uiFontColor;

        public string UIBackgroundColor => uiBackgroundColor;
        public string UIFontColor => uiFontColor;

        public string PlayerCharacterId => playerCharacterId;
        public string PlayerObjectId => playerObjectId;
        public string IntroStoryId => introStoryId;
        public string OutroStoryId => outroStoryId;
        public string WinStoryId => winStoryId;

        // Copies of the works it shows (MiniGameConfig.works). Null: the originals (what the inspector sets)
        protected BoardItems.BoardData.StoryAssetsData works;

        // The minigame has its own copy of this character (it can play even if the original was deleted)
        public bool HasCopyOfCharacter(string id)
        {
            return works != null && !string.IsNullOrEmpty(id) && works.characters.ContainsKey(id);
        }

        // Shows a minigame saved by a user (MiniGameConfig) instead of what the inspector sets
        public virtual void Apply(MiniGameConfig config)
        {
            playerCharacterId = config.playerCharacterId;
            playerObjectId = config.playerObjectId;
            introStoryId = config.introStoryId;
            outroStoryId = config.outroStoryId;
            winStoryId = config.winStoryId;
            uiBackgroundColor = config.uiBackgroundColor;
            uiFontColor = config.uiFontColor;
            works = config.works;
        }

        // Sets the values the config does not have (saved before they existed) to the defaults of this game, so the
        // editor shows the ones it plays with. The mechanics also create their design object here
        public virtual void FillDefaults(MiniGameConfig config)
        {
            if (config.playerScale <= 0) config.playerScale = 1;
            if (config.charactersScale <= 0) config.charactersScale = 1;
            if (config.objectsScale <= 0) config.objectsScale = 1;
            // The objects without a scale of their own keep 0: they use the general one
        }

        // The settings of the game design of this mechanic, edited in the minigame editor (the ones every mechanic
        // has, like the colors or the length of the level, are added by the editor). config already went through
        // FillDefaults
        public virtual void DescribeSettings(MiniGameConfig config, IMiniGameSettings settings) { }

        // What the tab "Juego" of the minigame editor shows for this mechanic, in order (config already went through
        // FillDefaults). Nothing: the tab is empty
        public virtual void DescribeParts(MiniGameConfig config, IMiniGameParts parts) { }
        // The obstacles (the enemies of the shooter) as a fixed number of slots of characters and of objects, each one
        // can be left empty (not used). name: ex "Obstáculo" -> "Obstáculo personaje 1", "Obstáculo objeto 1"
        protected static void DescribeObstacles(MiniGameConfig config, IMiniGameParts parts, string name,
            int characters, int objects)
        {
            for (int i = 0; i < characters; i++) {
                int index = i;
                parts.Character(name + " personaje " + (i + 1), () => config.GetObstacleId(false, index),
                    id => config.SetObstacleId(false, index, id), clearable: true);
            }
            for (int i = 0; i < objects; i++) {
                int index = i;
                parts.Object(name + " objeto " + (i + 1), () => config.GetObstacleId(true, index),
                    id => config.SetObstacleId(true, index, id));
            }
        }

        // A list of characters or objects (whichever is picked in each one) as slots "<name> 1", "<name> 2"... Emptying
        // one removes it (the next ones move up); one after the last is added at the end
        protected static void DescribeFigures(IMiniGameParts parts, string name, List<MiniGameObstacle> list, int slots)
        {
            for (int i = 0; i < slots; i++) {
                int index = i;
                parts.Figure(name + " " + (i + 1),
                    () => index < list.Count ? FigureId(list[index]) : null,
                    () => index < list.Count && list[index].IsObject,
                    (id, isObject) => SetFigure(list, index, id, isObject));
            }
        }

        protected static string FigureId(MiniGameObstacle o) => o == null ? null : o.IsObject ? o.objectId : o.characterId;

        protected static void SetFigure(List<MiniGameObstacle> list, int index, string id, bool isObject)
        {
            if (string.IsNullOrEmpty(id)) {
                if (index < list.Count) list.RemoveAt(index);
                return;
            }
            MiniGameObstacle figure = isObject ? new MiniGameObstacle { objectId = id } : new MiniGameObstacle { characterId = id };
            if (index < list.Count) {
                // An object keeps its own scale
                if (isObject && list[index].IsObject) figure.scale = list[index].scale;
                list[index] = figure;
            } else {
                list.Add(figure);
            }
        }

        // A copy without the empty ones
        protected static List<MiniGameObstacle> CopyFigures(List<MiniGameObstacle> list)
        {
            List<MiniGameObstacle> copy = new List<MiniGameObstacle>();
            foreach (MiniGameObstacle o in list ?? new List<MiniGameObstacle>())
                if (o != null && !string.IsNullOrEmpty(FigureId(o)))
                    copy.Add(new MiniGameObstacle { characterId = o.characterId, objectId = o.objectId, scale = o.scale });
            return copy;
        }

        // The objects of the background (parallax, in the tab of the backgrounds): shown only if the mechanic uses them
        public virtual bool UsesParallax => false;

        // The settings of the animations of the characters (the editor hides them when the mechanic has none)
        public virtual bool UsesCharacterAnims => true;

        // What it shows now: the inspector values, or the last config applied. A new minigame starts from it
        public virtual MiniGameConfig GetConfig() => BaseConfig();

        // What every mechanic has, on top of a copy of kept (the last config applied: what this mechanic does not use
        // is saved again as it came). The mechanic then sets its own values
        protected MiniGameConfig ConfigKeeping(MiniGameConfig kept)
        {
            MiniGameConfig b = BaseConfig();
            if (kept == null) return b;
            MiniGameConfig config = kept.Clone();
            config.works = null;
            config.mechanic = b.mechanic;
            config.playerCharacterId = b.playerCharacterId;
            config.playerObjectId = b.playerObjectId;
            config.introStoryId = b.introStoryId;
            config.outroStoryId = b.outroStoryId;
            config.winStoryId = b.winStoryId;
            config.uiBackgroundColor = b.uiBackgroundColor;
            config.uiFontColor = b.uiFontColor;
            return config;
        }

        MiniGameConfig BaseConfig()
        {
            return new MiniGameConfig {
                mechanic = Id,
                playerCharacterId = playerCharacterId,
                playerObjectId = playerObjectId,
                introStoryId = introStoryId,
                outroStoryId = outroStoryId,
                winStoryId = winStoryId,
                uiBackgroundColor = uiBackgroundColor,
                uiFontColor = uiFontColor
            };
        }

        protected MiniGameStage stage;
        protected string characterId;

        public bool IsPlaying { get; protected set; }
        // The last game ended reaching the end of the level (false: the player lost)
        public bool Won { get; private set; }
        public int Score { get; private set; }

        public event Action<int> OnScoreChanged;
        // Points won by something (not the ones of the distance): how many, and where in the world of the stage
        public event Action<int, Vector3> OnPointsWon;
        public event Action<int> OnFinished;

        public virtual void Init(MiniGameStage stage, string characterId)
        {
            this.stage = stage;
            this.characterId = characterId;
            // From now on the stage shows the copies of the minigame instead of the originals
            stage.SetWorks(works);
        }

        public abstract void Play();

        // Uploads what this inspector sets as an original minigame of Fabulab (MiniGameMetaData.isOfficial), the
        // model the users copy. In Play mode, signed in with the Fabulab account, with the minigame screen open
        // (its thumbnail is what the screen shows)
        [ContextMenu("Subir como minijuego oficial")]
        void UploadAsOfficial()
        {
            if (!Application.isPlaying) {
                Report("Entrá en Play, ingresá con la cuenta de Fabulab y abrí el minijuego antes de subirlo.", false);
                return;
            }
            string uid = Data.Instance.userData.userDataInDatabase.uid;
            if (string.IsNullOrEmpty(uid) || uid != Data.Instance.adminData.GetFabulabId()) {
                Report("Hay que ingresar con la cuenta de Fabulab: los minijuegos oficiales quedan en esa cuenta.", false);
                return;
            }
            MiniGameScreen screen = FindFirstObjectByType<MiniGameScreen>(FindObjectsInactive.Include);
            Texture2D picture = screen != null ? screen.CaptureView() : null;
            if (picture == null) {
                Report("Abrí la pantalla del minijuego (se usa lo que muestra como thumbnail) y volvé a subirlo.", false);
                return;
            }
            Vector2Int size = Data.Instance.charactersData.ThumbSize;
            Texture2D thumb = size.x > 0 && size.y > 0 ? TextureUtils.GPUScaleTexture(picture, size.x, size.y) : picture;
            string name = string.IsNullOrWhiteSpace(officialName) ? Id : officialName.Trim();
            MiniGameConfig config = GetConfig();

            if (string.IsNullOrEmpty(officialId)) {
                MiniGamesData.Save(null, name, true, config, thumb, OnUploaded, official: true);
                return;
            }
            MiniGamesData.LoadMeta(officialId, meta => {
                if (meta == null || !meta.isOfficial || !MiniGamesData.IsOwn(meta)) {
                    Report("Official Id (" + officialId + ") no es un minijuego oficial de Fabulab. Vacialo para subir uno nuevo.", false);
                    return;
                }
                MiniGamesData.Save(meta, name, meta.isPublic, config, thumb, OnUploaded);
            });
        }

        void OnUploaded(MiniGameMetaData saved)
        {
            if (saved == null) {
                Report("No se pudo subir el minijuego (ver la consola).", false);
                return;
            }
            GUIUtility.systemCopyBuffer = saved.id;
            bool isNew = saved.id != officialId;
            Report("Minijuego oficial \"" + saved.name + "\" " + (isNew ? "subido" : "actualizado") + ": " + saved.id
                + (isNew ? "\n\nEl id quedó copiado: pegalo en Official Id de este componente (fuera de Play, así se guarda)"
                    + " para que las próximas subidas actualicen este mismo." : ""), true);
        }

        static void Report(string message, bool ok)
        {
            if (ok) Debug.Log("[MiniGame] " + message);
            else Debug.LogError("[MiniGame] " + message);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.DisplayDialog("Minijuego oficial", message, "OK");
#endif
        }

        public virtual void Stop()
        {
            IsPlaying = false;
        }

        protected void ResetScore()
        {
            Won = false;
            Score = 0;
            OnScoreChanged?.Invoke(Score);
        }

        // Lets the screens show the points just won (ex: "+50" where it was won)
        protected void ReportPointsWon(int points, Vector3 worldPosition)
        {
            if (points != 0)
                OnPointsWon?.Invoke(points, worldPosition);
        }

        protected void SetScore(int score)
        {
            if (score == Score) return;
            Score = score;
            OnScoreChanged?.Invoke(Score);
        }

        // won: reached the end of the level. Otherwise the player lost
        protected void Finish(bool won = false)
        {
            Won = won;
            Stop();
            OnFinished?.Invoke(Score);
        }
    }
}
