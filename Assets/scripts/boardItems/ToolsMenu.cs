using BoardItems.UI;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BoardItems
{
    public class ToolsMenu : MonoBehaviour
    {
        [SerializeField] private ToolsSubMenu subMenu;
        public ToolsSubMenu SubMenu => subMenu;
        ItemData itemData;
        InputManager inputManager;
        public Button rotate;
        public Button scale;
        public Button clonate;
        public Button colorize;
        public GameObject arrow;
        public Image bg;
        Vector3 pos;

        public void Init(ItemData itemData, Vector3 pos, InputManager inputManager) {
            this.pos = pos;
            this.itemData = itemData;
            this.inputManager = inputManager;
            gameObject.SetActive(true);
            arrow.transform.position = pos;
            bool isBoardingItemManager = false;
            if (itemData != null)
                isBoardingItemManager = itemData.IsBoardingItemManager();

            //clonate.gameObject.SetActive(!isBoardingItemManager);
            colorize.gameObject.SetActive(!isBoardingItemManager);
        }
        // The tools of a whole part (group on): its handles rotate / scale every item of it
        // Every button acts on all the items of the group. The colors and the actions shown are the ones of the item
        // clicked
        public void InitGroupTools(InputManager inputManager, Vector3 pos) {
            this.pos = pos;
            ItemInScene clicked = UIManager.Instance.boardUI.items.GetItemSelected();
            this.itemData = clicked != null ? clicked.data : null;
            this.inputManager = inputManager;
            gameObject.SetActive(true);
            arrow.transform.position = pos;
            colorize.gameObject.SetActive(itemData != null && !itemData.IsBoardingItemManager());
        }

        GroupSelection Group => inputManager != null ? inputManager.Group : null;

        // The action on each item of the group: as if each one were the selected one (the clicked one is selected again
        // at the end)
        void ForEachInGroup(GroupSelection group, System.Action<ItemInScene> action) {
            Items items = UIManager.Instance.boardUI.items;
            ItemInScene clicked = items.GetItemSelected();
            foreach (ItemInScene item in new System.Collections.Generic.List<ItemInScene>(group.Items)) {
                if (item == null) continue;
                items.SetItemSelected(item);
                action(item);
            }
            if (clicked != null) items.SetItemSelected(clicked);
        }
        public void SetBGColors() {
            subMenu.Init(null, pos, ToolsSubMenu.types.BG_COLORS);
            gameObject.SetActive(false);
        }
        public void Close() {
            inputManager.OnCloseTools(InputManager.states.IDLE);
        }
        public void SetOff() {
            //AudioManager.Instance.uiSfxManager.PlayTransp("pop", -2, 0.5f);
            gameObject.SetActive(false);
        }
        public void Delete() {
            GroupSelection group = Group;
            if (group != null) {
                Events.OnPopupTopSignalText("Grupo borrado");
                Items items = UIManager.Instance.boardUI.items;
                foreach (ItemInScene item in new System.Collections.Generic.List<ItemInScene>(group.Items))
                    if (item != null) items.Delete(item);
                inputManager.OnCloseTools(InputManager.states.IDLE);
                UIManager.Instance.undoManager.OnNewStep();
                return;
            }
            Events.OnPopupTopSignalText("Item borrado");
            inputManager.Delete();
            inputManager.OnCloseTools(InputManager.states.IDLE);
        }
        // Scale and rotate are the two modes of the corner handles: the button of the active one is disabled
        public void Rotate() {
            inputManager.SetHandleMode(InputManager.handleModes.ROTATE);
        }
        public void Scale() {
            inputManager.SetHandleMode(InputManager.handleModes.SCALE);
        }
        public void SetHandleModeButtons(InputManager.handleModes mode) {
            scale.interactable = mode != InputManager.handleModes.SCALE;
            rotate.interactable = mode != InputManager.handleModes.ROTATE;
        }
        public void Color() {
            subMenu.Init(itemData, pos, ToolsSubMenu.types.COLORS);
            gameObject.SetActive(false);
        }
        public void Actions() {
            subMenu.Init(itemData, pos, ToolsSubMenu.types.ACTIONS);
            gameObject.SetActive(false);
        }
        public void Clonate() {
            GroupSelection group = Group;
            bool isSO = UIManager.Instance.part == Characters.CharacterPartsHelper.parts.BODY;
            if (group != null) {
                // The whole group cloned, a little to the right (the clones are part of the group too)
                Events.OnPopupTopSignalText("Grupo clonado");
                ForEachInGroup(group, item => {
                    if (isSO) ClonateSO(item);
                    else ClonateItemInAvatar(item);
                });
                group.Refresh();
                UIManager.Instance.undoManager.OnNewStep();
                return;
            }
            Events.OnPopupTopSignalText("Objeto clonado");
            ItemInScene itemToClonate = UIManager.Instance.boardUI.items.GetItemSelected();
            if (isSO) ClonateSO(itemToClonate);
            else ClonateItemInAvatar(itemToClonate);
            inputManager.OnCloseTools(InputManager.states.IDLE);
            UIManager.Instance.undoManager.OnNewStep();
        }
        void ClonateSO(ItemInScene itemToClonate) {
            itemToClonate.SetTools(false);
            GameObject go = Instantiate(itemToClonate.gameObject, itemToClonate.transform.parent);
            ItemInScene clon = go.GetComponent<ItemInScene>();
            clon.data.ClonateFrom(itemToClonate.data);
            clon.data.position.x = itemToClonate.data.position.x + 0.25f;
            clon.data.SetTransformByData();
        }
        void ClonateItemInAvatar(ItemInScene itemToClonate) {
            Vector3 itemPos = itemToClonate.data.position;
            ItemInScene newItem = UIManager.Instance.boardUI.items.Clonate(itemPos);
            newItem.data.ClonateFrom(itemToClonate.data);
            newItem.transform.SetParent(itemToClonate.transform.parent);
            newItem.transform.position = itemToClonate.transform.position + new Vector3(0.2f, 0, 0);
            newItem.transform.rotation = itemToClonate.transform.rotation;
            newItem.transform.localScale = itemToClonate.transform.localScale;
        }
        // Group: each item goes to the back / front keeping the order they have among them
        public void MoveBack() {
            GroupSelection group = Group;
            if (group != null) {
                Events.OnPopupTopSignalText("Grupo al fondo");
                // Last to first: the first one ends up at the very back
                System.Collections.Generic.List<ItemInScene> list = new System.Collections.Generic.List<ItemInScene>(group.Items);
                list.Reverse();
                MoveInGroup(list, items => items.MoveBack());
                return;
            }
            Events.OnPopupTopSignalText("Item al fondo");
            UIManager.Instance.boardUI.items.MoveBack();
            inputManager.OnCloseTools(InputManager.states.IDLE);
            UIManager.Instance.undoManager.OnNewStep();
        }
        public void MoveUp() {
            GroupSelection group = Group;
            if (group != null) {
                Events.OnPopupTopSignalText("Grupo al frente");
                MoveInGroup(new System.Collections.Generic.List<ItemInScene>(group.Items), items => items.MoveUp());
                return;
            }
            Events.OnPopupTopSignalText("Item al frente");
            UIManager.Instance.boardUI.items.MoveUp();
            inputManager.OnCloseTools(InputManager.states.IDLE);
            UIManager.Instance.undoManager.OnNewStep();
        }
        void MoveInGroup(System.Collections.Generic.List<ItemInScene> list, System.Action<Items> move) {
            Items items = UIManager.Instance.boardUI.items;
            ItemInScene clicked = items.GetItemSelected();
            foreach (ItemInScene item in list) {
                if (item == null) continue;
                items.SetItemSelected(item);
                move(items);
            }
            if (clicked != null) items.SetItemSelected(clicked);
            inputManager.OnCloseTools(InputManager.states.IDLE);
            UIManager.Instance.undoManager.OnNewStep();
        }
        public void ResetBtn() {
            GroupSelection group = Group;
            if (group != null) {
                group.RotateBy(Data.Instance.settings.snapAngle);
                UIManager.Instance.undoManager.OnNewStep();
                return;
            }
            UIManager.Instance.boardUI.items.RotateSnaped();
            //inputManager.OnCloseTools(InputManager.states.IDLE);
        }
        public void ScaleSnaped(bool up) {
            Events.OnPopupTopSignalText("Escalado snap " + up.ToString());
            GroupSelection group = Group;
            if (group != null) {
                float step = Data.Instance.settings.snapScale;
                group.ScaleBy(up ? 1 + step : Mathf.Max(0.01f, 1 - step));
            } else
                UIManager.Instance.boardUI.items.ScaleSnaped(up);
            UIManager.Instance.undoManager.OnNewStep();
            //inputManager.OnCloseTools(InputManager.states.IDLE);
        }

        public void FlipX() {
            Events.OnPopupTopSignalText("Espejado horizontal");
            GroupSelection group = Group;
            if (group != null)
                group.FlipX();
            else
                UIManager.Instance.boardUI.items.FlipX();
            UIManager.Instance.undoManager.OnNewStep();
        }
    }
}