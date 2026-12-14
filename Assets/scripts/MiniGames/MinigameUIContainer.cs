using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

namespace MiniGames
{
    // A piece of the UI of a minigame that takes its colors (MiniGameConfig.uiBackgroundColor and uiFontColor) and its
    // font (MiniGameConfig.uiFont): its background, its title and every text inside it. The screens style every one
    // they have inside (ApplyAll)
    public class MinigameUIContainer : MonoBehaviour
    {
        [SerializeField] private Image bg;
        public TMP_Text fieldTitle;

        // The colors and fonts of the prefab: back to them when the minigame has none ("Auto")
        Color defaultBg;
        Color defaultFont;
        bool hasDefaults;
        readonly Dictionary<TMP_Text, TMP_FontAsset> defaultFonts = new Dictionary<TMP_Text, TMP_FontAsset>();

        // backgroundColor, fontColor: names of UIPaletteColors (empty: the colors of the prefab)
        public void SetColors(string backgroundColor, string fontColor)
        {
            if (!hasDefaults) {
                hasDefaults = true;
                if (bg != null) defaultBg = bg.color;
                if (fieldTitle != null) defaultFont = fieldTitle.color;
            }
            if (bg != null)
                bg.color = UIPaletteColors.TryGet(backgroundColor, out Color bgColor) ? bgColor : defaultBg;
            if (fieldTitle != null)
                fieldTitle.color = UIPaletteColors.TryGet(fontColor, out Color fontColorValue) ? fontColorValue : defaultFont;
        }

        // font: the id of a font of FontAssets, as text (empty or not found: the fonts of the prefab). Every text
        // inside, also the inactive ones
        public void SetFont(string font)
        {
            TMP_FontAsset asset = GetFont(font);
            foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true)) {
                if (!defaultFonts.ContainsKey(text))
                    defaultFonts[text] = text.font;
                TMP_FontAsset target = asset != null ? asset : defaultFonts[text];
                if (target != null && text.font != target)
                    text.font = target;
            }
        }

        // Styles every container inside root (also the inactive ones)
        public static void ApplyAll(Component root, string backgroundColor, string fontColor, string font = null)
        {
            if (root == null) return;
            foreach (MinigameUIContainer container in root.GetComponentsInChildren<MinigameUIContainer>(true)) {
                container.SetColors(backgroundColor, fontColor);
                container.SetFont(font);
            }
        }

        // --- The fonts: the ones of the balloons of the stories (FontAssets), saved by their id as text ---

        static FontAssets fontList;

        // The one of the story maker. Before its Scenario is ready (ex: the settings are made in an Awake): the one
        // already loaded (the scene references it)
        static FontAssets FontList {
            get {
                if (fontList != null) return fontList;
                if (Scenario.Instance != null && Scenario.Instance.sceneObjectsManager != null)
                    fontList = Scenario.Instance.sceneObjectsManager.FontAssets;
                if (fontList == null) {
                    FontAssets[] loaded = Resources.FindObjectsOfTypeAll<FontAssets>();
                    if (loaded.Length > 0) fontList = loaded[0];
                }
                return fontList;
            }
        }

        // Null: empty, not a number or not one of the fonts
        public static TMP_FontAsset GetFont(string font)
        {
            FontAssets fonts = FontList;
            if (fonts == null || fonts.fonts == null || string.IsNullOrEmpty(font) || !int.TryParse(font, out int id))
                return null;
            Yaguar.StoryMaker.Editor.Fonts found = fonts.fonts.Find(f => f != null && f.Id == id);
            return found != null ? found.fontAsset : null;
        }

        // The fonts to choose from: their value (the id as text) and their name. Empty when there are none
        public static void GetChoices(List<string> values, List<string> labels)
        {
            FontAssets fonts = FontList;
            if (fonts == null || fonts.fonts == null) return;
            foreach (Yaguar.StoryMaker.Editor.Fonts f in fonts.fonts) {
                if (f == null || f.fontAsset == null) continue;
                string value = f.Id.ToString();
                if (values.Contains(value)) continue;
                values.Add(value);
                labels.Add(NameOf(f.fontAsset));
            }
        }

        // "Grandstander ExtraBold", "Aladin"
        static string NameOf(TMP_FontAsset asset)
        {
            string family = asset.faceInfo.familyName;
            string style = asset.faceInfo.styleName;
            if (string.IsNullOrEmpty(family)) return asset.name.Replace(" SDF", "");
            return string.IsNullOrEmpty(style) || style == "Regular" ? family : family + " " + style;
        }
    }
}
