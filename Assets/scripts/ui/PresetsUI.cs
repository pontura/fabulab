using BoardItems.Characters;
using Common.UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class PresetsUI : MonoBehaviour
    {
        [SerializeField] GameObject adminSavePreset;
        [SerializeField] PresetsSelector presetsSelector;
        [SerializeField] Transform dragAndDropContainer;
        [SerializeField] DragAndDropUI dragAndDropUI;
        public TabController tabs;
        [SerializeField] ToggleButton toggleButton;
        [SerializeField] GameObject presetsDragAndDropToggleGO;
        [SerializeField] ToggleButton snapToggle;
        [SerializeField] GameObject deleteAll;
        [SerializeField] GameObject paintButton;
        [SerializeField] GameObject undo;

        public bool isPreset;
        int lastPartID;
        void OnToggle(bool isOn)
        {
            int val = isOn ? 0 : -3;
            AudioManager.Instance.uiSfxManager.PlayTransp("drop", val, 0.5f);
            UIManager.Instance.boardUI.snap = isOn;
        }
        public void SetOff()
        {
            paintButton.gameObject.SetActive(false);
            deleteAll.gameObject.SetActive(false);
            snapToggle.Show(false);
            Events.ShowUndo(false); 
        }
        string characterEditorID = "";
        public void Init()
        {
            adminSavePreset.SetActive(false);
            paintButton.gameObject.SetActive(true);
            deleteAll.gameObject.SetActive(true);

            if (Data.Instance.sObjectsData.Type == BoardItems.BoardData.SObjectData.types.generic)
                Events.ShowUndo(true);
            else
                Events.ShowUndo(false);

            snapToggle.Init(OnToggle, UIManager.Instance.boardUI.snap);
            dragAndDropUI.transform.SetParent(dragAndDropContainer);
            dragAndDropUI.Init();
            isPreset = true;
            gameObject.SetActive(true);
            Events.EditMode(true);
            Events.OnCharacterAnim(characterEditorID, Data.Instance.characterAnimsManager.defaultEdit.name);
            tabs.Init(OnTabClicked, 0);
            SetToggle();
        }
        public void OnTabClicked(int id)
        {
            if(id!= lastPartID-1)
                AudioManager.Instance.uiSfxManager.PlayNextScale("click", new int[] { -3, 0, 2, 5 });
            Events.OnPresetReset(); // Resetea si hay un preset abierto
            print(" preset clicked:" + id);
            //isPreset = true; 
            SetToggle();
            id += 1;
            lastPartID = id;
            dragAndDropContainer.gameObject.SetActive(false);
            presetsDragAndDropToggleGO.SetActive(true);
            if (id > 4) id += 2; // porque las manos y los pies ocupan 2 ids:
            if(id == 9) // arms and legs
            {
                adminSavePreset.SetActive(false);
                isPreset = true;
                presetsDragAndDropToggleGO.SetActive(false);
                Events.Zoom(0, false);
                Events.OnBodyPartActive(CharacterPartsHelper.parts.none);
                PresentsOn(9);
            }
            else
            {
                if(Data.Instance.userData.isAdmin)
                    adminSavePreset.SetActive(true);
                ZoomStates part = (ZoomStates)id;
                Events.OnBodyPartActive((CharacterPartsHelper.parts) id);
                Events.Zoom(part, false);
                if (isPreset) 
                    PresentsOn(id);
                else
                    DragAndDrop();
            }

            Events.OnCharacterPartAnim(characterEditorID, (CharacterPartsHelper.parts)id);
        }
        public void DragAndDrop()
        {
            isPreset = false;
            presetsSelector.gameObject.SetActive(false);
            dragAndDropContainer.gameObject.SetActive(true);
            dragAndDropUI.SetOn(true);
            Events.DragAndDropActive(true);
            SetToggle();
        }
        public void PresentsOn(int id)
        {
            presetsSelector.SetOn(true, id);
            Events.DragAndDropActive(false);
        }
        public void Toggle()
        {
            this.isPreset = !isPreset;
            string key = isPreset ? "get" : "drop";
            AudioManager.Instance.sfxManager.Play(key);

            SetToggle();

            if (isPreset)
                OnTabClicked(lastPartID-1);
            else
                DragAndDrop();
        }
        void SetToggle()
        {

            if (isPreset)
            {
                snapToggle.Show(false);
                toggleButton.Force(true);
            }
            else
            {
                snapToggle.Show(true);
                toggleButton.Force(false);
            } 
        }
        
    }
}
