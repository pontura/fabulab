using BoardItems;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    // Toggle of the paint mode. Turning it on opens the color picker (ToolsSubMenu): choosing a color paints thumb
    // with it and, while on, every item clicked is painted with that color. Closing the picker without choosing, or
    // clicking the toggle again, turns it off. Its button calls Toggle()
    public class ColorizeButton : ToggleButton
    {
        [SerializeField] private Image thumb;
        [SerializeField] private PalettesManager.paletteNames palette = PalettesManager.paletteNames.BASICA;
        Color thumbDefaultColor;

        void Start()
        {
            if (thumb != null)
                thumbDefaultColor = thumb.color;
            Init(OnToggled, false);
        }
        void OnDisable()
        {
            if (isOn && UIManager.Instance != null) // null: the scene is being unloaded
            {
                Force(false);
                OnToggled(false);
            }
        }
        InputManager InputManager => UIManager.Instance.inputManager;
        ToolsSubMenu SubMenu => InputManager.toolsMenu.SubMenu;

        void OnToggled(bool on)
        {
            if (on)
            {
                InputManager.SetPaintColor(null);
                SubMenu.InitColorPicker(palette, Input.mousePosition, OnColorPicked, OnPickCanceled);
            }
            else
            {
                SubMenu.CloseColorPicker();
                InputManager.SetPaintColor(null);
                if (thumb != null)
                    thumb.color = thumbDefaultColor;
            }
        }
        void OnColorPicked(PalettesManager.colorNames color)
        {
            if (thumb != null)
                thumb.color = Data.Instance.palettesManager.GetColorsByName(color)[0];
            InputManager.SetPaintColor(color);
        }
        void OnPickCanceled()
        {
            if (!isOn) return;
            Force(false);
            OnToggled(false);
        }
    }
}
