using System;
using System.Collections;
using System.Collections.Generic;
using UI;
using UI.MainApp;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // Edits a minigame for the page that has the editor (MiniGameWebEditor): it keeps the config being edited and its
    // rules (the parts and the settings of each mechanic, described for the page), opens the editors of its works and
    // saves it. On the screen (UIManager.screenType.MiniGameEditor) there is only the preview, where it can be played.
    // Saving a minigame of another user makes a copy in the account of the user (MiniGamesData.Save).
    // Opened by WebEditorController (?type=minigame&id=<id>)
    public class MiniGameEditorScreen : MainScreen
    {
        [Tooltip("Gives the game and the stage of the preview. Empty: the one of the scene")]
        [SerializeField] MiniGameScreen miniGameScreen;
        [Tooltip("Seconds after losing before the preview starts again")]
        [SerializeField] float restartDelay = 1.5f;
        [Tooltip("Optional: shown over the preview every time points are won (not the ones of the distance), ex: \"+50\"")]
        [SerializeField] MiniGamePointsPopup pointsPopupPrefab;

        [SerializeField] string defaultName = "Mi juego";

        // The minigame being edited (the originals of Fabulab are uploaded from the Unity editor, see MiniGame)
        MiniGameMetaData meta;
        MiniGameConfig config;
        // The config as it was opened: saving changes the main character and the backgrounds that were replaced in the
        // stories too (MiniGameStoryReplacer)
        MiniGameConfig openedConfig;
        Texture2D newThumb;
        // Shows the game: the biggest square that fits in the panel (CreatePreview)
        RawImage preview;
        // The UI of the game, over the preview
        MiniGameUICopy previewUI;
        bool isOpen;
        bool saving;
        Coroutine restarting;
        Coroutine pendingPreview;

        public event Action<MiniGameMetaData> OnSaved;
        public event Action<string> OnFailed;

        public MiniGameConfig Config => config;
        public bool IsCopy => meta != null && !MiniGamesData.IsOwn(meta);

        MiniGameScreen GameScreen {
            get {
                if (miniGameScreen == null)
                    miniGameScreen = FindFirstObjectByType<MiniGameScreen>(FindObjectsInactive.Include);
                return miniGameScreen;
            }
        }
        MiniGame Game => GameScreen != null ? GameScreen.Game : null;
        MiniGameStage Stage => GameScreen != null ? GameScreen.Stage : null;

        void Start() {
            // The minigames are also played in this scene: if the panel was saved on, it would cover them
            if (!isOpen) Show(false);
            AddPart(backgroundParts, MiniGameOptionKind.Background, "Fondo", () => config.backgroundId, id => config.backgroundId = id);
            AddPart(backgroundParts, MiniGameOptionKind.Background, "Fondo de inicio", () => config.startBackgroundId, id => config.startBackgroundId = id);
            AddPart(backgroundParts, MiniGameOptionKind.Background, "Fondo de final", () => config.endBackgroundId, id => config.endBackgroundId = id);
            AddPart(storyParts, MiniGameOptionKind.Story, "Portada", () => config.splashStoryId, id => config.splashStoryId = id);
            AddPart(storyParts, MiniGameOptionKind.Story, "Intro", () => config.introStoryId, id => config.introStoryId = id);
            AddPart(storyParts, MiniGameOptionKind.Story, "Al perder", () => config.outroStoryId, id => config.outroStoryId = id);
            AddPart(storyParts, MiniGameOptionKind.Story, "Al ganar", () => config.winStoryId, id => config.winStoryId = id);
            CreateSettings();
        }

        // --- Opening ---

        // Opens a minigame saved by a user. onDone(false) when it does not exist
        public void Open(string id, Action<bool> onDone = null) {
            Events.OnLoading(true);
            MiniGamesData.Load(id, (loadedMeta, loadedConfig) => {
                Events.OnLoading(false);
                if (loadedMeta == null || loadedConfig == null) {
                    onDone?.Invoke(false);
                    return;
                }
                MiniGamesData.LoadThumb(loadedMeta, tex => loadedMeta.thumb = tex);
                Begin(loadedMeta, loadedConfig);
                onDone?.Invoke(true);
            });
        }

        void Begin(MiniGameMetaData openedMeta, MiniGameConfig openedConfig) {
            meta = openedMeta;
            config = openedConfig.Clone();
            this.openedConfig = openedConfig.Clone();
            // The game of its mechanic plays the preview (the build has every mechanic)
            if (GameScreen != null && !string.IsNullOrEmpty(config.mechanic) && !GameScreen.SelectGame(config.mechanic))
                Debug.LogError("[MiniGameEditor] This build has no mechanic " + config.mechanic + ": the preview plays " + Game?.Id);
            if (string.IsNullOrEmpty(config.mechanic) && Game != null)
                config.mechanic = Game.Id;
            // The values it does not have (saved before they existed) show the ones the game plays with
            if (Game != null)
                Game.FillDefaults(config);
            CreateMechanicSettings();
            LoadOfficialValues();
            CreateParts();
            newThumb = null;
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.MiniGameEditor);
            UIManager.Instance.hasUnsavedChanges = false;
            OnDescribed?.Invoke();
        }

        // --- The parts: the works of the minigame that can be changed ---

        class Part
        {
            public string title;
            public MiniGameOptionKind kind;
            public bool clearable;
            public Func<string> get;
            // Only of the figures: whether the one it has is an object
            public Func<bool> getIsObject;
            // The id (null: empty), and whether it is an object (only the figures need it)
            public Action<string, bool> set;
        }

        // The ones the mechanic describes: made again on each opening
        readonly List<Part> parts = new List<Part>();
        // The backgrounds (loop, start, end) and the stories: always the same ones
        readonly List<Part> backgroundParts = new List<Part>();
        readonly List<Part> storyParts = new List<Part>();

        static void AddPart(List<Part> list, MiniGameOptionKind kind, string title, Func<string> get, Action<string> set, bool clearable = true) {
            list.Add(new Part { title = title, kind = kind, clearable = clearable, get = get, set = (id, _) => set(id) });
        }

        // From what the mechanic describes (they read and write the config being edited)
        void CreateParts() {
            parts.Clear();
            if (Game != null && config != null)
                Game.DescribeParts(config, new MechanicParts(parts));
        }

        // What the mechanics use to describe their parts (MiniGame.DescribeParts)
        class MechanicParts : IMiniGameParts
        {
            readonly List<Part> parts;

            public MechanicParts(List<Part> parts) {
                this.parts = parts;
            }

            public void Character(string title, Func<string> get, Action<string> set, bool clearable = false) {
                AddPart(parts, MiniGameOptionKind.Character, title, get, set, clearable);
            }

            public void Object(string title, Func<string> get, Action<string> set, bool clearable = true) {
                AddPart(parts, MiniGameOptionKind.Object, title, get, set, clearable);
            }

            public void Figure(string title, Func<string> get, Func<bool> getIsObject, Action<string, bool> set, bool clearable = true) {
                parts.Add(new Part {
                    title = title, kind = MiniGameOptionKind.Figure, clearable = clearable, get = get,
                    getIsObject = getIsObject, set = set
                });
            }
        }

        protected override void ShowScreen(UIManager.screenType type) {
            // The editor of the work being created was left (saved or not): back here
            // (to the home, or straight back here with the back button)
            if ((type == UIManager.screenType.Home || type == UIManager.screenType.MiniGameEditor) && creating != null) {
                StartCoroutine(ReturnFromCreating());
                return;
            }
            if (type == UIManager.screenType.MiniGameEditor) {
                if (!isOpen && config != null)
                    Show(true);
            } else if (isOpen) {
                Close();
            }
        }

        public override void OnInit() {
            isOpen = true;
            if (preview == null) CreatePreview();
            if (Game == null || Stage == null) {
                Debug.LogError("[MiniGameEditor] The scene has no MiniGameScreen with a game and a stage");
                return;
            }
            Game.OnFinished += OnPreviewFinished;
            Game.OnPointsWon += OnPreviewPointsWon;
            Game.OnScoreChanged += OnPreviewScoreChanged;
            Stage.Open(preview);
            ApplyUIColors();
            StartPreview();
        }

        void Close() {
            isOpen = false;
            StopAllCoroutines();
            restarting = null;
            pendingPreview = null;
            if (Game != null) {
                Game.OnFinished -= OnPreviewFinished;
                Game.OnPointsWon -= OnPreviewPointsWon;
                Game.OnScoreChanged -= OnPreviewScoreChanged;
                Game.Stop();
            }
            if (Stage != null) Stage.Close();
            Show(false);
        }

        public override void OnDestroyed() {
            if (isOpen && Stage != null)
                Stage.Close();
        }

        // --- Creating a work for the minigame ---

        // Assigns the work created to the minigame. Returns whether the preview shows it
        Func<string, bool> creating;
        // The minigame had changes not saved before going to create
        bool changedBeforeCreating;

        // The editor of a work of the minigame takes the place of this screen
        public event Action OnWorkEditorOpened;
        // Back in this screen. The id of the work saved there (null: nothing was saved), already in its part
        public event Action<string> OnWorkEditorClosed;

        // Opens the editor of a new work (never Figure), that gets the tag "minigame". Leaving it comes back here
        // title: of the part of the minigame, the name of the work if it is saved without one (MiniGameCreation.DefaultName)
        void Create(MiniGameOptionKind kind, Func<string, bool> assign, string title = null) {
            if (creating != null) return;
            Events.OnLoading(true);
            MiniGameCreation.GetTagId(tagId => {
                Events.OnLoading(false);
                if (creating != null) return; // asked twice in a row
                if (string.IsNullOrEmpty(tagId)) {
                    Events.OnPopupTopSignalText("No se pudo crear");
                    return;
                }
                creating = assign;
                changedBeforeCreating = UIManager.Instance.hasUnsavedChanges;
                MiniGameCreation.Begin(kind, tagId, title);
                OnWorkEditorOpened?.Invoke();
                UIManager.Instance.CreateSelected(CreateId(kind), true);
            });
        }

        // The id of each kind in UIManager.CreateSelected
        static int CreateId(MiniGameOptionKind kind) {
            switch (kind) {
                case MiniGameOptionKind.Story: return 1;
                case MiniGameOptionKind.Character: return 2;
                case MiniGameOptionKind.Object: return 3;
                default: return 4;
            }
        }

        // --- Editing a work of the minigame ---

        // Opens a work of the minigame in its editor, like Create: once saved (with the tag "minigame") and left, the
        // minigame uses the saved one. An own work keeps its id; one of another user is saved as a new work of the
        // user (CharacterEdition, ObjectsEdition and StoryEditorScreen save as new what is not of the user)
        void Edit(MiniGameOptionKind kind, string id, Func<string, bool> assign, string title = null) {
            OpenWork(kind, id, assign, duplicate: false, title);
        }

        // Like Edit, but it edits a copy: the work opens as a new one (like "Duplicar" in the detail of a work,
        // InfoDataScreen.DuplicateWork), so saving it makes a new work of the user that keeps the creators of the
        // original, and the original is never changed. Once saved, the minigame uses the copy
        void Duplicate(MiniGameOptionKind kind, string id, Func<string, bool> assign, string title = null) {
            OpenWork(kind, id, assign, duplicate: true, title);
        }

        // title: see Create
        void OpenWork(MiniGameOptionKind kind, string id, Func<string, bool> assign, bool duplicate, string title = null) {
            if (creating != null || string.IsNullOrEmpty(id)) return;
            Events.OnLoading(true);
            MiniGameCreation.GetTagId(tagId => {
                Events.OnLoading(false);
                if (creating != null) return; // asked twice in a row
                if (string.IsNullOrEmpty(tagId)) {
                    Events.OnPopupTopSignalText(duplicate ? "No se pudo duplicar" : "No se pudo editar");
                    return;
                }
                creating = savedId => {
                    // The same id: an own work with new content. The minigame drops its copy of it, so it shows and
                    // saves the new one (MiniGamesData.Save keeps the copies it has)
                    if (savedId == id)
                        ForgetCopy(kind, id);
                    return assign(savedId);
                };
                changedBeforeCreating = UIManager.Instance.hasUnsavedChanges;
                MiniGameCreation.Begin(kind, tagId, title);
                if (!OpenInEditor(kind, id, duplicate)) {
                    creating = null;
                    MiniGameCreation.End();
                    Events.OnPopupTopSignalText("No se pudo abrir");
                    return;
                }
                // Opened as a new work (after LoadWork, that clears these). A story, by OpenInEditor
                if (duplicate && kind != MiniGameOptionKind.Story) {
                    if (kind == MiniGameOptionKind.Character) {
                        Data.Instance.charactersData.SetCurrentID("");
                        Data.Instance.charactersData.CopySourceId = id;
                    } else {
                        Data.Instance.sObjectsData.SetCurrentID("");
                        Data.Instance.sObjectsData.CopySourceId = id;
                    }
                }
                OnWorkEditorOpened?.Invoke();
            });
        }

        static bool OpenInEditor(MiniGameOptionKind kind, string id, bool duplicate) {
            switch (kind) {
                case MiniGameOptionKind.Character:
                    UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, id);
                    return true;
                case MiniGameOptionKind.Background:
                    Data.Instance.sObjectsData.SetType(BoardItems.BoardData.SObjectData.types.background);
                    UIManager.Instance.LoadWork(BoardUI.editingTypes.OBJECT, id);
                    return true;
                case MiniGameOptionKind.Object:
                    Data.Instance.sObjectsData.SetType(BoardItems.BoardData.SObjectData.types.generic);
                    UIManager.Instance.LoadWork(BoardUI.editingTypes.OBJECT, id);
                    return true;
                default:
                    return UIManager.Instance.OpenStoryForEdition(id, asCopy: duplicate);
            }
        }

        void ForgetCopy(MiniGameOptionKind kind, string id) {
            if (config?.works == null) return;
            if (kind == MiniGameOptionKind.Character)
                config.works.characters.Remove(id);
            else if (kind != MiniGameOptionKind.Story)
                config.works.so.Remove(id);
        }

        // The other listeners of the event are still showing the home
        IEnumerator ReturnFromCreating() {
            yield return null;
            string createdId = MiniGameCreation.CreatedId;
            Func<string, bool> assign = creating;
            creating = null;
            MiniGameCreation.End();
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.MiniGameEditor);
            UIManager.Instance.hasUnsavedChanges = changedBeforeCreating;
            if (!string.IsNullOrEmpty(createdId))
                Changed(assign(createdId));
            OnWorkEditorClosed?.Invoke(createdId);
        }

        // affectsPreview: the game shows it (the stories are only played in the real game)
        void Changed(bool affectsPreview) {
            MarkChanged();
            if (affectsPreview)
                SchedulePreview();
        }

        void MarkChanged() {
            UIManager.Instance.hasUnsavedChanges = true;
        }

        // --- Settings (values of the minigame edited as text: numbers, etc) ---

        // A setting: shows a value of the config as text and sets it back from the text edited
        class Setting
        {
            public string title;
            public Func<string> get;
            public Action<string> set;
            // What it is chosen from (null: it is a number)
            public List<SettingOption> options;
            // The options are colors: the web editor shows their swatches
            public bool isColor;
            // Its value in the original of Fabulab (null: not known)
            public string official;
            // Whether the game of this mechanic uses it (null: all of them do)
            public Func<bool> isUsed;
            // A number between two values: the web editor shows a slider too (null: any number)
            public SettingRange range;
        }

        // The values a number can take: the slider of the web editor goes from min to max, by step
        public class SettingRange
        {
            public float min;
            public float max;
            public float step;
        }

        // An option of a setting: the value saved, and how it is shown. color: of its swatch, "#rrggbb" (null: none)
        public class SettingOption
        {
            public string value;
            public string label;
            public string color;
        }

        static List<SettingOption> OptionsOf(IList<string> values, IList<string> labels) {
            List<SettingOption> options = new List<SettingOption>();
            for (int i = 0; i < values.Count && i < labels.Count; i++)
                options.Add(new SettingOption { value = values[i], label = labels[i] });
            return options;
        }

        // The colors of UIPaletteColors, by their name. The first option is empty: its label is defaultLabel.
        // Also for the balloons of the story editor of the web (StoryWebEditor)
        public static List<SettingOption> ColorOptionsOf(string defaultLabel) {
            List<SettingOption> options = new List<SettingOption>();
            List<string> values = UIPaletteColors.Names();
            values.Insert(0, "");
            foreach (string value in values) {
                bool visible = UIPaletteColors.TryGet(value, out Color color) && color.a > 0;
                options.Add(new SettingOption {
                    value = value,
                    label = string.IsNullOrEmpty(value) ? defaultLabel : visible ? UIPaletteColors.Label(value) : "Transparente",
                    color = visible ? "#" + ColorUtility.ToHtmlStringRGB(color) : null
                });
            }
            return options;
        }

        readonly List<Setting> settings = new List<Setting>();
        // The ones of the game design of the mechanic being edited (MiniGame.DescribeSettings): made again when a
        // minigame opens, in their own place after the length of the level
        readonly List<Setting> mechanicSettings = new List<Setting>();
        Setting levelDurationSetting;

        // The ones every mechanic has. The game design of each one is added by the mechanic (CreateMechanicSettings)
        void CreateSettings() {
            levelDurationSetting = AddNumberSetting("Duración del nivel (segundos, 0 = infinito)",
                () => config.levelDuration, v => config.levelDuration = Mathf.Max(0, v), affectsPreview: true);
            levelDurationSetting.isUsed = () => Game == null || Game.UsesLevelDuration;
            AddNumberSetting("Escala del personaje principal (1 = normal)",
                () => config.playerScale, v => { if (v > 0) config.playerScale = v; }, affectsPreview: true);
            AddNumberSetting("Escala de los personajes (1 = normal)",
                () => config.charactersScale, v => { if (v > 0) config.charactersScale = v; }, affectsPreview: true);
            AddNumberSetting("Escala de los objetos (1 = normal)",
                () => config.objectsScale, v => { if (v > 0) config.objectsScale = v; }, affectsPreview: true);
            AddAnimationSetting("Animación por defecto de los personajes", "Caminar",
                () => config.charactersAnim, v => config.charactersAnim = v).isUsed = () => Game == null || Game.UsesCharacterAnims && Game.UsesDefaultAnim;
            AddAnimationSetting("Animación al chocar", "Choque",
                () => config.playerHitAnim, v => config.playerHitAnim = v).isUsed = () => Game == null || Game.UsesCharacterAnims && Game.UsesCrashAnim;
            AddAnimationSetting("Animación de los personajes chocados", "Quieto",
                () => config.characterHitAnim, v => config.characterHitAnim = v).isUsed = () => Game == null || Game.UsesCharacterAnims && Game.UsesCrashedAnims;
            AddAnimationSetting("Animación de los otros personajes cuando el principal choca", "Siguen igual",
                () => config.othersOnCrashAnim, v => config.othersOnCrashAnim = v).isUsed = () => Game == null || Game.UsesCharacterAnims && Game.UsesCrashedAnims;
            AddEmotionSetting("Emoción del personaje principal al hacer algo bien", MiniGame.DefaultHappy,
                () => config.happyEmotion, v => config.happyEmotion = v).isUsed = () => Game == null || Game.UsesHeroEmotions;
            AddEmotionSetting("Emoción del personaje principal al hacer algo mal", MiniGame.DefaultSad,
                () => config.sadEmotion, v => config.sadEmotion = v).isUsed = () => Game == null || Game.UsesHeroEmotions;
            AddColorSetting("Color de fondo de la UI",
                () => config.uiBackgroundColor, v => config.uiBackgroundColor = v);
            AddColorSetting("Color del texto de la UI",
                () => config.uiFontColor, v => config.uiFontColor = v);
            AddFontSetting("Fuente de la UI", () => config.uiFont, v => config.uiFont = v);
            AddBackgroundLightSetting("Luz del fondo", () => config.backgroundLight, v => config.backgroundLight = v);
            foreach (MiniGameEffect effect in MiniGameEffects.All)
                AddEffectSetting(effect);
        }

        static string EffectTitle(MiniGameEffect effect) => effect switch {
            MiniGameEffect.Grab => "Partículas al agarrar un premio",
            MiniGameEffect.Explosion => "Partículas de las explosiones",
            MiniGameEffect.Destroy => "Partículas al perder",
            MiniGameEffect.TileWin => "Partículas al acertar",
            _ => "Partículas al chocar"
        };

        // The prefab of a particle effect (MiniGameEffects variants), saved by its name. The first option is the
        // default one (saved empty). Shown only for the effects the mechanic plays. Picking one shows it at once in
        // the middle of the preview, without restarting it
        void AddEffectSetting(MiniGameEffect effect) {
            GameObject[] variants = Stage != null ? Stage.Effects.Variants(effect) : new GameObject[0];
            List<string> values = new List<string> { "" };
            List<string> labels = new List<string> { "Por defecto" };
            foreach (GameObject variant in variants) {
                if (variant == null || values.Contains(variant.name)) continue;
                values.Add(variant.name);
                labels.Add(EffectLabel(variant.name));
            }
            AddChoiceSetting(EffectTitle(effect), OptionsOf(values, labels), () => config.GetEffect(effect), value => {
                config.SetEffect(effect, value);
                ShowEffect(effect);
            }, affectsPreview: false).isUsed = () =>
                values.Count > 1 && (Game == null || Array.IndexOf(Game.UsedEffects, effect) >= 0);
        }

        // "crashFX_3": "Opción 3"
        static string EffectLabel(string prefabName) {
            int underscore = prefabName.LastIndexOf('_');
            return underscore >= 0 && int.TryParse(prefabName.Substring(underscore + 1), out int number)
                ? "Opción " + number : prefabName;
        }

        // The effect as just picked, in the middle of the preview
        void ShowEffect(MiniGameEffect effect) {
            if (Stage == null || Stage.Cam == null || Stage.Content == null) return;
            Stage.Effects.SetChoices(config.GetEffect);
            Vector3 center = Stage.Cam.transform.position;
            center.z = Stage.Content.position.z;
            Stage.PlayEffect(effect, center);
        }

        // The light over the background, like the one of the stories (the palettes of BackgroundLighting): darker,
        // lighter, warm or cold, saved as "<palette>:<step>". The first option is none (saved empty)
        void AddBackgroundLightSetting(string title, Func<string> get, Action<string> set) {
            List<string> values = new List<string>();
            List<string> labels = new List<string>();
            MiniGameBackgroundLight.GetChoices(MiniGameBackgroundLight.Lighting(Stage), "Normal", values, labels);
            AddChoiceSetting(title, OptionsOf(values, labels), get, set);
        }

        // The font of every text of the UI: one of FontAssets (the ones of the balloons of the stories), saved by its id
        // as text. The first option keeps the ones of the prefab (saved empty)
        void AddFontSetting(string title, Func<string> get, Action<string> set) {
            List<string> values = new List<string> { "" };
            List<string> labels = new List<string> { UIPaletteColors.DefaultLabel };
            MinigameUIContainer.GetChoices(values, labels);
            AddUISetting(title, OptionsOf(values, labels), get, set);
        }

        // A color of the UI (UIPaletteColors), saved by its name. The first option keeps the one of the prefab (saved
        // empty)
        void AddColorSetting(string title, Func<string> get, Action<string> set) {
            AddUISetting(title, ColorOptionsOf(UIPaletteColors.DefaultLabel), get, set).isColor = true;
        }

        // It changes the UI over the preview at once: the game goes on
        Setting AddUISetting(string title, List<SettingOption> options, Func<string> get, Action<string> set) {
            return AddChoiceSetting(title, options, get, value => {
                set(value);
                ApplyUIColors();
            }, affectsPreview: false);
        }

        // The UI over the preview, with the colors of the minigame being edited
        void ApplyUIColors() {
            if (config != null)
                MinigameUIContainer.ApplyAll(this, config.uiBackgroundColor, config.uiFontColor, config.uiFont);
        }

        // An expression of the face (CharacterAnimsManager.emojis), by the name of its clip: the first option is the
        // default one (saved empty), then none (MiniGame.NoEmotion), then each one as "<its emoji> (<its clip>)"
        Setting AddEmotionSetting(string title, string defaultClip, Func<string> get, Action<string> set) {
            List<string> labels = new List<string> { "Por defecto (" + defaultClip + ")", "Ninguna" };
            List<string> values = new List<string> { "", MiniGame.NoEmotion };
            foreach (CharacterAnimsManager.EmojiData emoji in Data.Instance.characterAnimsManager.emojis) {
                if (emoji == null || emoji.clip == null || values.Contains(emoji.clip.name)) continue;
                labels.Add(string.IsNullOrEmpty(emoji.name) ? emoji.clip.name : emoji.name + "  (" + emoji.clip.name + ")");
                values.Add(emoji.clip.name);
            }
            return AddChoiceSetting(title, OptionsOf(values, labels), get, set);
        }

        // An animation of the characters (CharacterAnimsManager.all), saved by the name of its clip.
        // The first option is the default one (saved empty)
        Setting AddAnimationSetting(string title, string defaultLabel, Func<string> get, Action<string> set) {
            List<string> labels = new List<string> { defaultLabel };
            List<string> values = new List<string> { "" };
            foreach (CharacterAnimsManager.AnimData anim in Data.Instance.characterAnimsManager.all) {
                if (anim == null || anim.clip == null || values.Contains(anim.clip.name)) continue;
                labels.Add(string.IsNullOrEmpty(anim.name) ? anim.clip.name : anim.name);
                values.Add(anim.clip.name);
            }
            return AddChoiceSetting(title, OptionsOf(values, labels), get, set);
        }

        // A number: empty is 0, and a text that is not a number keeps the value it had
        Setting AddNumberSetting(string title, Func<float> get, Action<float> set, bool affectsPreview) {
            return AddSetting(title,
                () => FormatNumber(get()),
                text => {
                    if (!TryParseNumber(text, out float value)) return false;
                    // set may adjust it (ex: a whole number, a minimum): changed only if what was kept is another one
                    float before = get();
                    set(value);
                    return !Mathf.Approximately(get(), before);
                },
                affectsPreview);
        }

        // One of the options, saved by its value (empty: the default one)
        Setting AddChoiceSetting(string title, List<SettingOption> options, Func<string> get, Action<string> set, bool affectsPreview = true) {
            return AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    return true;
                },
                affectsPreview, options);
        }

        // set returns whether the value changed
        Setting AddSetting(string title, Func<string> get, Func<string, bool> set, bool affectsPreview, List<SettingOption> options = null) {
            Setting setting = new Setting { title = title, get = get, options = options };
            setting.set = text => {
                if (config == null || !set(text)) return;
                MarkChanged();
                if (affectsPreview) SchedulePreview();
            };
            (addingMechanicSettings ? mechanicSettings : settings).Add(setting);
            return setting;
        }

        bool addingMechanicSettings;

        // The settings of the game design of the mechanic of the config being edited. Made again on each opening:
        // they read and write that config
        void CreateMechanicSettings() {
            mechanicSettings.Clear();
            if (Game == null || config == null) return;
            addingMechanicSettings = true;
            try {
                Game.DescribeSettings(config, new MechanicSettings(this));
            } finally {
                addingMechanicSettings = false;
            }
        }

        // What the mechanics use to add their settings (MiniGame.DescribeSettings)
        class MechanicSettings : IMiniGameSettings
        {
            readonly MiniGameEditorScreen editor;

            public MechanicSettings(MiniGameEditorScreen editor) {
                this.editor = editor;
            }

            public void Number(string title, Func<float> get, Action<float> set) {
                editor.AddNumberSetting(title, get, set, affectsPreview: true);
            }

            public void Range(string title, float min, float max, float step, Func<float> get, Action<float> set) {
                editor.AddNumberSetting(title, get, set, affectsPreview: true).range =
                    new SettingRange { min = min, max = max, step = step };
            }

            public void Animation(string title, string defaultLabel, Func<string> get, Action<string> set) {
                editor.AddAnimationSetting(title, defaultLabel, get, set);
            }

            public void Choice(string title, string[] labels, string[] values, Func<string> get, Action<string> set) {
                editor.AddChoiceSetting(title, OptionsOf(values, labels), get, set);
            }

            public void Color(string title, string defaultLabel, Func<string> get, Action<string> set) {
                editor.AddChoiceSetting(title, ColorOptionsOf(defaultLabel), get, set).isColor = true;
            }
        }

        // Only reads the values the mechanic describes (in the same order as MechanicSettings adds them): the ones of
        // the original minigame
        class RecordedSettings : IMiniGameSettings
        {
            public readonly List<string> values = new List<string>();

            public void Number(string title, Func<float> get, Action<float> set) => values.Add(FormatNumber(get()));
            public void Range(string title, float min, float max, float step, Func<float> get, Action<float> set) => values.Add(FormatNumber(get()));
            public void Animation(string title, string defaultLabel, Func<string> get, Action<string> set) => values.Add(get() ?? "");
            public void Choice(string title, string[] labels, string[] values, Func<string> get, Action<string> set) => this.values.Add(get() ?? "");
            public void Color(string title, string defaultLabel, Func<string> get, Action<string> set) => values.Add(get() ?? "");
        }

        // --- The values of the original of Fabulab (the official minigame of the mechanic) ---

        // By mechanic, loaded once (null: it has none)
        readonly Dictionary<string, MiniGameConfig> officialConfigs = new Dictionary<string, MiniGameConfig>();
        readonly HashSet<string> loadingOfficials = new HashSet<string>();

        // None, and then the ones of the official minigame once it is loaded
        void LoadOfficialValues() {
            KeepOfficialValues(null);
            if (config == null || string.IsNullOrEmpty(config.mechanic)) return;
            string mechanic = config.mechanic;
            if (officialConfigs.TryGetValue(mechanic, out MiniGameConfig official)) {
                KeepOfficialValues(official);
                return;
            }
            if (!loadingOfficials.Add(mechanic)) return;
            MiniGamesData.FindOfficial(mechanic, meta => {
                if (meta == null) {
                    OnOfficialLoaded(mechanic, null);
                    return;
                }
                MiniGamesData.LoadConfig(meta, loaded => OnOfficialLoaded(mechanic, loaded));
            });
        }

        void OnOfficialLoaded(string mechanic, MiniGameConfig official) {
            loadingOfficials.Remove(mechanic);
            officialConfigs[mechanic] = official;
            if (this != null && config != null && config.mechanic == mechanic) {
                KeepOfficialValues(official);
                OnDescribed?.Invoke();
            }
        }

        // The value each setting has in the reference (null: not known)
        void KeepOfficialValues(MiniGameConfig reference) {
            List<string> generalValues = null;
            List<string> mechanicValues = null;
            if (reference != null && config != null) {
                MiniGameConfig copy = reference.Clone();
                if (Game != null) Game.FillDefaults(copy);
                // The general settings read the config being edited: they read the copy a moment
                MiniGameConfig editing = config;
                config = copy;
                try {
                    generalValues = settings.ConvertAll(s => s.get());
                } finally {
                    config = editing;
                }
                if (Game != null) {
                    RecordedSettings recorded = new RecordedSettings();
                    Game.DescribeSettings(copy, recorded);
                    mechanicValues = recorded.values;
                }
            }
            KeepOfficialValues(settings, generalValues);
            KeepOfficialValues(mechanicSettings, mechanicValues);
        }

        static void KeepOfficialValues(List<Setting> list, List<string> values) {
            for (int i = 0; i < list.Count; i++)
                list[i].official = values != null && i < values.Count ? values[i] : null;
        }

        static string FormatNumber(float value) {
            return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        static bool TryParseNumber(string text, out float value) {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return true;
            return float.TryParse(text.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        // --- What the page shows (MiniGameWebEditor) ---

        // A minigame opened, or the values of its original arrived: the page has to show its settings again
        public event Action OnDescribed;

        // A setting as the page shows it
        public class SettingDescription
        {
            public string id;
            public string title;
            // number, choice or color
            public string kind;
            public string value;
            // Its value in the original of Fabulab (null: not known)
            public string official;
            // Null: it is a number
            public List<SettingOption> options;
            // Numbers between two values (null: any number, or not a number)
            public SettingRange range;
        }

        public string MiniGameId => meta != null ? meta.id : "";
        public string MiniGameName => meta != null && !string.IsNullOrEmpty(meta.name) ? meta.name : defaultName;
        public bool IsPublic => meta == null || meta.isPublic;
        // Its thumbnail is in the images of this artist
        public string OwnerId => meta?.userID ?? "";
        // Not saved yet
        public bool HasChanges => config != null && UIManager.Instance.hasUnsavedChanges;

        // A new thumbnail was taken, not saved yet. Null: it was asked for and there is none
        public event Action<Texture2D> OnThumbnailTaken;

        // The settings shown, with their ids (the same until another minigame opens): the length of the level, the
        // ones of the mechanic, and the rest
        IEnumerable<KeyValuePair<string, Setting>> ShownSettings() {
            if (config == null) yield break;
            for (int i = 0; i < settings.Count; i++) {
                if (settings[i].isUsed == null || settings[i].isUsed())
                    yield return new KeyValuePair<string, Setting>("general" + i, settings[i]);
                if (settings[i] != levelDurationSetting) continue;
                for (int m = 0; m < mechanicSettings.Count; m++)
                    yield return new KeyValuePair<string, Setting>("mechanic" + m, mechanicSettings[m]);
            }
        }

        public List<SettingDescription> DescribeSettings() {
            List<SettingDescription> list = new List<SettingDescription>();
            foreach (KeyValuePair<string, Setting> e in ShownSettings()) {
                Setting s = e.Value;
                list.Add(new SettingDescription {
                    id = e.Key,
                    title = s.title,
                    kind = s.options == null ? "number" : s.isColor ? "color" : "choice",
                    value = s.get(),
                    official = s.official,
                    options = s.options,
                    range = s.range
                });
            }
            return list;
        }

        // The value of each setting, by its id
        public Dictionary<string, string> SettingValues() {
            Dictionary<string, string> values = new Dictionary<string, string>();
            foreach (KeyValuePair<string, Setting> e in ShownSettings())
                values[e.Key] = e.Value.get();
            return values;
        }

        // The mechanic may adjust the value. False: there is no such setting
        public bool SetSetting(string id, string value) {
            foreach (KeyValuePair<string, Setting> e in ShownSettings()) {
                if (e.Key != id) continue;
                e.Value.set(value);
                return true;
            }
            return false;
        }

        // A work, as the page names it. kind: character, object, background or story
        public class WorkReference
        {
            public string kind;
            public string id;
        }

        // A character, object, background or story of the minigame, as the page shows it
        public class PartDescription
        {
            public string id;
            public string title;
            // What can be picked for it: character, object, background, story, or figure (a character or an object)
            public string kind;
            public bool clearable;
            // Null: empty
            public WorkReference work;
        }

        static string KindName(MiniGameOptionKind kind) => kind.ToString().ToLowerInvariant();

        // What the part has now (a figure: a character or an object)
        static MiniGameOptionKind KindNow(Part part) {
            return part.getIsObject == null ? part.kind
                : part.getIsObject() ? MiniGameOptionKind.Object : MiniGameOptionKind.Character;
        }

        static WorkReference WorkOf(Part part) {
            string id = part.get();
            return string.IsNullOrEmpty(id) ? null : new WorkReference { kind = KindName(KindNow(part)), id = id };
        }

        // The tabs of the page with works: the ids of their parts start with their name
        public enum PartGroup { part, background, story }
        public static readonly PartGroup[] PartGroups = { PartGroup.part, PartGroup.background, PartGroup.story };

        // The parts of a tab, with their ids (the same until another minigame opens)
        IEnumerable<KeyValuePair<string, Part>> ShownParts(PartGroup group) {
            if (config == null) yield break;
            List<Part> list = group == PartGroup.part ? parts : group == PartGroup.background ? backgroundParts : storyParts;
            int count = list.Count;
            // The games of one background: without the ones of the start and of the end
            if (group == PartGroup.background && Game != null && !Game.UsesStartEndBackgrounds) count = Mathf.Min(count, 1);
            for (int i = 0; i < count; i++)
                yield return new KeyValuePair<string, Part>(group.ToString() + i, list[i]);
        }

        Part FindPart(string id) {
            foreach (PartGroup group in PartGroups)
                foreach (KeyValuePair<string, Part> e in ShownParts(group))
                    if (e.Key == id) return e.Value;
            return null;
        }

        public List<PartDescription> DescribeParts(PartGroup group) {
            List<PartDescription> list = new List<PartDescription>();
            foreach (KeyValuePair<string, Part> e in ShownParts(group))
                list.Add(new PartDescription {
                    id = e.Key,
                    title = e.Value.title,
                    kind = KindName(e.Value.kind),
                    clearable = e.Value.clearable,
                    work = WorkOf(e.Value)
                });
            return list;
        }

        // The ids of the objects of the background, in their order. Null: the mechanic doesn't use them
        public List<string> ParallaxObjects() {
            return config != null && Game != null && Game.UsesParallax ? new List<string>(config.parallaxObjectIds) : null;
        }

        // workId empty: the part is left empty. False: there is
        // no such part, or it can't be empty
        public bool SetPart(string id, string workId, bool isObject) {
            Part part = FindPart(id);
            bool empty = string.IsNullOrEmpty(workId);
            if (part == null || empty && !part.clearable) return false;
            part.set(empty ? null : workId, !empty && isObject);
            Changed(InPreview(part));
            return true;
        }

        // The stories are only played in the real game
        static bool InPreview(Part part) => part.kind != MiniGameOptionKind.Story;

        // The editor of works that opens: for a new work, the one the part has, or a copy of it
        // refresh: the copy the minigame keeps of the work (config.works) is replaced by the work as it is now
        public enum WorkAction { create, edit, duplicate, refresh }

        // Opens the work of a part in its editor: once saved, the part has it.
        // isObject: only to create one for a figure. False: there is no such part, or it has no work to open
        public bool OpenPartWork(string id, WorkAction action, bool isObject) {
            Part part = FindPart(id);
            if (part == null) return false;
            MiniGameOptionKind kind = action != WorkAction.create || part.kind != MiniGameOptionKind.Figure ? KindNow(part)
                : isObject ? MiniGameOptionKind.Object : MiniGameOptionKind.Character;
            return OpenEditorFor(action, kind, part.get(), savedId => {
                part.set(savedId, kind == MiniGameOptionKind.Object);
                return InPreview(part);
            }, part.title);
        }

        // The same with an object of the background: create adds a new one to the list (index and workId are not used)
        public bool OpenParallaxWork(int index, string workId, WorkAction action) {
            List<string> objects = ParallaxObjects();
            if (objects == null) return false;
            bool isNew = action == WorkAction.create;
            if (!isNew && (index < 0 || index >= objects.Count || objects[index] != workId)) return false;
            return OpenEditorFor(action, MiniGameOptionKind.Object, workId, savedId => {
                if (isNew) config.parallaxObjectIds.Add(savedId);
                else if (index < config.parallaxObjectIds.Count) config.parallaxObjectIds[index] = savedId;
                return true;
            }, "Objeto del fondo");
        }

        bool OpenEditorFor(WorkAction action, MiniGameOptionKind kind, string id, Func<string, bool> assign, string title) {
            if (creating != null || action != WorkAction.create && string.IsNullOrEmpty(id)) return false;
            if (action == WorkAction.create) Create(kind, assign, title);
            else if (action == WorkAction.edit) Edit(kind, id, assign, title);
            else if (action == WorkAction.refresh) return Refresh(kind, id);
            else Duplicate(kind, id, assign, title);
            return true;
        }

        // --- Refreshing the copy of a work ---

        // A work was refreshed: true when it had changed (the minigame shows the new one, not saved yet), false when
        // its copy was already the same
        public event Action<bool> OnWorkRefreshed;
        bool refreshing;

        // The minigame shows the works as they were when they were added to it (its copies, so it never changes by
        // itself). This copies again the work and the objects inside it, as they are now: the ones of the artist as
        // this session has them, the ones of other artists read again from the server. Not the stories (they keep
        // their own copies)
        bool Refresh(MiniGameOptionKind kind, string id) {
            if (refreshing || config == null || kind == MiniGameOptionKind.Story || string.IsNullOrEmpty(id))
                return false;
            refreshing = true;
            Events.OnLoading(true);
            BoardItems.BoardData.StoryAssetsData before = config.works ?? new BoardItems.BoardData.StoryAssetsData();
            HashSet<string> characterIds = new HashSet<string>();
            HashSet<string> objectIds = new HashSet<string>();
            if (kind == MiniGameOptionKind.Character) characterIds.Add(id);
            else objectIds.Add(id);
            AddInnerObjects(before, characterIds, objectIds);

            // Without their copies, so they are copied again
            BoardItems.BoardData.StoryAssetsData without = new BoardItems.BoardData.StoryAssetsData {
                characters = new Dictionary<string, BoardItems.BoardData.StoryCharacterAsset>(before.characters),
                so = new Dictionary<string, BoardItems.BoardData.StoryObjectAsset>(before.so)
            };
            foreach (string c in characterIds) without.characters.Remove(c);
            foreach (string o in objectIds) without.so.Remove(o);
            ForgetOthersLoaded(characterIds, objectIds);

            BoardItems.StoryAssets.LoadMissing(config.CharacterIds(), config.ObjectIds(), without, () => {
                refreshing = false;
                Events.OnLoading(false);
                if (config == null) return; // closed meanwhile
                BoardItems.BoardData.StoryAssetsData after =
                    BoardItems.StoryAssets.Build(config.CharacterIds(), config.ObjectIds(), without, true);
                bool changed = Differs(before, after, characterIds, objectIds);
                if (changed) {
                    config.works = after;
                    Changed(true);
                }
                OnWorkRefreshed?.Invoke(changed);
            });
            return true;
        }

        // The objects inside these works, as their copies have them (and the ones inside those)
        static void AddInnerObjects(BoardItems.BoardData.StoryAssetsData copies, HashSet<string> characterIds,
                                    HashSet<string> objectIds) {
            Queue<string> pending = new Queue<string>();
            void Add(IEnumerable<BoardItems.BoardData.ServerIData> items) {
                if (items == null) return;
                foreach (BoardItems.BoardData.ServerIData item in items)
                    if (!string.IsNullOrEmpty(item?.soID) && objectIds.Add(item.soID))
                        pending.Enqueue(item.soID);
            }
            foreach (string c in characterIds)
                if (copies.characters.TryGetValue(c, out BoardItems.BoardData.StoryCharacterAsset asset))
                    Add(asset.data?.items);
            foreach (string o in objectIds)
                pending.Enqueue(o);
            while (pending.Count > 0)
                if (copies.so.TryGetValue(pending.Dequeue(), out BoardItems.BoardData.StoryObjectAsset asset))
                    Add(asset.data?.items);
        }

        // What this session keeps of the works of other artists is dropped, so they are read again. The ones of the
        // artist are kept: this session has them as they were last saved
        static void ForgetOthersLoaded(HashSet<string> characterIds, HashSet<string> objectIds) {
            BoardItems.CharactersData characters = Data.Instance.charactersData;
            foreach (string c in characterIds)
                if (characters.GetUserCharacter(c) == null)
                    characters.othersCharacters?.RemoveAll(x => x.id == c);
            BoardItems.SObjectsData objects = Data.Instance.sObjectsData;
            foreach (string o in objectIds)
                if (objects.GetSO(o) == null)
                    objects.othersData?.RemoveAll(x => x.id == o);
        }

        // The content of these works (or of the objects now inside them) is not the same in both
        static bool Differs(BoardItems.BoardData.StoryAssetsData before, BoardItems.BoardData.StoryAssetsData after,
                            HashSet<string> characterIds, HashSet<string> objectIds) {
            foreach (string c in characterIds)
                if (!SameData(CopyData(before.characters, c), CopyData(after.characters, c)))
                    return true;
            foreach (string o in objectIds)
                if (!SameData(CopyData(before.so, o), CopyData(after.so, o)))
                    return true;
            // Objects that are inside them now and were not before
            HashSet<string> innerNow = new HashSet<string>(objectIds);
            AddInnerObjects(after, characterIds, innerNow);
            return !innerNow.SetEquals(objectIds);
        }

        static object CopyData(Dictionary<string, BoardItems.BoardData.StoryCharacterAsset> assets, string id) =>
            assets.TryGetValue(id, out BoardItems.BoardData.StoryCharacterAsset a) ? a?.data : null;

        static object CopyData(Dictionary<string, BoardItems.BoardData.StoryObjectAsset> assets, string id) =>
            assets.TryGetValue(id, out BoardItems.BoardData.StoryObjectAsset a) ? a?.data : null;

        static bool SameData(object a, object b) {
            if (a == null || b == null) return a == b;
            return Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JToken.FromObject(a),
                Newtonsoft.Json.Linq.JToken.FromObject(b));
        }

        public bool AddParallaxObject(string workId) {
            if (ParallaxObjects() == null || string.IsNullOrEmpty(workId)) return false;
            config.parallaxObjectIds.Add(workId);
            Changed(true);
            return true;
        }

        // workId: the one the page shows there. Another one: the list changed meanwhile, nothing is removed
        public bool RemoveParallaxObject(int index, string workId) {
            List<string> objects = ParallaxObjects();
            if (objects == null || index < 0 || index >= objects.Count || objects[index] != workId) return false;
            config.parallaxObjectIds.RemoveAt(index);
            Changed(true);
            return true;
        }

        // --- Preview ---

        // Over the empty panel of the prefab: shown and hidden with it
        void CreatePreview() {
            GameObject view = new GameObject("Preview", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            view.layer = panel.layer;
            view.transform.SetParent(panel.transform, false);
            AspectRatioFitter fitter = view.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = 1;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            preview = view.GetComponent<RawImage>();
            if (GameScreen != null) previewUI = GameScreen.CopyUI((RectTransform)panel.transform);
        }

        // Several changes in a row restart the preview once
        void SchedulePreview() {
            if (!isOpen || pendingPreview != null) return;
            pendingPreview = StartCoroutine(PreviewNextFrame());
        }

        IEnumerator PreviewNextFrame() {
            yield return null;
            pendingPreview = null;
            StartPreview();
        }

        public void RestartPreview() {
            if (isOpen) StartPreview();
        }

        void StartPreview() {
            if (restarting != null) {
                StopCoroutine(restarting);
                restarting = null;
            }
            Game.Stop();
            Stage.Clear();
            Stage.ResetBackgroundColor();
            Stage.SetRendering(true);
            Game.Apply(config);
            previewUI?.ShowPlaying(); // before the game starts: it says its first score
            Game.Init(Stage, GameScreen.GetCharacterId());
            Game.Play();
        }

        void OnPreviewPointsWon(int points, Vector3 worldPosition) {
            if (isOpen)
                MiniGamePointsPopup.Spawn(pointsPopupPrefab, preview, Stage.Cam, worldPosition, points,
                    config?.uiBackgroundColor, config?.uiFontColor, config?.uiFont);
        }

        void OnPreviewScoreChanged(int score) {
            previewUI?.ShowScore(score);
        }

        void OnPreviewFinished(int score) {
            if (!isOpen) return;
            previewUI?.ShowFinished(Game.Won);
            restarting = StartCoroutine(RestartAfterDelay());
        }

        IEnumerator RestartAfterDelay() {
            yield return new WaitForSeconds(restartDelay);
            restarting = null;
            StartPreview();
        }

        // --- Thumbnail ---

        // Takes the thumbnail from what the preview shows now
        public void TakeThumbnail() {
            UseThumbnail(Capture());
        }

        void UseThumbnail(Texture2D tex) {
            if (tex != null) {
                newThumb = tex;
                MarkChanged();
            }
            OnThumbnailTaken?.Invoke(tex);
        }

        // Takes the thumbnail of the splash story (the one saved with the story) as the thumbnail of the game. Nothing
        // without a splash, or when its thumbnail can not be loaded
        public void UseSplashThumbnail() {
            string splashId = config?.splashStoryId;
            if (string.IsNullOrEmpty(splashId)) {
                Debug.LogWarning("[MiniGameEditor] No splash story to take the thumbnail from");
                UseThumbnail(null);
                return;
            }
            MiniGameStoryThumb.Load(splashId, tex => {
                // The splash changed while it loaded: that one is not the splash any more
                if (config == null || config.splashStoryId != splashId) {
                    UseThumbnail(null);
                    return;
                }
                if (tex == null)
                    Debug.LogWarning("[MiniGameEditor] The splash story has no thumbnail: " + splashId);
                UseThumbnail(tex != null ? ToThumbnail(tex) : null);
            });
        }

        // A copy of a picture with the size of the thumbnails: cut in its center to their shape (not stretched).
        // The picture itself is not changed (it is the one of the story)
        static Texture2D ToThumbnail(Texture2D source) {
            Vector2Int size = Data.Instance.charactersData.ThumbSize;
            int width = source.width, height = source.height;
            int cutWidth = width, cutHeight = height;
            if (size.x > 0 && size.y > 0) {
                float aspect = (float)size.x / size.y;
                if ((float)width / height > aspect) cutWidth = Mathf.RoundToInt(height * aspect);
                else cutHeight = Mathf.RoundToInt(width / aspect);
            }
            Texture2D cut = new Texture2D(cutWidth, cutHeight, TextureFormat.RGB24, false);
            try {
                cut.SetPixels(source.GetPixels((width - cutWidth) / 2, (height - cutHeight) / 2, cutWidth, cutHeight));
            } catch (UnityException e) {
                // A texture that can not be read from the CPU: copied through the GPU instead (stretched)
                Debug.LogWarning("[MiniGameEditor] The thumbnail of the splash can not be read, scaled instead: " + e.Message);
                Destroy(cut);
                return size.x > 0 && size.y > 0 ? TextureUtils.GPUScaleTexture(source, size.x, size.y) : null;
            }
            cut.Apply();
            if (size.x <= 0 || size.y <= 0 || (cutWidth == size.x && cutHeight == size.y))
                return cut;
            Texture2D thumb = TextureUtils.GPUScaleTexture(cut, size.x, size.y);
            Destroy(cut);
            return thumb;
        }

        Texture2D Capture() {
            RenderTexture rt = preview != null ? preview.texture as RenderTexture : null;
            if (rt == null) {
                Debug.LogWarning("[MiniGameEditor] Nothing to take the thumbnail from");
                return null;
            }
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D full = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            full.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            full.Apply();
            RenderTexture.active = previous;
            Vector2Int size = Data.Instance.charactersData.ThumbSize;
            if (size.x <= 0 || size.y <= 0)
                return full;
            Texture2D thumb = TextureUtils.GPUScaleTexture(full, size.x, size.y);
            Destroy(full);
            return thumb;
        }

        // --- Saving ---

        // name empty: the default one. False: it is already being saved
        public bool Save(string name, bool isPublic) {
            if (saving || config == null) return false;
            name = string.IsNullOrWhiteSpace(name) ? defaultName : name.Trim();
            // A new minigame or a copy needs its own thumbnail: without one, it is taken from the preview now
            if (newThumb == null && (meta == null || IsCopy))
                newThumb = Capture();

            saving = true;
            Events.OnLoading(true);
            // First the stories: the ones of other users become new stories of the user, and the minigame saves their ids
            MiniGameStoryReplacer.Apply(this, openedConfig, config, storiesDone => {
                if (!storiesDone)
                    Events.OnPopupTopSignalText("No se pudieron actualizar todas las historias");
                SaveConfig(name, isPublic);
            });
            return true;
        }

        void SaveConfig(string name, bool isPublic) {
            MiniGamesData.Save(meta, name, isPublic, config, newThumb, saved => {
                saving = false;
                Events.OnLoading(false);
                if (saved == null) {
                    OnFailed?.Invoke("No se pudo guardar el juego");
                    Events.OnPopupTopSignalText("No se pudo guardar el juego");
                    return;
                }
                meta = saved;
                openedConfig = config.Clone();
                newThumb = null;
                UIManager.Instance.hasUnsavedChanges = false;
                Events.OnPopupTopSignalText("Juego guardado");
                OnSaved?.Invoke(saved);
            });
        }
    }
}
