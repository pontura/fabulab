using BoardItems.BoardData;
using BoardItems.Characters;
using OnBoarding;
using UnityEngine;
using Yaguar.StoryMaker.Editor;

namespace UI.MainApp
{
    public class ObjectsEdition : MainScreen
    {
        bool MyObject;
        [SerializeField] SceneObjectsPanel sceneObjectsPanel;
        [SerializeField] DragAndDropUI dragAndDropUI;
        [SerializeField] GameObject DoneBtn;
        [SerializeField] bool changesMade;

        void OnToggle(bool isOn)
        {
            UIManager.Instance.boardUI.snap = isOn;
        }
        protected override void ShowScreen(UIManager.screenType type)
        {
            switch (type)
            {
                case UIManager.screenType.WorkDetail:
                    break;
                case UIManager.screenType.Creation_Objects:
                    AudioManager.Instance.musicManager.Play("album");
                    sceneObjectsPanel.Init();                   
                    Events.OnBodyPartActive(CharacterPartsHelper.parts.BODY);
                    switch (Data.Instance.sObjectsData.Type)
                    {
                        case BoardItems.BoardData.SObjectData.types.generic:
                            Events.Zoom(ZoomStates.NONE, false); 
                            Events.ShowUndo(true);
                            break;
                        case BoardItems.BoardData.SObjectData.types.background:
                            Events.Zoom(ZoomStates.BACKGROUND, false);
                            Events.ShowUndo(false);
                            break;
                    }
                    UIManager.Instance.boardUI.activeBoardItem.Init();
                    if (!StoryMakerEvents.isEditing)
                        SetChangesMade(false);
                    changesMade = false;
                    Show(true);
                  //  savePanel.SetActive(false);
                    dragAndDropUI.SetOn(true);
                    dragAndDropUI.Init();
                    //if (StoryMakerEvents.isEditing)  Done(); // por si llegas desde la historia te manda al Save directamente.
                    break;
                default:
                    Show(false);
                    break;
            }
        }
        private void Start()
        {
          //  Events.ActivateUIButtons += OnActivateUIButtons;
            Events.SetChangesMade += SetChangesMade;
        }
        public override void OnDestroyed() 
        {
          //  Events.ActivateUIButtons -= OnActivateUIButtons;
            Events.SetChangesMade -= SetChangesMade;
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
            string soID = Data.Instance.sObjectsData.GetCurrent();
            PropMetaData soMD = Data.Instance.sObjectsData.userMetaData.Find(x => x.id == soID);
            if (soMD != null) {
                SaveWork();
            } else {
                SaveNew();
            }
            FabulabAnalytics.LogEvent("object_save_clicked");
        }
        void SaveNew() {
            // The work shown (of another user) is the one the new one comes from: it keeps its creators
            string shown = Data.Instance.sObjectsData.GetCurrent();
            if (!string.IsNullOrEmpty(shown))
                Data.Instance.sObjectsData.CopySourceId = shown;
            Data.Instance.sObjectsData.SetCurrentID("");
            Invoke("SaveWork", 0.1f);
        }
        void SaveWork()
        {
            Events.OnNewBodyPartSelected(null);
            UIManager.Instance.boardUI.items.FinishAppearing(); // no piece still coming in in the picture
            UIManager.Instance.boardUI.screenshot.TakeShot(Vector2Int.zero, OnTakeShotDone);
            UIManager.Instance.boardUI.toolsMenu.SetOff();
        }
        public void OnTakeShotDone(Texture2D tex)
        {
            UIManager.Instance.workDetailUI.SetTexture(tex);
            Events.OnLoadingParent(null,()=> Data.Instance.sObjectsData.SaveSO(tex, OnSoSaved));            
        }
        void OnSoSaved(SObjectData soData)
        {
            // An object made from a background: back to the background, with it
            if (BackgroundObjectCreation.IsActive) {
                BackgroundObjectCreation.OnObjectSaved(soData);
                return;
            }
            if(StoryMakerEvents.isEditing)
            {   
                UIManager.Instance.BackToStory(soData);
            }
        }

        [SerializeField] OnBoarding_Movie onboarding_Objects;
        [SerializeField] OnBoarding_Movie onboarding_BG;
        public void HelpClicked()
        {
             switch (Data.Instance.sObjectsData.Type)
            {
                case BoardItems.BoardData.SObjectData.types.generic:                    
                    onboarding_Objects.Help();
                    break;
                case BoardItems.BoardData.SObjectData.types.background:                    
                    onboarding_BG.Help();
                    break;
            }
        }
       
    }

}