using System.Runtime.Serialization.Formatters;
using BoardItems.BoardData;
using BoardItems.Characters;
using OnBoarding;
using UnityEngine;
using Yaguar.StoryMaker.DB;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp
{
    public class CharacterEdition : MainScreen
    {        
        [SerializeField] GameObject tools;
        [SerializeField] bool isMyAvatar;
        public bool isPreview;
        [SerializeField] GameObject pictureBtn;
        [SerializeField] GameObject bgColorsBtn;
        //[SerializeField] GameObject savePanel;
        //[SerializeField] GameObject savePartButton;
        //[SerializeField] GameObject deletePartButton;
        //[SerializeField] GameObject saveNewCharacterButton;
        //[SerializeField] GameObject saveCharacterButton;
        [SerializeField] GameObject[] togglePreviewParts;
        [SerializeField] PresetsUI presetsUI;
        [SerializeField] PreviewUI previewUI;
        [SerializeField] GameObject DoneBtn;
        [SerializeField] bool changesMade;
        [SerializeField] CharactersGames charactersGames;

        protected override void ShowScreen(UIManager.screenType type)
        {
            switch (type)
            {
                case UIManager.screenType.WorkDetail:
                    break;
                case UIManager.screenType.Creation_Character:
                    AudioManager.Instance.musicManager.Play("album");
                    if(!StoryMakerEvents.isEditing)
                        SetChangesMade(false);
                  //  SetButtons();
                    Show(true);
                   // savePanel.SetActive(false);
                    Invoke("Delayed", 0.1f);
                    charactersGames.Show(Data.Instance.charactersData.Game);
                    break;
                default:
                    Show(false);
                    break;
            }
        }

        private void Start()
        {
           // Events.ActivateUIButtons += OnActivateUIButtons;
            Events.SetChangesMade += SetChangesMade;
        }
        public override void OnDestroyed() 
        {
           // Events.ActivateUIButtons -= OnActivateUIButtons;
            Events.SetChangesMade -= SetChangesMade;
        }   
        void Delayed()
        {
            string chID = Data.Instance.charactersData.GetCurrent();
            isMyAvatar = Data.Instance.charactersData.IsMyCharacter(chID);
            bool isEditingCharacter = false;

            print("SetTogglePreview chID: " + chID + " isMyavatar: " + isMyAvatar);

            if (chID == "" || isMyAvatar)
                isEditingCharacter = true;

            isPreview = !isEditingCharacter;

            if(chID == "" || isMyAvatar)
            {   
                DoneBtn.SetActive(true);   
            }
            else
            {            
                DoneBtn.SetActive(false);     
               // bgColorsBtn.SetActive(false);
            }

            bool openOthersInEdition = UIManager.Instance.OpenOthersInEdition;
            UIManager.Instance.OpenOthersInEdition = false;
            if ((StoryMakerEvents.isEditing && UIManager.Instance.IsEditingWorkFromStory)
                || MiniGames.Editing.MiniGameCreation.IsCreating(MiniGames.Editing.MiniGameOptionKind.Character)
                || openOthersInEdition)
            {
                // Editing a character of the story or of a minigame (also of another user, saved as a new one): edition mode
                Events.ShowUndo(true);
                isPreview = false;
                DoneBtn.SetActive(true);
                SetTogglePreview();
            }
            else if (StoryMakerEvents.isEditing)
            {
                Events.ShowUndo(true);
                Done();
            }
            else
            {
                SetTogglePreview();
                Events.ShowUndo(false);
            }
            //tools.SetActive(chID == "" || isMyAvatar);
            tools.SetActive(!Data.Instance.charactersData.Game);

        }
        public void PlayGame()
        {
            tools.SetActive(true);
            charactersGames.Show(false);
            CharacterMetaData c = Data.Instance.charactersData.GetUserCharacterForGame(Data.Instance.charactersData.gameTag);
            if( c != null)
                UIManager.Instance.LoadWork(BoardUI.editingTypes.CHARACTER, c.id);
            else
            {                
                UIManager.Instance.boardUI.items.DeleteAll();
                TogglePreview();
            }
        }
        public void TogglePreview()
        {
            string chID = Data.Instance.charactersData.GetCurrent();
            if(chID != "" || !isMyAvatar)
            {
                Data.Instance.sObjectsData.SetCurrentID("");                
                DoneBtn.SetActive(true);     
            }
           // if (!isMyAvatar) DoneBtn.SetActive(true); // si venias viendo un character de otro te permite guardar una copia, pero si es tu avatar te muestra el boton de guardar desde el principio.
            isPreview = !isPreview;
            SetTogglePreview();
        }
        void SetTogglePreview()
        {
            print("SetTogglePreview isPreview: " + isPreview + " isMyAvatar: " + isMyAvatar);
            string key = isPreview ? "get" : "drop";
            AudioManager.Instance.sfxManager.Play(key);
            if (!isPreview)
            {
                pictureBtn.SetActive(false);
                togglePreviewParts[0].SetActive(false);
                togglePreviewParts[1].SetActive(true);
                presetsUI.gameObject.SetActive(true);
                presetsUI.Init();
                previewUI.SetOff();
            }
            else
            {
                pictureBtn.SetActive(isMyAvatar);
                togglePreviewParts[0].SetActive(true);
                togglePreviewParts[1].SetActive(false);
                previewUI.Init();
                presetsUI.gameObject.SetActive(false);
                presetsUI.SetOff();
            }
        }
        void SetChangesMade(bool _changesMade)
        {
            this.changesMade = _changesMade;
            UIManager.Instance.hasUnsavedChanges = this.changesMade;
        }
        
        //private void OnActivateUIButtons(bool isOn)
        //{
        //    DoneBtn.SetActive(isOn);
        //}
        public void Done()
        {
            string anim = Data.Instance.characterAnimsManager.defaultEdit.name;
            Events.OnCharacterAnim("", anim);
           // savePanel.SetActive(true);
            //UIManager.Instance.boardUI.SaveWork();
            UIManager.Instance.boardUI.toolsMenu.SetOff();
            isPreview = true;
            SetTogglePreview();
          //  OnActivateUIButtons(false);
           // SetButtons();
        }
        public void SavePart()
        {
            savingPart = true;
            Events.EmptyCharacterItemsButExlude((CharacterPartsHelper.parts)(int)UIManager.Instance.zoomManager.currentZoom);
            UIManager.Instance.zoomManager.Zoom(UIManager.Instance.zoomManager.currentZoom);
         //   savePanel.SetActive(false);
            Invoke("SavePartDelayed", 1);
        }
        void SavePartDelayed()
        {
            SaveWork();
        }
        public void DeletePart()
        {
            string presetID = Data.Instance.charactersData.PresetID;
            string partID = UIManager.Instance.zoomManager.lastZoom.ToString();
            FirebaseStoryMakerDBManager.Instance.DeleteBodypartPreset(presetID, partID, OnPartDeleted);
        }
        void OnPartDeleted(string result)
        {
            Debug.Log("DeletePart: " + result);
        }
        void SaveNew()
        {
            savingPart = false;
            Events.SetCharacterIdle("");
          //  savePanel.SetActive(false);
            // The work shown (of another user) is the one the new one comes from: it keeps its creators
            string shown = Data.Instance.charactersData.GetCurrent();
            if (!string.IsNullOrEmpty(shown))
                Data.Instance.charactersData.CopySourceId = shown;
            Data.Instance.charactersData.SetCurrentID("");
            Invoke("SaveWork", 0.1f);
        }
        public void OnSaveClicked()// Guarda la version editada del personaje.
        {
            if (isPreview)
            {
                Save();
            }
            else
            {
                TogglePreview();
                Invoke("Save", 0.5f);
            }

            FabulabAnalytics.LogEvent("character_save_clicked");
        }
        void Save()
        {
            string chID = Data.Instance.charactersData.GetCurrent();
            CharacterData ch = Data.Instance.charactersData.GetUserCharacter(chID);
            if (ch != null)
            {
                savingPart = false;
                Events.SetCharacterIdle("");
                //   savePanel.SetActive(false);
                SaveWork();
            }
            else
            {
                SaveNew();
            }
        }
        void SaveWork()
        {
            Events.OnNewBodyPartSelected(null);
            UIManager.Instance.boardUI.items.FinishAppearing(); // no piece still coming in in the picture
            UIManager.Instance.boardUI.screenshot.TakeShot(Vector2Int.zero, OnTakeShotDone);
        }
        // Told once the profile picture is uploaded (true), or when it could not be taken (false)
        System.Action<bool> profilePictureDone;

        // The same as the picture button, told when it is uploaded (the web editor makes the photo with no one pressing it)
        public void TakeProfilePicture(System.Action<bool> onDone)
        {
            profilePictureDone = onDone;
            SaveProfilePic();
        }

        public void SaveProfilePic()
        {
            print("SaveProfilePic");
            Events.OnBodyPartActive(CharacterPartsHelper.parts.HEAD);
            Events.Zoom(ZoomStates.HEAD, true);
          //  savePanel.SetActive(false);
            Invoke("SaveProfilePicDelayed", 1);
        }
        void SaveProfilePicDelayed()
        {
            UIManager.Instance.boardUI.items.FinishAppearing(); // no piece still coming in in the picture
            UIManager.Instance.boardUI.screenshot.TakeShot(Data.Instance.charactersData.ThumbSize, SaveProfilePictureDone);
        }
        public void SaveProfilePictureDone(Texture2D tex)
        {
            /*string thumb = System.Convert.ToBase64String(tex.EncodeToPNG());
            FirebaseStoryMakerDBManager.Instance.SaveProfilePicture(thumb);*/
            System.Action<bool> onDone = profilePictureDone;
            profilePictureDone = null;
            if (tex == null) {
                onDone?.Invoke(false);
                return;
            }
            FirebaseStoryMakerDBManager.Instance.SaveProfilePicture(tex, (timestamp) => {
                Data.Instance.cacheData.SaveImageCache("profile", Data.Instance.userData.userDataInDatabase.uid, tex.EncodeToJPG(), timestamp);
                Events.OnProfilePictureUpdated(tex);
                onDone?.Invoke(true);
            });
        }
       
        bool savingPart = false;
        public void OnTakeShotDone(Texture2D tex)
        {
            UIManager.Instance.workDetailUI.SetTexture(tex);

            if(savingPart)
                Data.Instance.charactersData.SavePartCharacter(tex, (CharacterPartsHelper.parts)(int)UIManager.Instance.zoomManager.currentZoom);
            else {
                Events.OnLoadingParent(null, () => Data.Instance.charactersData.SaveCharacter(tex, OnSaved));
            }
                
        }

        private void OnSaved(bool success, string id)
        {
            if(!isMyAvatar) DoneBtn.SetActive(false);
            Events.OnPopupTopSignalText("Personaje guardado");
            Events.OnSaveCharacterDone();
            if(StoryMakerEvents.isEditing)
                UIManager.Instance.BackToStoryFromAvatar(id);
            else if (MiniGames.Editing.MiniGameCreation.IsCreating(MiniGames.Editing.MiniGameOptionKind.Character))
                UIManager.Instance.Home(); // back to the minigame editor (MiniGameEditorScreen), that uses it
        }

        [SerializeField] OnBoarding_Movie onboarding_Movie;
        public void HelpClicked()
        {
            onboarding_Movie.Help();
        }
    }

}