using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames
{
    // A piece of the UI of a minigame that takes its colors (MiniGameConfig.uiBackgroundColor and uiFontColor): its
    // background and its title. The screens color every one they have inside (ApplyAll)
    public class MinigameUIContainer : MonoBehaviour
    {
        [SerializeField] private Image bg;
        public TMP_Text fieldTitle;

        // The colors of the prefab: back to them when the minigame has none ("Por defecto")
        Color defaultBg;
        Color defaultFont;
        bool hasDefaults;

        // backgroundColor, fontColor: names of MiniGameUIColors (empty: the colors of the prefab)
        public void SetColors(string backgroundColor, string fontColor)
        {
            if (!hasDefaults) {
                hasDefaults = true;
                if (bg != null) defaultBg = bg.color;
                if (fieldTitle != null) defaultFont = fieldTitle.color;
            }
            if (bg != null)
                bg.color = MiniGameUIColors.TryGet(backgroundColor, out Color bgColor) ? bgColor : defaultBg;
            if (fieldTitle != null)
                fieldTitle.color = MiniGameUIColors.TryGet(fontColor, out Color fontColorValue) ? fontColorValue : defaultFont;
        }

        // Colors every container inside root (also the inactive ones)
        public static void ApplyAll(Component root, string backgroundColor, string fontColor)
        {
            if (root == null) return;
            foreach (MinigameUIContainer container in root.GetComponentsInChildren<MinigameUIContainer>(true))
                container.SetColors(backgroundColor, fontColor);
        }
    }
}
