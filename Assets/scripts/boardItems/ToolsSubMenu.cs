using System.Collections.Generic;
using UI;
using UnityEngine;

namespace BoardItems
{
    public class ToolsSubMenu : MonoBehaviour
    {
        [SerializeField] private Transform container;
        [SerializeField] private SubMenuButton subMenuButton;
        [SerializeField] private Sprite colorImage;
        public GameObject arrow;
        public ItemData itemData;
        public types type;
        public InputManager inputManager;
        int id;

        public enum types
        {
            COLORS,
            ACTIONS,
            BG_COLORS,
            PICK_COLOR // colors of a palette, the one chosen is given to who opened it (see InitColorPicker)
        }
        PalettesManager.colorNames[] pickColors;
        System.Action<PalettesManager.colorNames> OnColorPicked;
        System.Action OnPickCanceled;

        private void Start()
        {
        }
        public void Init(ItemData itemData, Vector3 pos, types type)
        {
            CancelPendingPick();
            Open(itemData, pos, type);
        }
        // Shows the colors of a palette: choosing one calls onPicked, closing without choosing calls onCanceled
        public void InitColorPicker(PalettesManager.paletteNames palette, Vector3 pos,
            System.Action<PalettesManager.colorNames> onPicked, System.Action onCanceled)
        {
            CancelPendingPick();
            pickColors = Data.Instance.palettesManager.GetPaletteData(palette).colors;
            OnColorPicked = onPicked;
            OnPickCanceled = onCanceled;
            Open(null, pos, types.PICK_COLOR);
        }
        // Closes the color picker without calling its callbacks
        public void CloseColorPicker()
        {
            if (type != types.PICK_COLOR || !gameObject.activeSelf) return;
            ClearPick();
            gameObject.SetActive(false);
        }
        // Another menu opening over a pending color picker cancels it
        void CancelPendingPick()
        {
            System.Action canceled = OnPickCanceled;
            ClearPick();
            canceled?.Invoke();
        }
        void ClearPick()
        {
            OnColorPicked = null;
            OnPickCanceled = null;
        }
        void Open(ItemData itemData, Vector3 pos, types type)
        {
            AudioManager.Instance.uiSfxManager.Play("pop", 0.5f);
            Utils.RemoveAllChildsIn(container);
            this.itemData = itemData;
            this.type = type;
            id = 0;
            gameObject.SetActive(true);
            arrow.transform.position = pos;
            switch (type)
            {
                case types.BG_COLORS:
                    foreach (PalettesManager.colorNames colorNames in Data.Instance.palettesManager.backgrounds)
                    {
                        Sprite s = Instantiate(colorImage);
                        print(colorNames);
                        AddButton(s, Data.Instance.palettesManager.GetColorsByName(colorNames));
                    }
                    break;
                case types.COLORS:
                    foreach (PalettesManager.colorNames colorNames in Data.Instance.palettesManager.GetPaletteData(itemData.paletteName).colors)
                    {
                        Sprite s = Instantiate(colorImage);
                        print(colorNames);
                        AddButton(s, Data.Instance.palettesManager.GetColorsByName(colorNames));
                    }
                    break;
                case types.PICK_COLOR:
                    foreach (PalettesManager.colorNames colorNames in pickColors)
                        AddButton(Instantiate(colorImage), Data.Instance.palettesManager.GetColorsByName(colorNames));
                    break;
                case types.ACTIONS:
                    foreach (AnimationsManager.anim animName in itemData.anims)
                    {
                        AnimationsManager.AnimData animData = Data.Instance.animationsManager.GetAnimByName(animName);
                        Sprite s = Instantiate(animData.icon);
                        AddButtonAnims(s, animData);
                    }
                    break;
            }
        }

        void AddButton(Sprite sprite, List<Color> colors)
        {
            SubMenuButton newSubMenuButton = Instantiate(subMenuButton);
            newSubMenuButton.transform.SetParent(container);
            newSubMenuButton.Init(id, sprite, OnClick, colors);
            newSubMenuButton.transform.localScale = Vector2.one;
            id++;
        }
        void AddButtonAnims(Sprite sprite, AnimationsManager.AnimData animData)
        {
            SubMenuButton newSubMenuButton = Instantiate(subMenuButton);
            newSubMenuButton.transform.SetParent(container);
            newSubMenuButton.Init(id, sprite, OnClick);
            newSubMenuButton.transform.localScale = Vector2.one;
            id++;
        }
        public void OnClick(int id)
        {
            switch (type)
            {
                case types.BG_COLORS:
                    PalettesManager.colorNames[] colorNames = Data.Instance.palettesManager.backgrounds;
                    Events.ColorizeBG(colorNames[id]);
                    break;
                case types.COLORS:
                    UIManager.Instance.undoManager.OnNewStep();
                    PalettesManager.PaletteData pData = Data.Instance.palettesManager.GetPaletteData(itemData.paletteName);
                    Events.Colorize(pData.colors[id]);
                    break;
                case types.ACTIONS:
                    AnimationsManager.AnimData animData = Data.Instance.animationsManager.GetAnimByName(itemData.anims[id]);
                    Events.AnimateItem(animData);
                    break;
                case types.PICK_COLOR:
                    System.Action<PalettesManager.colorNames> picked = OnColorPicked;
                    ClearPick();
                    gameObject.SetActive(false);
                    picked?.Invoke(pickColors[id]);
                    break;
            }
        }
        public void Close()
        {
            if (type == types.PICK_COLOR)
            {
                gameObject.SetActive(false);
                CancelPendingPick();
                return;
            }
            gameObject.SetActive(false);
            inputManager.OnCloseTools(InputManager.states.IDLE);
        }
    }
}