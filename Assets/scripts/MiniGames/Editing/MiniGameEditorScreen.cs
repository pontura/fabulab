using System;
using System.Collections;
using System.Collections.Generic;
using Common.UI;
using TMPro;
using UI;
using UI.MainApp;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Editing
{
    // Screen to edit a minigame (UIManager.screenType.MiniGameEditor): its name, background, main character,
    // obstacles (characters doing an action), objects of the parallax, intro story and final story, with a preview
    // where it can be played and a button to take its thumbnail from it.
    // Saving a minigame of another user makes a copy in the account of the user (MiniGamesData.Save).
    // Opened by WebEditorController (?type=minigame&id=<id>). The views are optional: the prefab assigns the ones it has
    public class MiniGameEditorScreen : MainScreen
    {
        [Tooltip("Gives the game and the stage of the preview. Empty: the one of the scene")]
        [SerializeField] MiniGameScreen miniGameScreen;
        [SerializeField] TabController tabController;
        [Header("Preview")]
        [Tooltip("Shows the game. Required")]
        [SerializeField] RawImage preview;
        [Tooltip("Plays it again from the start")]
        [SerializeField] Button restartButton;
        [Tooltip("Seconds after losing before the preview starts again")]
        [SerializeField] float restartDelay = 1.5f;
        [Tooltip("Optional: shown over the preview every time points are won (not the ones of the distance), ex: \"+50\"")]
        [SerializeField] MiniGamePointsPopup pointsPopupPrefab;

        [Header("Name and thumbnail")]
        [SerializeField] TMP_InputField nameField;
        [SerializeField] Toggle publicToggle;
        [Tooltip("Takes the thumbnail from the preview")]
        [SerializeField] Button thumbnailButton;
        [Tooltip("Optional: takes the thumbnail of the splash story as the thumbnail of the game (not interactable " +
                 "without a splash)")]
        [SerializeField] Button splashThumbnailButton;
        [Tooltip("Shows the thumbnail")]
        [SerializeField] RawImage thumbnailView;
        [SerializeField] string defaultName = "Mi juego";

        [Header("Parts")]
        [Tooltip("The background that loops during the whole level")]
        [SerializeField] MiniGameEditorSlot backgroundSlot;
        [Tooltip("Background shown once at the start of the level (optional)")]
        [SerializeField] MiniGameEditorSlot startBackgroundSlot;
        [Tooltip("Background shown at the end of the level: reaching its center ends the game (optional)")]
        [SerializeField] MiniGameEditorSlot endBackgroundSlot;
        [Tooltip("Optional: what is hidden with the start background, for the games of one background " +
                 "(MiniGame.UsesStartEndBackgrounds), ex: the slot and its title. Empty: the slot")]
        [SerializeField] GameObject startBackgroundSection;
        [Tooltip("Optional: the same for the end background. Empty: the slot")]
        [SerializeField] GameObject endBackgroundSection;
        [Tooltip("The objects of the background (tab of the backgrounds), shown only for the mechanics that use them")]
        [SerializeField] MiniGameEditorList parallaxList;
        [Tooltip("What is hidden with the parallax list when the mechanic doesn't use it (ex: its title line)")]
        [SerializeField] GameObject[] parallaxExtras = new GameObject[0];
        [Tooltip("Story of the poster (Splash), shown with PLAY")]
        [SerializeField] MiniGameEditorSlot splashSlot;
        [SerializeField] MiniGameEditorSlot introSlot;
        [Tooltip("Story played after losing")]
        [SerializeField] MiniGameEditorSlot outroSlot;
        [Tooltip("Story played after reaching the end of the level")]
        [SerializeField] MiniGameEditorSlot winSlot;
        [Tooltip("Required if there are slots or lists")]
        [SerializeField] MiniGameEditorPicker picker;

        [Header("Tab \"Juego\": made from the parts the mechanic describes (MiniGame.DescribeParts)")]
        [Tooltip("Template of a part with one character or object: a MiniGameEditorSlot (its label shows the title " +
                 "of the part; its second button leaves it empty). The copies go in its same parent, in the order of " +
                 "the mechanic. It is hidden")]
        [SerializeField] GameObject slotPartTemplate;

        [Header("Settings")]
        [Tooltip("Template of a setting (title + field): one copy of it per setting (ex: the length of the level), " +
                 "in its same parent. The template itself is hidden")]
        [SerializeField] MinigameEditorSetting settingTemplate;

        [Header("Save")]
        [Tooltip("Only saves: the editor stays open")]
        [SerializeField] Button saveButton;
        [Tooltip("Leaves the editor (asks first if there are changes not saved). Empty: made at runtime as a copy of " +
                 "the restart button, next to the save button")]
        [SerializeField] Button closeButton;
        [SerializeField] string closeLabel = "CERRAR";
        [Tooltip("Shown when the minigame is of another user: saving makes a copy")]
        [SerializeField] GameObject copyNotice;

        // The minigame being edited (the originals of Fabulab are uploaded from the Unity editor, see MiniGame)
        MiniGameMetaData meta;
        MiniGameConfig config;
        // The config as it was opened: saving changes the main character and the backgrounds that were replaced in the
        // stories too (MiniGameStoryReplacer)
        MiniGameConfig openedConfig;
        Texture2D newThumb;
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
            if (restartButton != null) restartButton.onClick.AddListener(RestartPreview);
            if (thumbnailButton != null) thumbnailButton.onClick.AddListener(TakeThumbnail);
            if (splashThumbnailButton != null) splashThumbnailButton.onClick.AddListener(UseSplashThumbnail);
            if (saveButton != null) saveButton.onClick.AddListener(Save);
            if (closeButton == null) closeButton = MakeCloseButton();
            if (closeButton != null) closeButton.onClick.AddListener(CloseEditor);
            if (nameField != null) nameField.onValueChanged.AddListener(_ => MarkChanged());
            if (publicToggle != null) publicToggle.onValueChanged.AddListener(_ => MarkChanged());

            // The 3 backgrounds (start, loop and end) work the same way
            SetUpBackgroundSlot(backgroundSlot, "Fondo", () => config.backgroundId, id => config.backgroundId = id);
            SetUpBackgroundSlot(startBackgroundSlot, "Fondo de inicio", () => config.startBackgroundId, id => config.startBackgroundId = id);
            SetUpBackgroundSlot(endBackgroundSlot, "Fondo de final", () => config.endBackgroundId, id => config.endBackgroundId = id);
            CreateSettings();
            if (splashSlot != null) {
                const string splashTitle = "Splash";
                splashSlot.UseCreate();
                splashSlot.OnPick += () => Pick(MiniGameOptionKind.Story, splashTitle, o => { config.splashStoryId = o.id; Changed(false); });
                splashSlot.OnCreate += () => Create(MiniGameOptionKind.Story, id => { config.splashStoryId = id; return false; }, splashTitle);
                splashSlot.OnEdit += () => Edit(MiniGameOptionKind.Story, config.splashStoryId, id => { config.splashStoryId = id; return false; }, splashTitle);
                splashSlot.OnDuplicate += () => Duplicate(MiniGameOptionKind.Story, config.splashStoryId, id => { config.splashStoryId = id; return false; }, splashTitle);
            }
            if (introSlot != null) {
                introSlot.UseCreate();
                introSlot.OnPick += () => Pick(MiniGameOptionKind.Story, "Historia de intro", o => { config.introStoryId = o.id; Changed(false); });
                introSlot.OnCreate += () => Create(MiniGameOptionKind.Story, id => { config.introStoryId = id; return false; });
            }
            if (outroSlot != null) {
                outroSlot.UseCreate();
                outroSlot.OnPick += () => Pick(MiniGameOptionKind.Story, "Historia de game over", o => { config.outroStoryId = o.id; Changed(false); });
                outroSlot.OnCreate += () => Create(MiniGameOptionKind.Story, id => { config.outroStoryId = id; return false; });
            }
            if (winSlot != null) {
                winSlot.UseCreate();
                winSlot.OnPick += () => Pick(MiniGameOptionKind.Story, "Historia de game win", o => { config.winStoryId = o.id; Changed(false); });
                winSlot.OnCreate += () => Create(MiniGameOptionKind.Story, id => { config.winStoryId = id; return false; });
                winSlot.OnEdit += () => Edit(MiniGameOptionKind.Story, config.winStoryId, id => { config.winStoryId = id; return false; });
            }
            // Edit: opens the work in its editor. An own one is edited as it is; one of another user is saved as a new
            // one of the user. Either way it gets the tag "minigame" and the minigame uses the saved one
            if (introSlot != null)
                introSlot.OnEdit += () => Edit(MiniGameOptionKind.Story, config.introStoryId, id => { config.introStoryId = id; return false; });
            if (outroSlot != null)
                outroSlot.OnEdit += () => Edit(MiniGameOptionKind.Story, config.outroStoryId, id => { config.outroStoryId = id; return false; });
            // Duplicate: edits a copy (a new story of the user), the minigame uses it once saved
            if (introSlot != null)
                introSlot.OnDuplicate += () => Duplicate(MiniGameOptionKind.Story, config.introStoryId, id => { config.introStoryId = id; return false; }, "Historia de intro");
            if (outroSlot != null)
                outroSlot.OnDuplicate += () => Duplicate(MiniGameOptionKind.Story, config.outroStoryId, id => { config.outroStoryId = id; return false; }, "Historia de game over");
            if (winSlot != null)
                winSlot.OnDuplicate += () => Duplicate(MiniGameOptionKind.Story, config.winStoryId, id => { config.winStoryId = id; return false; }, "Historia de game win");
            // Delete: the minigame goes on without that story (the story itself is kept)
            if (splashSlot != null) splashSlot.OnClear += () => { config.splashStoryId = null; Changed(false); };
            if (introSlot != null) introSlot.OnClear += () => { config.introStoryId = null; Changed(false); };
            if (outroSlot != null) outroSlot.OnClear += () => { config.outroStoryId = null; Changed(false); };
            if (winSlot != null) winSlot.OnClear += () => { config.winStoryId = null; Changed(false); };

            if (slotPartTemplate != null) slotPartTemplate.SetActive(false);
            if (parallaxList != null)
                parallaxList.OnAdd += () => Pick(MiniGameOptionKind.Object, "Objeto del fondo", o => {
                    config.parallaxObjectIds.Add(o.id);
                    Changed(true);
                });
                tabController.Init(OnTabClicked, 0);
        }
        [SerializeField] private GameObject charactersScreen;
        [SerializeField] private GameObject backgroundsScreen;
        [SerializeField] private GameObject StoriesScreen;
        [SerializeField] private GameObject SettingsScreen;

        private void OnTabClicked(int obj)
        {
            charactersScreen.SetActive(obj == 0);
            backgroundsScreen.SetActive(obj == 1);
            StoriesScreen.SetActive(obj == 2);
            SettingsScreen.SetActive(obj == 3);
        }

        // A background of the minigame: it is changed for another one (picker) or edited (an own one is edited as it
        // is; one of another user is saved as a copy of the user with the tag "minigame", see Edit). It is only
        // created from scratch when it has none

        void SetUpBackgroundSlot(MiniGameEditorSlot slot, string title, Func<string> get, Action<string> set) {
            if (slot == null) return;
            slot.UseCreateWhenEmpty();
            slot.OnPick += () => Pick(MiniGameOptionKind.Background, title, o => { set(o.id); Changed(true); });
            // Delete: the minigame goes on without that background (the background itself is kept)
            slot.OnClear += () => { set(null); Changed(true); };
            slot.OnEdit += () => Edit(MiniGameOptionKind.Background, get(), id => { set(id); return true; }, title);
            slot.OnDuplicate += () => Duplicate(MiniGameOptionKind.Background, get(), id => { set(id); return true; }, title);
            slot.OnCreate += () => {
                if (string.IsNullOrEmpty(get()))
                    Create(MiniGameOptionKind.Background, id => { set(id); return true; }, title);
            };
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
                MiniGamesData.LoadThumb(loadedMeta, tex => {
                    loadedMeta.thumb = tex;
                    if (meta == loadedMeta) ShowThumbnail();
                });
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
            ShowOfficialValues();
            CreateParts();
            newThumb = null;
            if (nameField != null) nameField.SetTextWithoutNotify(meta != null && !string.IsNullOrEmpty(meta.name) ? meta.name : defaultName);
            if (publicToggle != null) publicToggle.SetIsOnWithoutNotify(meta == null || meta.isPublic);
            if (copyNotice != null) copyNotice.SetActive(IsCopy);
            UIManager.Instance.boardUI.SetEditingType(BoardUI.editingTypes.NONE);
            Events.ShowScreen(UIManager.screenType.MiniGameEditor);
            UIManager.Instance.hasUnsavedChanges = false;
        }

        // --- The tab "Juego" of the mechanic ---

        // One part of the tab: its copy of a template, and how it shows the config now
        class Part
        {
            public GameObject root;
            public Action refresh;
        }

        readonly List<Part> parts = new List<Part>();

        // Made again on each opening, from what the mechanic describes (they read and write that config)
        void CreateParts() {
            foreach (Part part in parts)
                Destroy(part.root);
            parts.Clear();
            bool parallax = Game != null && Game.UsesParallax;
            if (parallaxList != null) parallaxList.gameObject.SetActive(parallax);
            foreach (GameObject go in parallaxExtras)
                if (go != null) go.SetActive(parallax);
            if (Game != null && config != null)
                Game.DescribeParts(config, new MechanicParts(this));
        }

        void RefreshParts() {
            foreach (Part part in parts)
                part.refresh?.Invoke();
        }

        // A copy of the template, after the parts already made (in the content of the tab), with its title in the
        // label of its slot
        GameObject NewPart(string title, out MiniGameEditorSlot slot) {
            slot = null;
            if (slotPartTemplate == null) {
                Debug.LogWarning("[MiniGameEditor] No Slot Part Template: \"" + title + "\" can't be edited");
                return null;
            }
            GameObject root = Instantiate(slotPartTemplate, slotPartTemplate.transform.parent);
            root.name = "Part_" + title;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            slot = root.GetComponentInChildren<MiniGameEditorSlot>(true);
            if (slot != null) slot.SetTitle(title);
            return root;
        }

        void AddSlotPart(MiniGameOptionKind kind, string title, Func<string> get, Action<string> set, bool clearable) {
            GameObject root = NewPart(title, out MiniGameEditorSlot slot);
            if (root == null) return;
            parts.Add(new Part { root = root, refresh = () => slot?.Show(MiniGameEditorOptions.Find(kind, get())) });
            if (slot == null) return;
            slot.SetClearable(clearable);
            slot.OnPick += () => Pick(kind, title, o => { set(o.id); Changed(true); });
            slot.OnClear += () => { set(null); Changed(true); };
            // Edit: opens the work in its editor. An own one is edited as it is; one of another user is saved as a new
            // one of the user. Either way it gets the tag "minigame" and the minigame uses the saved one
            slot.OnEdit += () => Edit(kind, get(), id => { set(id); return true; }, title);
            slot.OnDuplicate += () => Duplicate(kind, get(), id => { set(id); return true; }, title);
        }

        // A character or an object: the picker shows both, and what is picked tells which one it is
        void AddFigurePart(string title, Func<string> get, Func<bool> getIsObject, Action<string, bool> set, bool clearable) {
            GameObject root = NewPart(title, out MiniGameEditorSlot slot);
            if (root == null) return;
            MiniGameOptionKind KindNow() => getIsObject() ? MiniGameOptionKind.Object : MiniGameOptionKind.Character;
            parts.Add(new Part { root = root, refresh = () => slot?.Show(MiniGameEditorOptions.Find(KindNow(), get())) });
            if (slot == null) return;
            slot.SetClearable(clearable);
            slot.OnPick += () => Pick(MiniGameOptionKind.Figure, title, o => {
                set(o.id, o.kind == MiniGameOptionKind.Object);
                Changed(true);
            });
            slot.OnClear += () => { set(null, false); Changed(true); };
            // Edited (or duplicated) as what it is now: the saved one is of that same kind
            slot.OnEdit += () => {
                MiniGameOptionKind kind = KindNow();
                Edit(kind, get(), id => { set(id, kind == MiniGameOptionKind.Object); return true; }, title);
            };
            slot.OnDuplicate += () => {
                MiniGameOptionKind kind = KindNow();
                Duplicate(kind, get(), id => { set(id, kind == MiniGameOptionKind.Object); return true; }, title);
            };
        }

        // What the mechanics use to describe the tab (MiniGame.DescribeParts)
        class MechanicParts : IMiniGameParts
        {
            readonly MiniGameEditorScreen editor;

            public MechanicParts(MiniGameEditorScreen editor) {
                this.editor = editor;
            }

            public void Character(string title, Func<string> get, Action<string> set, bool clearable = false) {
                editor.AddSlotPart(MiniGameOptionKind.Character, title, get, set, clearable);
            }

            public void Object(string title, Func<string> get, Action<string> set, bool clearable = true) {
                editor.AddSlotPart(MiniGameOptionKind.Object, title, get, set, clearable);
            }

            public void Figure(string title, Func<string> get, Func<bool> getIsObject, Action<string, bool> set, bool clearable = true) {
                editor.AddFigurePart(title, get, getIsObject, set, clearable);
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
            if (Game == null || Stage == null) {
                Debug.LogError("[MiniGameEditor] The scene has no MiniGameScreen with a game and a stage");
                return;
            }
            Game.OnFinished += OnPreviewFinished;
            Game.OnPointsWon += OnPreviewPointsWon;
           // MiniGameScreen.KeepSquare(preview);
            Stage.Open(preview);
            ApplyUIColors();
            ShowAnimationSettings();
            RefreshAll();
            StartPreview();
        }

        void Close() {
            isOpen = false;
            StopAllCoroutines();
            restarting = null;
            pendingPreview = null;
            if (picker != null) picker.Close();
            if (Game != null) {
                Game.OnFinished -= OnPreviewFinished;
                Game.OnPointsWon -= OnPreviewPointsWon;
                Game.Stop();
            }
            if (Stage != null) Stage.Close();
            Show(false);
        }

        public override void OnDestroyed() {
            if (isOpen && Stage != null)
                Stage.Close();
        }

        // --- Editing ---

        void Pick(MiniGameOptionKind kind, string title, Action<MiniGameOption> onPick) {
            if (picker != null)
                picker.Open(kind, title, onPick);
        }

        // --- Creating a story or a background for the minigame ---

        // Assigns the work created to the minigame. Returns whether the preview shows it
        Func<string, bool> creating;
        // The minigame had changes not saved before going to create
        bool changedBeforeCreating;

        // Opens the editor of a new story or background, that gets the tag "minigame". Leaving it comes back here
        // title: of the part of the minigame, the name of the work if it is saved without one (MiniGameCreation.DefaultName)
        void Create(MiniGameOptionKind kind, Func<string, bool> assign, string title = null) {
            if (creating != null) return;
            Events.OnLoading(true);
            MiniGameCreation.GetTagId(tagId => {
                Events.OnLoading(false);
                if (string.IsNullOrEmpty(tagId)) {
                    Events.OnPopupTopSignalText("No se pudo crear");
                    return;
                }
                creating = assign;
                changedBeforeCreating = UIManager.Instance.hasUnsavedChanges;
                MiniGameCreation.Begin(kind, tagId, title);
                UIManager.Instance.CreateSelected(kind == MiniGameOptionKind.Story ? 1 : 4, true);
            });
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
        }

        // affectsPreview: the game shows it (the stories are only played in the real game)
        void Changed(bool affectsPreview) {
            MarkChanged();
            RefreshAll();
            if (affectsPreview)
                SchedulePreview();
        }

        void MarkChanged() {
            UIManager.Instance.hasUnsavedChanges = true;
        }

        void RefreshAll() {
            if (config == null) return;
            if (backgroundSlot != null) backgroundSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Background, config.backgroundId));
            if (startBackgroundSlot != null) startBackgroundSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Background, config.startBackgroundId));
            if (endBackgroundSlot != null) endBackgroundSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Background, config.endBackgroundId));
            ShowSettings();
            if (splashSlot != null) splashSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Story, config.splashStoryId));
            if (introSlot != null) introSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Story, config.introStoryId));
            if (outroSlot != null) outroSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Story, config.outroStoryId));
            if (winSlot != null) winSlot.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Story, config.winStoryId));
            RefreshParts();
            if (parallaxList != null)
                parallaxList.Show(config.parallaxObjectIds.Count, (item, i) => {
                    item.Show(MiniGameEditorOptions.Find(MiniGameOptionKind.Object, config.parallaxObjectIds[i]));
                    item.OnRemove += () => { config.parallaxObjectIds.RemoveAt(i); Changed(true); };
                    item.OnEdit += () => Edit(MiniGameOptionKind.Object, config.parallaxObjectIds[i], id => {
                        if (i < config.parallaxObjectIds.Count) config.parallaxObjectIds[i] = id;
                        return true;
                    }, "Objeto del fondo");
                });
            ShowThumbnail();
            if (splashThumbnailButton != null)
                splashThumbnailButton.interactable = !string.IsNullOrEmpty(config.splashStoryId);
        }

        // --- Settings (values of the minigame edited as text: numbers, etc) ---

        // A setting: shows a value of the config as text and sets it back from the text edited
        class Setting
        {
            public MinigameEditorSetting view;
            public string title;
            public Func<string> get;
            public Action<string> set;
            // How a value of get is shown in the title (ex: the label of a choice). Null: as it is
            public Func<string, string> display;

            public string Display(string value) => display != null ? display(value) : value;
        }

        // The label of each value (the values and labels of a list), for the titles
        static Func<string, string> LabelOf(IList<string> values, IList<string> labels) {
            return value => {
                int i = values.IndexOf(value ?? "");
                return i >= 0 && i < labels.Count ? labels[i] : value;
            };
        }

        readonly List<Setting> settings = new List<Setting>();
        // The ones of the game design of the mechanic being edited (MiniGame.DescribeSettings): made again when a
        // minigame opens, in their own place after the length of the level
        readonly List<Setting> mechanicSettings = new List<Setting>();
        // The animations of the characters: hidden for the mechanics without characters (MiniGame.UsesCharacterAnims)
        readonly List<Setting> animationSettings = new List<Setting>();
        // The expressions of the main character: hidden for the mechanics without one (MiniGame.UsesHeroEmotions)
        readonly List<Setting> emotionSettings = new List<Setting>();
        Setting levelDurationSetting;

        // One copy of the template per setting. The ones every mechanic has are here; the game design of each one is
        // added by the mechanic (CreateMechanicSettings)
        void CreateSettings() {
            if (settingTemplate == null) return;
            settingTemplate.gameObject.SetActive(false);

            levelDurationSetting = AddNumberSetting("Duración del nivel (segundos, 0 = infinito)",
                () => config.levelDuration, v => config.levelDuration = Mathf.Max(0, v), affectsPreview: true);
            AddNumberSetting("Escala del personaje principal (1 = normal)",
                () => config.playerScale, v => { if (v > 0) config.playerScale = v; }, affectsPreview: true);
            AddNumberSetting("Escala de los personajes (1 = normal)",
                () => config.charactersScale, v => { if (v > 0) config.charactersScale = v; }, affectsPreview: true);
            // The obstacles list shows it in the objects without a scale of their own: refreshed when it changes
            AddNumberSetting("Escala de los objetos (1 = normal)",
                () => config.objectsScale, v => { if (v > 0 && !Mathf.Approximately(v, config.objectsScale)) { config.objectsScale = v; RefreshAll(); } },
                affectsPreview: true);
            animationSettings.Add(AddAnimationSetting("Animación por defecto de los personajes", "Caminar",
                () => config.charactersAnim, v => config.charactersAnim = v));
            animationSettings.Add(AddAnimationSetting("Animación al chocar", "Choque",
                () => config.playerHitAnim, v => config.playerHitAnim = v));
            animationSettings.Add(AddAnimationSetting("Animación de los personajes chocados", "Quieto",
                () => config.characterHitAnim, v => config.characterHitAnim = v));
            animationSettings.Add(AddAnimationSetting("Animación de los otros personajes cuando el principal choca", "Siguen igual",
                () => config.othersOnCrashAnim, v => config.othersOnCrashAnim = v));
            emotionSettings.Add(AddEmotionSetting("Emoción del personaje principal al hacer algo bien", MiniGame.DefaultHappy,
                () => config.happyEmotion, v => config.happyEmotion = v));
            emotionSettings.Add(AddEmotionSetting("Emoción del personaje principal al hacer algo mal", MiniGame.DefaultSad,
                () => config.sadEmotion, v => config.sadEmotion = v));
            AddColorSetting("Color de fondo de la UI",
                () => config.uiBackgroundColor, v => config.uiBackgroundColor = v);
            AddColorSetting("Color del texto de la UI",
                () => config.uiFontColor, v => config.uiFontColor = v);
            AddFontSetting("Fuente de la UI", () => config.uiFont, v => config.uiFont = v);
            AddBackgroundLightSetting("Luz del fondo", () => config.backgroundLight, v => config.backgroundLight = v);
        }

        // The light over the background, like the one of the stories (the palettes of BackgroundLighting): darker,
        // lighter, warm or cold, saved as "<palette>:<step>". The first option is none (saved empty)
        void AddBackgroundLightSetting(string title, Func<string> get, Action<string> set) {
            List<string> values = new List<string>();
            List<string> labels = new List<string>();
            MiniGameBackgroundLight.GetChoices(MiniGameBackgroundLight.Lighting(Stage), "Normal", values, labels);
            AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    return true;
                },
                affectsPreview: true,
                init: (view, onChanged) => view.InitChoice(title, labels, values, "", onChanged),
                display: LabelOf(values, labels));
        }

        // The font of every text of the UI: one of FontAssets (the ones of the balloons of the stories), saved by its id
        // as text. The first option keeps the ones of the prefab (saved empty). The containers of this screen change at
        // once; the preview, the next time points are won
        void AddFontSetting(string title, Func<string> get, Action<string> set) {
            List<string> values = new List<string> { "" };
            List<string> labels = new List<string> { UIPaletteColors.DefaultLabel };
            MinigameUIContainer.GetChoices(values, labels);
            // The dropdown says fontSampleText in each font (as the one of the balloons, EditFieldUI); the names are
            // kept for the texts that show the value
            List<string> optionLabels = new List<string> { UIPaletteColors.DefaultLabel };
            List<TMP_FontAsset> optionFonts = new List<TMP_FontAsset> { null };
            for (int i = 1; i < values.Count; i++) {
                optionLabels.Add(fontSampleText);
                optionFonts.Add(MinigameUIContainer.GetFont(values[i]));
            }
            AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    ApplyUIColors();
                    return true;
                },
                affectsPreview: false,
                init: (view, onChanged) => {
                    view.InitChoice(title, optionLabels, values, "", onChanged);
                    view.SetOptionFonts(optionFonts);
                },
                display: LabelOf(values, labels));
        }

        [Tooltip("Text of every option of the font setting, written in its font")]
        [SerializeField] string fontSampleText = "Hola";

        // A color of the UI (UIPaletteColors), saved by its name. The first option keeps the one of the prefab (saved
        // empty). The preview shows it the next time points are won; the containers of this screen, at once
        void AddColorSetting(string title, Func<string> get, Action<string> set) {
            // Each color is shown as its swatch (the dropdown of the template needs its Caption Image and Item Image)
            List<TMPro.TMP_Dropdown.OptionData> options = UIPaletteColors.Options(UIPaletteColors.DefaultLabel, colorSwatch, out List<string> values);
            AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    ApplyUIColors();
                    return true;
                },
                affectsPreview: false,
                init: (view, onChanged) => view.InitChoice(title, options, values, "", onChanged),
                display: LabelOf(values, options.ConvertAll(o => o.text)));
        }

        [Tooltip("Optional: the image of each color in the color settings, tinted with it (empty: a square)")]
        [SerializeField] Sprite colorSwatch;

        // The MinigameUIContainer of this screen, with the colors of the minigame being edited
        void ApplyUIColors() {
            if (config != null)
                MinigameUIContainer.ApplyAll(this, config.uiBackgroundColor, config.uiFontColor, config.uiFont);
        }

        // An animation of the characters (CharacterAnimsManager.all), saved by the name of its clip.
        // The first option is the default one (saved empty)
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
            return AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    return true;
                },
                affectsPreview: true,
                init: (view, onChanged) => view.InitChoice(title, labels, values, "", onChanged),
                display: LabelOf(values, labels));
        }

        Setting AddAnimationSetting(string title, string defaultLabel, Func<string> get, Action<string> set) {
            List<string> labels = new List<string> { defaultLabel };
            List<string> values = new List<string> { "" };
            foreach (CharacterAnimsManager.AnimData anim in Data.Instance.characterAnimsManager.all) {
                if (anim == null || anim.clip == null || values.Contains(anim.clip.name)) continue;
                labels.Add(string.IsNullOrEmpty(anim.name) ? anim.clip.name : anim.name);
                values.Add(anim.clip.name);
            }
            return AddSetting(title, () => get() ?? "",
                value => {
                    if (value == (get() ?? "")) return false;
                    set(value);
                    return true;
                },
                affectsPreview: true,
                init: (view, onChanged) => view.InitChoice(title, labels, values, "", onChanged),
                display: LabelOf(values, labels));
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
                affectsPreview, TMP_InputField.ContentType.DecimalNumber);
        }

        // set returns whether the value changed. init: how the view is made (default: a field of that content type)
        Setting AddSetting(string title, Func<string> get, Func<string, bool> set, bool affectsPreview,
            TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard,
            Action<MinigameEditorSetting, Action<string>> init = null, Func<string, string> display = null) {
            MinigameEditorSetting view = Instantiate(settingTemplate, settingTemplate.transform.parent);
            view.gameObject.SetActive(true);
            Setting setting = new Setting { view = view, title = title, get = get, display = display };
            setting.set = text => {
                if (config == null) return;
                if (set(text)) {
                    MarkChanged();
                    if (affectsPreview) SchedulePreview();
                }
                view.Show(get()); // shows it as it was kept
            };
            if (init != null)
                init(view, setting.set);
            else
                view.Init(title, "", setting.set, contentType);
            (addingMechanicSettings ? mechanicSettings : settings).Add(setting);
            return setting;
        }

        bool addingMechanicSettings;

        void ShowAnimationSettings() {
            // In the order of CreateSettings: the default one, the crash of the main one, the crashed ones, the others
            bool[] shown = {
                Game == null || Game.UsesCharacterAnims && Game.UsesDefaultAnim,
                Game == null || Game.UsesCharacterAnims && Game.UsesCrashAnim,
                Game == null || Game.UsesCharacterAnims && Game.UsesCrashedAnims,
                Game == null || Game.UsesCharacterAnims && Game.UsesCrashedAnims
            };
            for (int i = 0; i < animationSettings.Count; i++)
                animationSettings[i].view.gameObject.SetActive(i < shown.Length ? shown[i] : shown[0]);
            bool emotions = Game == null || Game.UsesHeroEmotions;
            foreach (Setting setting in emotionSettings)
                setting.view.gameObject.SetActive(emotions);
            // The games of one background: without the ones of the start and of the end
            bool startEnd = Game == null || Game.UsesStartEndBackgrounds;
            GameObject start = startBackgroundSection != null ? startBackgroundSection
                : startBackgroundSlot != null ? startBackgroundSlot.gameObject : null;
            GameObject end = endBackgroundSection != null ? endBackgroundSection
                : endBackgroundSlot != null ? endBackgroundSlot.gameObject : null;
            if (start != null) start.SetActive(startEnd);
            if (end != null) end.SetActive(startEnd);
        }

        // The settings of the game design of the mechanic of the config being edited. Made again on each opening:
        // they read and write that config
        void CreateMechanicSettings() {
            foreach (Setting setting in mechanicSettings)
                Destroy(setting.view.gameObject);
            mechanicSettings.Clear();
            ShowAnimationSettings();
            if (settingTemplate == null || Game == null || config == null) return;
            addingMechanicSettings = true;
            try {
                Game.DescribeSettings(config, new MechanicSettings(this));
            } finally {
                addingMechanicSettings = false;
            }
            // In their place: after the length of the level
            if (levelDurationSetting == null) return;
            int index = levelDurationSetting.view.transform.GetSiblingIndex() + 1;
            foreach (Setting setting in mechanicSettings)
                setting.view.transform.SetSiblingIndex(index++);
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

            public void Animation(string title, string defaultLabel, Func<string> get, Action<string> set) {
                editor.AddAnimationSetting(title, defaultLabel, get, set);
            }

            public void Choice(string title, string[] labels, string[] values, Func<string> get, Action<string> set) {
                editor.AddSetting(title, () => get() ?? "",
                    value => {
                        if (value == (get() ?? "")) return false;
                        set(value);
                        return true;
                    },
                    affectsPreview: true,
                    init: (view, onChanged) => view.InitChoice(title, labels, values, "", onChanged),
                    display: LabelOf(values, labels));
            }

            public void Color(string title, string defaultLabel, Func<string> get, Action<string> set) {
                // Each color shown as its swatch, like the colors of the UI
                List<TMP_Dropdown.OptionData> options = UIPaletteColors.Options(defaultLabel, editor.colorSwatch, out List<string> values);
                editor.AddSetting(title, () => get() ?? "",
                    value => {
                        if (value == (get() ?? "")) return false;
                        set(value);
                        return true;
                    },
                    affectsPreview: true,
                    init: (view, onChanged) => view.InitChoice(title, options, values, "", onChanged),
                    display: LabelOf(values, options.ConvertAll(o => o.text)));
            }
        }

        // Only reads the values the mechanic describes (in the same order as MechanicSettings adds them): the ones of
        // the original minigame, for the titles
        class RecordedSettings : IMiniGameSettings
        {
            public readonly List<string> values = new List<string>();

            public void Number(string title, Func<float> get, Action<float> set) => values.Add(FormatNumber(get()));
            public void Animation(string title, string defaultLabel, Func<string> get, Action<string> set) => values.Add(get() ?? "");
            public void Choice(string title, string[] labels, string[] values, Func<string> get, Action<string> set) => this.values.Add(get() ?? "");
            public void Color(string title, string defaultLabel, Func<string> get, Action<string> set) => values.Add(get() ?? "");
        }

        // --- The values of the original of Fabulab (the official minigame of the mechanic), next to each title ---

        // By mechanic, loaded once (null: it has none)
        readonly Dictionary<string, MiniGameConfig> officialConfigs = new Dictionary<string, MiniGameConfig>();
        readonly HashSet<string> loadingOfficials = new HashSet<string>();

        // The titles without values, and then with the ones of the official minigame once it is loaded
        void ShowOfficialValues() {
            ShowTitles(null);
            if (config == null || string.IsNullOrEmpty(config.mechanic)) return;
            string mechanic = config.mechanic;
            if (officialConfigs.TryGetValue(mechanic, out MiniGameConfig official)) {
                ShowTitles(official);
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
            if (this != null && config != null && config.mechanic == mechanic)
                ShowTitles(official);
        }

        // Each title with the value of reference next to it, in parentheses (null: only the titles)
        void ShowTitles(MiniGameConfig reference) {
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
            ShowTitles(settings, generalValues);
            ShowTitles(mechanicSettings, mechanicValues);
        }

        static void ShowTitles(List<Setting> list, List<string> values) {
            for (int i = 0; i < list.Count; i++) {
                Setting s = list[i];
                bool withValue = values != null && i < values.Count;
                string shown = withValue ? s.Display(values[i]) : null;
                s.view.SetTitle(string.IsNullOrEmpty(shown) ? s.title : s.title + " (" + shown + ")");
            }
        }

        void ShowSettings() {
            if (config == null) return;
            foreach (Setting setting in settings)
                setting.view.Show(setting.get());
            foreach (Setting setting in mechanicSettings)
                setting.view.Show(setting.get());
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

        // --- Preview ---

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
            Game.Init(Stage, GameScreen.GetCharacterId());
            Game.Play();
        }

        void OnPreviewPointsWon(int points, Vector3 worldPosition) {
            if (isOpen)
                MiniGamePointsPopup.Spawn(pointsPopupPrefab, preview, Stage.Cam, worldPosition, points,
                    config?.uiBackgroundColor, config?.uiFontColor, config?.uiFont);
        }

        void OnPreviewFinished(int score) {
            if (isOpen)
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
            Texture2D tex = Capture();
            if (tex == null) return;
            newThumb = tex;
            MarkChanged();
            ShowThumbnail();
        }

        // Takes the thumbnail of the splash story (the one saved with the story) as the thumbnail of the game. Nothing
        // without a splash, or when its thumbnail can not be loaded
        public void UseSplashThumbnail() {
            string splashId = config?.splashStoryId;
            if (string.IsNullOrEmpty(splashId)) {
                Debug.LogWarning("[MiniGameEditor] No splash story to take the thumbnail from");
                return;
            }
            MiniGameOption splash = MiniGameEditorOptions.Find(MiniGameOptionKind.Story, splashId);
            if (splash == null) {
                Debug.LogWarning("[MiniGameEditor] Splash story not found: " + splashId);
                return;
            }
            if (splashThumbnailButton != null) splashThumbnailButton.interactable = false;
            MiniGameEditorOptions.LoadThumb(splash, tex => {
                if (splashThumbnailButton != null) splashThumbnailButton.interactable = true;
                // The splash changed while it loaded: that one is not the splash any more
                if (config == null || config.splashStoryId != splashId) return;
                if (tex == null) {
                    Debug.LogWarning("[MiniGameEditor] The splash story has no thumbnail: " + splashId);
                    return;
                }
                Texture2D thumb = ToThumbnail(tex);
                if (thumb == null) return;
                newThumb = thumb;
                MarkChanged();
                ShowThumbnail();
            });
        }

        // A copy of a picture with the size of the thumbnails: cut in its center to their shape (not stretched).
        // The picture itself is not changed (it may be the one shown in the slot)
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

        void ShowThumbnail() {
            if (thumbnailView == null) return;
            Texture2D tex = newThumb != null ? newThumb : meta?.thumb;
            thumbnailView.texture = tex;
            thumbnailView.enabled = tex != null;
        }

        // --- Closing ---

        // Like the back button: with changes not saved it asks first; then back to the home (the web editor closes)
        void CloseEditor() {
            if (saving) return;
            UIManager.Instance.Back();
        }

        // Without one in the inspector: a copy of the restart button, with its look, right after the save button
        Button MakeCloseButton() {
            Button model = restartButton != null ? restartButton : saveButton;
            if (model == null) return null;
            Button button = Instantiate(model, model.transform.parent);
            button.name = "CloseButton";
            button.onClick.RemoveAllListeners();
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = closeLabel;
            Transform after = saveButton != null && saveButton.transform.parent == model.transform.parent
                ? saveButton.transform : model.transform;
            button.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            return button;
        }

        // --- Saving ---

        public void Save() {
            if (saving || config == null) return;
            // A new minigame or a copy needs its own thumbnail: without one, it is taken from the preview now
            if (newThumb == null && (meta == null || IsCopy))
                newThumb = Capture();

            string name = nameField != null && !string.IsNullOrWhiteSpace(nameField.text) ? nameField.text.Trim() : defaultName;
            bool isPublic = publicToggle == null || publicToggle.isOn;
            saving = true;
            Events.OnLoading(true);
            // First the stories: the ones of other users become new stories of the user, and the minigame saves their ids
            MiniGameStoryReplacer.Apply(this, openedConfig, config, storiesDone => {
                if (!storiesDone)
                    Events.OnPopupTopSignalText("No se pudieron actualizar todas las historias");
                SaveConfig(name, isPublic);
            });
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
                // It only saves: the editor stays open (CERRAR leaves it). A copy is now the user's own minigame
                if (copyNotice != null) copyNotice.SetActive(IsCopy);
            });
        }
    }
}
