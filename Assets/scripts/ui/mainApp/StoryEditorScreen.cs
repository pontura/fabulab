using BoardItems;
using BoardItems.BoardData;
using Common.UI;
using Firebase.Analytics;
using OnBoarding;
using System;
using System.Collections.Generic;
using UI.MainApp.Home.User;
using UnityEngine;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;
using Avatar = Yaguar.StoryMaker.Editor.Avatar;

namespace UI.MainApp
{
    public class StoryEditorScreen : MonoBehaviour
    {
        AvatarSelectionScreen avatarSelectionScreen;
        ObjectSelectionScreen objectSelectionScreen;
        [SerializeField] ToolsMenuStories toolsStories;
        [SerializeField] GameObject arrowSelect;
        [SerializeField] TabToolsManager tabTools;
        [SerializeField] TabController tabs;
        [SerializeField] GameObject timeline;
        [SerializeField] GameObject itemList;
        [SerializeField] Transform itemListContainer;
        [SerializeField] AvatarSelectionScreen characterScreen;
        [SerializeField] ObjectSelectionScreen objectsScreen;
        [SerializeField] BackgroundSelectionScreen backgroundScreen;
        [SerializeField] TextSelectionScreen textsScreen;
        [SerializeField] ActionsUI actionUI;
        [SerializeField] EmojisUI emojisUI;
        [SerializeField] GameObject editAvatar;
        [SerializeField] GameObject editObjects;

        [SerializeField] GameObject savePanel;
        [SerializeField] GameObject deleteStoryButton;
        public SaveMenu saveMenu;
        [SerializeField] GameObject saveBtn;
        [SerializeField] TMPro.TMP_InputField storyName;
        [SerializeField] bool changesMade;
        AddNew addNewPanel;

        //bool editionEnabled;
              

        private void Start()
        {
            saveMenu.Show(false);
            avatarSelectionScreen = GetComponent<AvatarSelectionScreen>();
            objectSelectionScreen = GetComponent<ObjectSelectionScreen>();
            addNewPanel = GetComponent<AddNew>();
            CloseTools();
            StoryMakerEvents.ShowSaveBtn += ShowSaveBtn;
            StoryMakerEvents.ShowSoButtons += ShowSoButtons;
            StoryMakerEvents.OnStoryChanged += OnStoryChanged;
            StoryMakerEvents.EditActions += EditorActions;
            StoryMakerEvents.EditExpressions += EditExpressions;
            StoryMakerEvents.OnLoadFilm += OnLoadFilm;
            StoryMakerEvents.EnableStoryEdition += EnableStoryEdition;
            StoryMakerEvents.NoneItemSelected += NoneItemSelected;
            StoryMakerEvents.OnStartNewStory += OnStartNewStory;
            StoryMakerEvents.HideSoButtons += OnHideSoButtons;
            StoryMakerEvents.OnInputField += OnBalloonText;
        }
         void OnDisable()
         {
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
            timeline.SetActive(true);
            itemList.SetActive(false);
            characterScreen.Show(false);
            backgroundScreen.Show(false);
            objectsScreen.Show(false);
         }
        void OnDestroy()
        {
            StoryMakerEvents.ShowSaveBtn -= ShowSaveBtn;
            StoryMakerEvents.ShowSoButtons -= ShowSoButtons;
            StoryMakerEvents.OnStoryChanged -= OnStoryChanged;
            StoryMakerEvents.EditActions -= EditorActions;
            StoryMakerEvents.EditExpressions -= EditExpressions;
            StoryMakerEvents.OnLoadFilm -= OnLoadFilm;
            StoryMakerEvents.EnableStoryEdition -= EnableStoryEdition;
            StoryMakerEvents.NoneItemSelected -= NoneItemSelected;
            StoryMakerEvents.OnStartNewStory -= OnStartNewStory;
            StoryMakerEvents.HideSoButtons -= OnHideSoButtons;
            StoryMakerEvents.OnInputField -= OnBalloonText;
        }

        private void ShowSaveBtn(bool isOn)
        {
            print("ShowSaveBtn " + isOn);
            // In the web the page saves it
            saveBtn.gameObject.SetActive(isOn && !InWeb);
        }

        public void ShowToolsInStories(bool isOn)
        {
            print("Show tools in stories " + isOn);
            toolsStories.Show(isOn);
        }
        
        public void OpenTools() {
            ShowToolsInStories(true);
        }
        void OnStartNewStory() {
            storyName.text = Data.Instance.scenesData.currentFilmData.name;
            OnWebChanged?.Invoke();
        }

        void OnLoadFilm() {
            storyName.text = Data.Instance.scenesData.currentFilmData.name;
            OnWebChanged?.Invoke();
        }
        private void OnEnable()
        {
            Invoke(nameof(Init), Time.deltaTime * 4);
        }

        public void Init()
        {
            print("Init EnableStoryEdition " + GetComponent<FilmMakerManager>().isEditing + " frames: " + ScenesManager.Instance.Scenes.Count);
            
            StoryMakerEvents.ShowSaveBtn(GetComponent<FilmMakerManager>().isEditing);
            if (!StoryMakerEvents.isEditing)
                SetChangesMade(false);
            else
                StoryMakerEvents.SetEditing(GetComponent<FilmMakerManager>().isEditing);  
                
            if (InWeb)
                ShowWebView();
            else if (GetComponent<FilmMakerManager>().isEditing)
                tabs.Init(OnTabClicked, GetInitialTab());
            else
                ShowPlayerView();
        }

        // Watching a story: only the timeline, without the edition lists
        void ShowPlayerView() {
            timeline.SetActive(true);
            itemList.SetActive(false);
            characterScreen.Show(false);
            backgroundScreen.Show(false);
            objectsScreen.Show(false);
        }

        // A new story starts in the backgrounds tab until it has a background; otherwise, in the film tab
        int GetInitialTab() {
            return Data.Instance.scenesData.IsNewStory && !HasBackground ? 0 : 4;
        }

        // The active keyframe has a background
        public bool HasBackground {
            get {
                SceneData scene = ScenesManager.Instance != null ? ScenesManager.Instance.GetActiveScene() : null;
                return scene != null && !string.IsNullOrEmpty(scene.bgID);
            }
        }

        public void SelectTab(int id) {
            tabs.Init(OnTabClicked, id);
        }

        public void CloseActionsAndEmojis() {
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
        }
        void ShowSoButtons(Vector3 pos, SOData data)
        {
            // Its tools are in the page
            if (InWeb) {
                SetWebSelected(data, false);
                return;
            }
            if (data is SOAvatarData)
                EditAvatar(pos, data.id);
            print ("ShowSoButtons " + data);
            if (data is SOPropData)
                EditObject(pos, data.id);
            else if (data is SOWordBalloonData)
            {
                ShowToolsInStories(false);
                arrowSelect.SetActive(true);
                arrowSelect.transform.position = pos;
            }

        }
        string selectedSOId;
        void EditAvatar(Vector3 pos, string id)
        {
            NoneItemSelected();
            arrowSelect.SetActive(true);
            arrowSelect.transform.position = pos;
            this.selectedSOId = id;
            editAvatar.SetActive(true);
            actionUI.SetCharacterId(id);
            actionUI.SetOn(true);
            emojisUI.SetOn(false);
        }
        void EditObject(Vector3 pos, string id)
        {
            ShowToolsInStories(true);
            arrowSelect.SetActive(true);
            arrowSelect.transform.position = pos;
            this.selectedSOId = id;
            editObjects.SetActive(true);
        }
        public void RemoveSO()
        {
            Scenario.Instance.sceneObjectsManager.RemoveSelected();
            CloseTools();
            SetWebSelected(null, false);
        }

        void NoneItemSelected() {
            characterScreen.ReplaceEnabled = false;
            objectsScreen.ReplaceEnabled = false;
            SetWebSelected(null, false);
        }

        public void CancelSelection() {
            NoneItemSelected();
            CloseTools();
            Scenario.Instance.sceneObjectsManager.selected = null;
        }

        public void CloseTools()
        {
            ShowToolsInStories(false);
            arrowSelect.SetActive(false);
            editAvatar.SetActive(false);
            editObjects.SetActive(false);
            SceneObject selected = Scenario.Instance.sceneObjectsManager.selected;
            if (selected != null && selected.Borders != null) {
                // While one is being replaced its frame stays
                bool replacing = (selected is Avatar && characterScreen.ReplaceEnabled)
                    || (selected is Prop && objectsScreen.ReplaceEnabled);
                if (!replacing)
                    selected.Borders.Show(false);
            }
            GetComponent<EditFieldUI>().ClosePanel();
        }
        public void EditorActions() {            
            ShowToolsInStories(false);
            actionUI.SetCharacterId(selectedSOId);
            actionUI.SetOn(true);
            emojisUI.SetOn(false);
        }

        public void EditExpressions() {            
             ShowToolsInStories(false);
            emojisUI.SetCharacterId(selectedSOId);
            actionUI.SetOn(false);
            emojisUI.SetOn(true);
        }

        // ---------- Editing the works of the story (buttons of the story editor) ----------
        // An own work is edited as it is. One of another user is saved as a new work of the user, and the story
        // uses the new one. Either way, back in the story, every keyframe shows the saved one

        // The selected character
        public void EditCharacter() {
            if (Scenario.Instance.sceneObjectsManager.selected is Avatar avatar)
                EditWork(BoardUI.editingTypes.CHARACTER, avatar.GetData().id, SObjectData.types.generic);
        }

        // The selected object
        public void EditProp() {
            if (Scenario.Instance.sceneObjectsManager.selected is Prop prop)
                EditWork(BoardUI.editingTypes.OBJECT, prop.GetData().id, SObjectData.types.generic);
        }

        // The background of the active keyframe
        public void EditBackground() {
            SceneData scene = ScenesManager.Instance.GetActiveScene();
            if (scene == null || string.IsNullOrEmpty(scene.bgID)) {
                Events.OnPopupTopSignalText("Esta escena no tiene fondo");
                return;
            }
            EditWork(BoardUI.editingTypes.OBJECT, scene.bgID, SObjectData.types.background);
        }

        void EditWork(BoardUI.editingTypes type, string id, SObjectData.types objectType) {
            NoneItemSelected();
            CloseTools();
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
            UIManager.Instance.EditWorkFromStory(type, id, objectType);
        }

        public void SelectedFlipX() {
            if (Scenario.Instance.sceneObjectsManager.selected != null) {
                Scenario.Instance.sceneObjectsManager.selected.FlipX();
                Scenario.Instance.sceneObjectsManager.Commit(Scenario.Instance.sceneObjectsManager.selected);
            }
        }

        public void ReplaceCharacter() {            
             ShowToolsInStories(false);
            if (InWeb) {
                StartWebReplace(characterScreen, "character");
                return;
            }
            if (Scenario.Instance.sceneObjectsManager.selected != null) {
                characterScreen.ReplaceEnabled = true;
                objectSelectionScreen.Cancel();
                avatarSelectionScreen.Cancel();
                CloseTools();
                actionUI.SetOn(false);
                emojisUI.SetOn(false);
                tabTools.SetOn(1);
                timeline.SetActive(false);
                itemList.SetActive(true);
                characterScreen.Show(true);
                backgroundScreen.Show(false);
                objectsScreen.Show(false);            
                if (Scenario.Instance.sceneObjectsManager.selected is Avatar avatar) {
                    avatar?.Borders?.Show(true);
                }
                tabs.SetActive(1);
            }
        }
        public void ReplaceProp() {
            if (InWeb) {
                StartWebReplace(objectsScreen, "object");
                return;
            }
            if (Scenario.Instance.sceneObjectsManager.selected != null) {
                objectsScreen.ReplaceEnabled = true;
                objectSelectionScreen.Cancel();
                avatarSelectionScreen.Cancel();
                CloseTools();
                actionUI.SetOn(false);
                emojisUI.SetOn(false);
                tabTools.SetOn(2);
                timeline.SetActive(false);
                itemList.SetActive(true);
                characterScreen.Show(false);
                backgroundScreen.Show(false);
                objectsScreen.Show(true);
                if (Scenario.Instance.sceneObjectsManager.selected is Prop prop) {
                    prop?.Borders?.Show(true);
                }
                tabs.SetActive(2);
            }
        }

        public void OnTabClicked(int id){
             ShowToolsInStories(false);
            NoneItemSelected();
            objectSelectionScreen.Cancel();
            avatarSelectionScreen.Cancel();
            addNewPanel.Close();
            CloseTools();
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
            tabTools.SetOn(id);
            switch (id) {
                case 0:
                    timeline.SetActive(false);
                    itemList.SetActive(true);
                    backgroundScreen.Show(true);
                    objectsScreen.Show(false);
                    characterScreen.Show(false);
                    Events.OnPopupTopSignalText("Fondos");
                    break;
                case 1:
                    timeline.SetActive(false);
                    itemList.SetActive(true);
                    characterScreen.Show(true);
                    backgroundScreen.Show(false);
                    objectsScreen.Show(false);
                    Events.OnPopupTopSignalText("Personajes");
                    break;
                case 2:
                    timeline.SetActive(false);
                    itemList.SetActive(true);
                    characterScreen.Show(false);
                    backgroundScreen.Show(false);
                    objectsScreen.Show(true);
                    Events.OnPopupTopSignalText("Objetos");
                    break;
                case 3:
                    timeline.SetActive(false);
                    itemList.SetActive(true);
                    characterScreen.Show(false);
                    backgroundScreen.Show(false);
                    objectsScreen.Show(false);
                    textsScreen.Show(true);
                    Events.OnPopupTopSignalText("Di�logos");
                    break;
                case 4:
                    timeline.SetActive(true);
                    itemList.SetActive(false);
                    characterScreen.Show(false);
                    backgroundScreen.Show(false);
                    objectsScreen.Show(false);
                    Events.OnPopupTopSignalText("Film   ");
                    break;                    
            }   
        }

        void OnStoryChanged() {
            if (!changesMade && GetComponent<FilmMakerManager>().isEditing)
                SetChangesMade(true);
            // Ex: the characters in it, or whether it has a background
            OnWebChanged?.Invoke();
        }

        void SetChangesMade(bool _changesMade) {
            this.changesMade = _changesMade;
            UIManager.Instance.hasUnsavedChanges = this.changesMade;
            OnWebChanged?.Invoke();
        }

        public void SaveDialog() {
            savePanel.SetActive(true);
        }
        public void CloseSaveMenu()
        {
            saveMenu.Show(false);
        }
        public void StoryReadyClicked()
        {            
            saveMenu.Show(true);
            if(Data.Instance.gamesManager.playing)
                saveMenu.SetGame();
            else
            {
                FilmData fdata = Data.Instance.scenesData.GetMeta(ScenesManager.Instance.currentFDataID);
                if(fdata != null && fdata.isPublic)
                    saveMenu.SetPublic(true);
                else
                    saveMenu.SetPublic(false);
            }
        }
        bool saveAndPublish;
        public void SaveAndPublish()
        {
            saveAndPublish = true;
            InitSaving();
        }
        public void SaveDraft()
        {   
            saveAndPublish = false;
            InitSaving();
        }
         void InitSaving()
        {
            CloseSaveMenu();
            Events.OnLoading(true);
            // A story of another user (ex: edited from the minigame editor) is saved as a new story of the user
            if (ScenesManager.Instance.currentFDataID == "" || IsOthersStory())
                Save();
            else
            {
                savePanel.SetActive(false);
                Invoke(nameof(SaveWork), Time.deltaTime * 2);
            }
            FabulabAnalytics.LogEvent("story_save_clicked");
        }
        public void Cancel() {
            savePanel.SetActive(false);
        }
        static bool IsOthersStory() {
            FilmData film = Data.Instance.scenesData.currentFilmData;
            return film != null && !string.IsNullOrEmpty(film.userID) && film.userID != Data.Instance.userData.userDataInDatabase.uid;
        }
        void Save() {
            FilmData source = Data.Instance.scenesData.currentFilmData;
            Data.Instance.scenesData.currentFilmData = new FilmData();
            if (source != null && !string.IsNullOrEmpty(source.id))
                Data.Instance.scenesData.currentFilmData.creators = WorkCreators.ModifiedBy(source.creators, null, source.userID);
            Data.Instance.scenesData.currentFilmData.name = storyName.text;
            ScenesManager.Instance.currentFilmData = Data.Instance.scenesData.currentFilmData;
            Data.Instance.scenesData.currentFilmData.userID = Data.Instance.userData.userDataInDatabase.uid;
            ScenesManager.Instance.currentFDataID = "";
            savePanel.SetActive(false);
            Invoke(nameof(SaveWork), Time.deltaTime * 2);
        }
        void SaveWork() {
            UIManager.Instance.boardUI.screenshot.TakeShot(Data.Instance.scenesData.ThumbSize, (tex) => {
                Data.Instance.scenesData.currentFilmData.thumb = tex;
                Data.Instance.scenesData.currentFilmData.name = storyName.text;
                Data.Instance.scenesData.currentFilmData.timestamp = DateTime.UtcNow.ToString("o");
                // Saving the story again keeps its tags (ex: "minigame", given when it was made from the minigame editor)
                if (Data.Instance.scenesData.currentFilmData.tags == null)
                    Data.Instance.scenesData.currentFilmData.tags = new System.Collections.Generic.List<string>();
                
                Data.Instance.scenesData.SaveFilm(OnSavedDone);
                SetChangesMade(false);
            });
        }
        void OnSavedDone(bool succes, string id) {
            if (savingFromWeb) {
                OnWebSavedDone(succes, id);
                return;
            }
             
            if (succes)
            { 
                print("Historia guardada con id: " + id + " saveAndPublish: " + saveAndPublish);
                if(saveAndPublish)
                {
                    print("Publicando: " + id);
                    Data.Instance.scenesData.SaveInfo(id, true, new List<string>(), OnPublishDone);
                    UIManager.Instance.Back();
                } else
                {      
                    Events.OnLoading(false);           
                    Events.OnConfirm("Querés continuar la historia o salir?", "Continuar", "Salir", OnConfirmExit);
                }
                Events.OnPopupTopSignalText("Historia guardada");
            }
            else
            {
                Events.OnLoading(false); 
                Events.OnPopupTopSignalText("Error al guardar la historia");
            }
        }

        private void OnPublishDone(bool arg1, string arg2)
        {
            Events.OnLoading(false);  
        }

        void OnConfirmExit(bool ok) {
            if (ok)
            {
                print("Continuar historia");
            } else
            {
                print("Salir historia");
                UIManager.Instance.Back();
            }
        }
        public void Delete() {
            Events.OnConfirm("Confirm�s que quer�s borrar esta historia?", "SI", "NO", OnConfirm);
        }
        void OnConfirm(bool ok) {
            if (ok)
            {
                Events.OnLoading(true);
                FirebaseStoryMakerDBManager.Instance.DeleteFilm(Data.Instance.scenesData.currentFilmData, OnDeleted);
            }
        }
        public void OnDeleted(string filmId) {
            Data.Instance.scenesData.currentFilmData = null;
            ScenesManager.Instance.currentFilmData = null;
            ScenesManager.Instance.currentFDataID = "";
            Data.Instance.scenesData.RemoveFD(filmId);
            savePanel.SetActive(false);
            UIManager.Instance.Back();
        }

        void EnableStoryEdition(bool enable) {
            print("EnableStoryEdition " + enable);
            GetComponent<FilmMakerManager>().isEditing = enable;
            tabs.gameObject.SetActive(enable && !InWeb);
            storyName.gameObject.SetActive(enable && !InWeb);
            actionUI.SetOn(enable);
            emojisUI.SetOn(enable);
            if (!enable)
                ShowPlayerView();
            else if (InWeb)
                ShowWebView();
        }
        
        [SerializeField] OnBoarding_Movie onboarding_Movie;
        public void HelpClicked()
        {
            onboarding_Movie.Help();
        }

        // ---------- In the web (StoryWebEditor) ----------
        // The page shows the lists of works, the name, saving and deleting; this screen only the story with its
        // timeline and the tools of what is selected. Also the stories made or edited from the minigame editor
        // (MiniGameWebEditor): its page shows them the same way

        // The page shows the edition: set before the story opens
        public bool InWeb { get; private set; }

        // Something the page shows changed: the story, its name, whether it has changes, what is replaced
        public event Action OnWebChanged;
        // The answer of WebSave. The state goes before it
        public event Action<bool> OnWebSaved;

        // "character" or "object" while the selected one is replaced by the next one picked in the page. null: none
        public string WebReplacing { get; private set; }

        // The tab chosen in the page (as OnTabClicked): only the background tools are here
        int webTab = 4;

        public void UseWebEditor() {
            InWeb = true;
            tabs.gameObject.SetActive(false);
            saveBtn.SetActive(false);
            storyName.gameObject.SetActive(false);
            // The timeline is in the page. Not turned off: it keeps the durations of the keyframes and their
            // pictures (the ghost of the previous one), and the playback asks it for them
            CanvasGroup bottom = timeline.transform.parent.GetComponent<CanvasGroup>();
            if (bottom == null)
                bottom = timeline.transform.parent.gameObject.AddComponent<CanvasGroup>();
            bottom.alpha = 0;
            bottom.interactable = false;
            bottom.blocksRaycasts = false;
            ShowWebView();
        }

        // The story and its timeline, without the lists (they are in the page)
        void ShowWebView() {
            tabs.gameObject.SetActive(false);
            timeline.SetActive(true);
            itemList.SetActive(false);
            characterScreen.Show(false);
            backgroundScreen.Show(false);
            objectsScreen.Show(false);
            // The light and the background are in the page too
            tabTools.SetOn(-1);
        }

        // The name of the story as it is now
        public string StoryName => Data.Instance.scenesData.currentFilmData != null ? Data.Instance.scenesData.currentFilmData.name : "";
        // Empty: never saved
        public string StoryId => ScenesManager.Instance != null ? ScenesManager.Instance.currentFDataID : "";
        public bool HasChanges => changesMade;
        // Of another artist: saving it makes a new story of the artist
        public bool IsCopy => IsOthersStory();
        public bool IsPublic {
            get {
                FilmData meta = string.IsNullOrEmpty(StoryId) ? null : Data.Instance.scenesData.GetMeta(StoryId);
                return meta != null && meta.isPublic;
            }
        }
        // Only an own story already saved, and not while it is made for a minigame (the minigame would be left
        // with a story that is not there)
        public bool CanDelete => !string.IsNullOrEmpty(StoryId) && !IsCopy && !MiniGames.Editing.MiniGameCreation.IsActive
            && Data.Instance.scenesData.userFilmsData.Exists(x => x.id == StoryId);

        // The characters in some keyframe: a film has each one only once
        public List<string> UsedCharacters() {
            List<string> ids = new List<string>();
            if (ScenesManager.Instance == null || ScenesManager.Instance.Scenes == null)
                return ids;
            foreach (SceneData scene in ScenesManager.Instance.Scenes)
                foreach (SceneElement element in scene.GetScenesElements())
                    if (element.type == SceneElementType.AVATAR && element.data != null && !ids.Contains(element.data.id))
                        ids.Add(element.data.id);
            return ids;
        }

        // The kinds of balloons that can be added
        public static List<string> BalloonTypes() {
            List<string> types = new List<string>();
            foreach (WordBalloon.balloonTypes type in Enum.GetValues(typeof(WordBalloon.balloonTypes)))
                types.Add(type.ToString());
            return types;
        }

        // The page shows another tab: what was being done here is left
        public void WebTab(int id) {
            webTab = id;
            NoneItemSelected();
            CloseTools();
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
            SetWebReplacing(null);
            WebCameraClose();
        }

        // A work picked in the page (kind: character, object, background or balloon): added to the active keyframe,
        // or in place of the selected one while it is replaced. False: unknown kind
        public bool WebChoose(string kind, string id) {
            if (string.IsNullOrEmpty(id))
                return false;
            switch (kind) {
                case "character": characterScreen.Choose(id); break;
                case "object": objectsScreen.Choose(id); break;
                case "background": backgroundScreen.Choose(id); break;
                case "balloon": textsScreen.AddBalloon(id); break;
                default: return false;
            }
            SetWebReplacing(null);
            return true;
        }

        // As "Crear" in the lists: the editor of a new work takes the whole page. Once saved, it is added to the
        // story (UIManager.BackToStory / BackToStoryFromAvatar)
        public bool WebCreate(string kind) {
            int screen = kind == "character" ? 2 : kind == "object" ? 3 : kind == "background" ? 4 : 0;
            if (screen == 0)
                return false;
            WebTab(webTab);
            Data.Instance.charactersData.ResetCurrentID();
            StoryMakerEvents.SetEditing(true);
            UIManager.Instance.CreateSelected(screen, true);
            return true;
        }

        // The replace buttons of the selected one: the page shows the list where the new one is picked
        void StartWebReplace(ItemSelectionScreen list, string kind) {
            SceneObject selected = Scenario.Instance.sceneObjectsManager.selected;
            if (selected == null)
                return;
            list.ReplaceEnabled = true;
            SetWebSelected(null, false);
            CloseTools();
            actionUI.SetOn(false);
            emojisUI.SetOn(false);
            selected.Borders?.Show(true);
            SetWebReplacing(kind);
        }

        public void WebCancelReplace() {
            if (WebReplacing == null)
                return;
            CancelSelection();
            SetWebReplacing(null);
        }

        void SetWebReplacing(string kind) {
            if (WebReplacing == kind)
                return;
            WebReplacing = kind;
            if (kind == null)
                NoneItemSelected();
            OnWebChanged?.Invoke();
        }

        // ---------- The selected one, in the web ----------
        // The page shows the tools of the selected one (its actions, its text...) instead of the panels of this
        // screen. The frame with its handles stays in the story

        // The one whose tools the page shows. null: none
        public SOData WebSelected { get; private set; }
        // A new balloon: the page puts the cursor in its text
        public bool WebFocusText { get; private set; }

        void SetWebSelected(SOData data, bool focusText) {
            if (!InWeb)
                return;
            if (data == WebSelected && focusText == WebFocusText)
                return;
            WebSelected = data;
            WebFocusText = focusText;
            OnWebChanged?.Invoke();
        }

        // Dragged, or removed: no tools (as in the app, they show again with a click on it)
        void OnHideSoButtons() {
            SetWebSelected(null, false);
        }

        // A balloon just added asks for its text: in the web it is written in the page
        void OnBalloonText(WordBalloon balloon) {
            if (balloon != null)
                SetWebSelected(balloon.GetData(), true);
        }

        // ---------- The film, in the web ----------
        // The page shows the timeline (its keyframes, playing them) and the settings of the keyframe shown: its
        // length, transition, camera and light. The playback and the keyframes stay here (FilmMakerManager)

        FilmMakerManager Film => GetComponent<FilmMakerManager>();

        public bool IsPlaying => Film.IsPlaying;
        public float PlaybackTimer => Film.PlaybackTimer;
        // 1 based
        public int ActiveKeyframe => Film.CurrentKeyframe;
        public int MaxKeyframes => ScenesManager.Instance.MaxKeyframes;
        public float MinDuration => Film.Timeline.Min_speed;
        public float MaxDuration => Film.Timeline.Max_speed;

        // The length of each keyframe, as the playback uses them
        public List<float> KeyframeDurations() {
            List<float> durations = new List<float>();
            for (int i = 1; i <= ScenesManager.Instance.Scenes.Count; i++)
                durations.Add(Film.Timeline.GetKeyframeDuration(i));
            return durations;
        }

        // Plays from the keyframe shown, or from the first one. Or stops
        public void WebPlay(bool play, bool fromStart) {
            WebCameraClose();
            CancelSelection();
            if (play && fromStart)
                Film.PlayFromStart();
            else
                StoryMakerEvents.OnTimelinePlay(play);
            OnWebChanged?.Invoke();
        }

        public bool WebGoTo(int keyframe) {
            if (keyframe < 1 || keyframe > ScenesManager.Instance.Scenes.Count)
                return false;
            WebCameraClose();
            CancelSelection();
            Film.GoTo(keyframe);
            OnWebChanged?.Invoke();
            return true;
        }

        // A new keyframe after the one shown, with its characters and objects
        public bool WebAddKeyframe() {
            if (IsPlaying || ScenesManager.Instance.Scenes.Count >= MaxKeyframes)
                return false;
            WebCameraClose();
            CancelSelection();
            Film.New();
            OnWebChanged?.Invoke();
            return true;
        }

        // The one shown, while there is another one (asked in the page first)
        public bool WebDeleteKeyframe() {
            if (IsPlaying || ScenesManager.Instance.Scenes.Count < 2)
                return false;
            WebCameraClose();
            CancelSelection();
            Film.Delete();
            OnWebChanged?.Invoke();
            return true;
        }

        // In seconds, between MinDuration and MaxDuration
        public bool WebSetDuration(float seconds) {
            if (IsPlaying)
                return false;
            float value = Mathf.InverseLerp(MinDuration, MaxDuration, seconds);
            Film.Timeline.OnChangeDuration(value);
            OnWebChanged?.Invoke();
            return true;
        }

        public bool WebSetTransition(bool isOn) {
            if (ScenesManager.Instance.GetActiveScene() == null)
                return false;
            Film.SetTransition(isOn);
            OnWebChanged?.Invoke();
            return true;
        }

        // A palette of the light of the background (BackgroundLighting), at its default step
        public bool WebSetLighting(string id) {
            SceneData scene = ScenesManager.Instance.GetActiveScene();
            BackgroundLighting lighting = Scenario.Instance.sceneObjectsManager.BackgroundLighting;
            BgLigthtingPalette palette = lighting.LightingPalettes.Find(x => x.Id == id);
            if (scene == null || palette == null)
                return false;
            scene.lightingId = id;
            scene.lightingValue = palette.DefaultStep;
            ApplyLighting();
            return true;
        }

        // The step of the palette: darker (0) to lighter
        public bool WebSetLightingValue(int value) {
            SceneData scene = ScenesManager.Instance.GetActiveScene();
            if (scene == null)
                return false;
            scene.lightingValue = Mathf.Clamp(value, 0, Scenario.Instance.sceneObjectsManager.BackgroundLighting.GetMaxValue());
            ApplyLighting();
            return true;
        }

        void ApplyLighting() {
            ScenesManager.Instance.MarkChanged();
            Scenario.Instance.sceneObjectsManager.SetBackgroundLights();
            OnWebChanged?.Invoke();
        }

        // The palette and step of the keyframe shown, as the background shows them
        public string LightingId {
            get {
                SceneData scene = ScenesManager.Instance.GetActiveScene();
                BackgroundLighting lighting = Scenario.Instance.sceneObjectsManager.BackgroundLighting;
                if (scene != null && lighting.LightingPalettes.Exists(x => x.Id == scene.lightingId))
                    return scene.lightingId;
                return "default";
            }
        }
        public int LightingValue {
            get {
                SceneData scene = ScenesManager.Instance.GetActiveScene();
                return scene != null ? scene.lightingValue : 0;
            }
        }
        public bool Transition {
            get {
                SceneData scene = ScenesManager.Instance.GetActiveScene();
                return scene != null && scene.transition;
            }
        }

        // --- The camera of the keyframe shown: its frame is dragged in the story, its zoom and movement are in
        // the page (as CamManagerUI) ---

        // Its frame is shown and dragged in the story
        public bool WebCameraEditing { get; private set; }
        CamData webCamData;

        // The camera of the keyframe shown (the scenes have one each)
        CamData ActiveCamData() {
            SceneData scene = ScenesManager.Instance.GetActiveScene();
            if (scene == null)
                return null;
            if (scene.camData == null || !scene.camData.HasData()) {
                CamData whole = Data.Instance.settings.camDatas[0];
                scene.camData = new CamData { pos = whole.pos, zoom = whole.zoom, tween = whole.tween };
            }
            return scene.camData;
        }

        // The index in Settings.camDatas of the zoom of the keyframe shown
        public int CameraIndex {
            get {
                CamData cam = webCamData ?? ActiveCamData();
                CamData[] all = Data.Instance.settings.camDatas;
                for (int i = 0; cam != null && i < all.Length; i++)
                    if (all[i].zoom == cam.zoom)
                        return i;
                return 0;
            }
        }
        public bool CameraTween {
            get {
                CamData cam = webCamData ?? ActiveCamData();
                return cam != null && cam.tween;
            }
        }

        public bool WebCameraOpen() {
            if (IsPlaying)
                StoryMakerEvents.OnTimelinePlay(false);
            CancelSelection();
            webCamData = ActiveCamData();
            if (webCamData == null)
                return false;
            // Closing it keeps where the frame is: it starts where the camera is
            Film.CamerasEditor.normalizedPos = FramePos(webCamData);
            StoryMakerEvents.SetCamDataEdition(Film.CamerasEditor.normalizedPos, webCamData.zoom);
            StoryMakerEvents.ActivateCamDataEditionDrag(true);
            WebCameraEditing = true;
            OnWebChanged?.Invoke();
            return true;
        }

        public bool WebCameraZoom(int index) {
            CamData[] all = Data.Instance.settings.camDatas;
            if (!WebCameraEditing || index < 0 || index >= all.Length)
                return false;
            webCamData.zoom = all[index].zoom;
            // From the whole shot, the frame starts in the center
            Film.CamerasEditor.normalizedPos = FramePos(new CamData { pos = Film.CamerasEditor.normalizedPos, zoom = webCamData.zoom });
            StoryMakerEvents.SetCamDataEdition(Film.CamerasEditor.normalizedPos, webCamData.zoom);
            ScenesManager.Instance.MarkChanged();
            OnWebChanged?.Invoke();
            return true;
        }

        // It moves to the frame of the next keyframe (else it cuts)
        public bool WebCameraTween(bool isOn) {
            CamData cam = webCamData ?? ActiveCamData();
            if (cam == null)
                return false;
            cam.tween = isOn;
            ScenesManager.Instance.MarkChanged();
            OnWebChanged?.Invoke();
            return true;
        }

        // The whole shot shows all the story: it has no frame to move
        static bool IsWholeShot(CamData cam) {
            return cam.zoom == Data.Instance.settings.camDatas[0].zoom;
        }

        // Where the frame of a closer shot is, from -1 to 1 on each side (0: the center). The pos of the whole shot is
        // the position of its camera in the world (0, 3.34), not one of the frame: from it, the frame starts in the
        // center (else it is out of sight)
        static Vector2 FramePos(CamData cam) {
            Vector2 pos = cam.pos;
            if (IsWholeShot(cam) || Mathf.Abs(pos.x) > 1 || Mathf.Abs(pos.y) > 1)
                return Vector2.zero;
            return pos;
        }

        // Keeps where its frame was left (as CamManagerUI.Close)
        public void WebCameraClose() {
            if (!WebCameraEditing)
                return;
            WebCameraEditing = false;
            StoryMakerEvents.ActivateCamDataEditionDrag(false);
            if (webCamData != null) {
                // The whole shot keeps the position of its camera in the world, as a new keyframe has it
                Vector2 pos = IsWholeShot(webCamData) ? Data.Instance.settings.camDatas[0].pos : Film.CamerasEditor.normalizedPos;
                if (webCamData.pos != pos) {
                    webCamData.pos = pos;
                    ScenesManager.Instance.MarkChanged();
                }
            }
            Film.CamerasEditor.Reset();
            webCamData = null;
            OnWebChanged?.Invoke();
        }

        // The zooms of the camera, by their names (Settings.camDatas)
        public static List<string> CameraNames() {
            List<string> names = new List<string>();
            foreach (CamData cam in Data.Instance.settings.camDatas)
                names.Add(cam.name);
            return names;
        }

        // Each press of the size buttons of the page
        const float WebScaleStep = 1.15f;

        // A tool of the selected one, from the page. False: nothing selected, or not for it
        public bool WebSelectionCommand(string command, string value, bool flag) {
            SceneObjectsManager objects = Scenario.Instance.sceneObjectsManager;
            SceneObject selected = objects.selected;
            if (selected == null || WebSelected == null)
                return false;
            SOData data = selected.GetData();
            switch (command) {
                case "anim":
                    if (!(selected is Avatar) || string.IsNullOrEmpty(value)) return false;
                    Events.EditMode(false);
                    Events.OnCharacterAnim(data.id, value);
                    break;
                case "expression":
                    if (!(selected is Avatar) || string.IsNullOrEmpty(value)) return false;
                    Events.OnCharacterExpression(data.id, value);
                    break;
                case "flip":
                    SelectedFlipX();
                    break;
                case "scale":
                    // As the corners of its frame (SetSize): it keeps its side. Resize, of the buttons of the
                    // app, turns it to the right
                    selected.SetSize(data.size * (flag ? WebScaleStep : 1 / WebScaleStep));
                    objects.Commit(selected);
                    break;
                case "rotate":
                    Rotate(flag);
                    break;
                case "edit":
                    if (selected is Avatar) EditCharacter();
                    else if (selected is Prop) EditProp();
                    else return false;
                    break;
                case "replace":
                    if (selected is Avatar) ReplaceCharacter();
                    else if (selected is Prop) ReplaceProp();
                    else return false;
                    break;
                case "remove":
                    RemoveSO();
                    break;
                case "deselect":
                    CancelSelection();
                    break;
                case "text":
                    if (!(selected is WordBalloon balloon)) return false;
                    balloon.SetField(value ?? "");
                    objects.Commit(balloon);
                    break;
                case "font":
                    if (!(selected is WordBalloon) || !int.TryParse(value, out int fontId)) return false;
                    objects.ChangeFont(fontId);
                    break;
                default:
                    return false;
            }
            // Ex: its action or its text changed
            WebFocusText = false;
            OnWebChanged?.Invoke();
            return true;
        }

        // The colors of the selected balloon: names of UIPaletteColors (empty: the ones of the prefab)
        public bool WebBalloonColors(string bgColor, string fontColor) {
            if (!(Scenario.Instance.sceneObjectsManager.selected is WordBalloon) || WebSelected == null)
                return false;
            Scenario.Instance.sceneObjectsManager.ChangeBalloonColors(bgColor ?? "", fontColor ?? "");
            OnWebChanged?.Invoke();
            return true;
        }

        bool savingFromWeb;
        bool webPublic;

        // Saves it with that name, and public or not. Without going back nor asking: the page says it is saved
        public void WebSave(string name, bool isPublic) {
            if (savingFromWeb)
                return; // that one answers
            WebCancelReplace();
            storyName.text = name ?? "";
            savingFromWeb = true;
            webPublic = isPublic;
            saveAndPublish = isPublic;
            InitSaving();
        }

        void OnWebSavedDone(bool ok, string id) {
            if (!ok) {
                savingFromWeb = false;
                Events.OnLoading(false);
                OnWebSaved?.Invoke(false);
                return;
            }
            // Its privacy, also to make a public one private again
            if (Data.Instance.scenesData.GetMeta(id) == null) {
                FinishWebSave(true);
                return;
            }
            Data.Instance.scenesData.SaveInfo(id, webPublic, new List<string>(), (done, _) => FinishWebSave(done));
        }

        void FinishWebSave(bool ok) {
            savingFromWeb = false;
            Events.OnLoading(false);
            OnWebChanged?.Invoke();
            OnWebSaved?.Invoke(ok);
        }

        // Asked in the page: the app goes back to its home, and the page is told the editor closed
        // Made or edited from the minigame editor: back to it as it was last saved (the page asks before losing
        // changes). If it was saved, the minigame uses it (MiniGameEditorScreen.ReturnFromCreating, on the home)
        public void WebLeave() {
            WebCameraClose();
            CancelSelection();
            if (IsPlaying)
                StoryMakerEvents.OnTimelinePlay(false);
            SetChangesMade(false);
            StoryMakerEvents.SetEditing(false);
            UIManager.Instance.Home();
        }

        public void WebDelete() {
            if (CanDelete)
                OnConfirm(true);
        }

        [SerializeField] float scaleFactor = 30;
        public void Scale(bool up) {
            if (Scenario.Instance.sceneObjectsManager.selected != null) {
                float r = Scenario.Instance.sceneObjectsManager.selected.transform.localScale.x;
                if (up) r += scaleFactor; else r -= scaleFactor;
                Scenario.Instance.sceneObjectsManager.selected.Resize(r);
                Scenario.Instance.sceneObjectsManager.Commit(Scenario.Instance.sceneObjectsManager.selected);
            }
        }
        public void Rotate(bool left) {
            if (Scenario.Instance.sceneObjectsManager.selected != null) {
                float value = 7.5f;
                float r = Scenario.Instance.sceneObjectsManager.selected.GetData().rot;
                if (left) r += value; else r -= value;
                Scenario.Instance.sceneObjectsManager.selected.Rotate(r);
                Scenario.Instance.sceneObjectsManager.Commit(Scenario.Instance.sceneObjectsManager.selected);
            }
        }
    }
}
