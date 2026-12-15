using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MiniGames.Editing
{
    // One setting of the minigame (ex: the length of the level): a title and a field, or a title and a dropdown
    // (InitChoice, ex: an animation). MiniGameEditorScreen makes one copy of a template per setting
    public class MinigameEditorSetting : MonoBehaviour
    {
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_InputField inputField;
        [Tooltip("Optional: for the settings chosen from a list. Without it, they are typed in the field")]
        [SerializeField] TMP_Dropdown dropdown;

        // The values of the options of the dropdown (null: it is a field)
        List<string> choiceValues;

        // contentType: ex DecimalNumber for the numbers. onValueChanged is called once the edition ends
        public void Init(string title, string value, Action<string> onValueChanged,
            TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard) {
            SetTitle(title);
            choiceValues = null;
            optionFonts = null;
            if (dropdown != null) dropdown.gameObject.SetActive(false);
            inputField.gameObject.SetActive(true);
            inputField.contentType = contentType;
            inputField.onEndEdit.RemoveAllListeners();
            inputField.onEndEdit.AddListener(text => onValueChanged?.Invoke(text));
            Show(value);
        }

        // A setting chosen from a list: labels shown, and the value of each one (onValueChanged gets the value)
        public void InitChoice(string title, IList<string> labels, IList<string> values, string value, Action<string> onValueChanged) {
            List<TMP_Dropdown.OptionData> options = new List<TMP_Dropdown.OptionData>();
            foreach (string label in labels)
                options.Add(new TMP_Dropdown.OptionData(label, null, Color.white));
            InitChoice(title, options, values, value, onValueChanged);
        }

        // Options with an image (ex: the colors, UIPaletteColors.Options). The dropdown shows them if it has its
        // Caption Image and Item Image assigned
        public void InitChoice(string title, List<TMP_Dropdown.OptionData> options, IList<string> values, string value, Action<string> onValueChanged) {
            if (dropdown == null) {
                Debug.LogWarning("[MinigameEditorSetting] Without a dropdown, \"" + title + "\" is typed in the field", this);
                Init(title, value, onValueChanged);
                return;
            }
            SetTitle(title);
            optionFonts = null;
            choiceValues = new List<string>(values);
            inputField.gameObject.SetActive(false);
            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            dropdown.AddOptions(options);
            dropdown.onValueChanged.AddListener(i => {
                if (i >= 0 && i < choiceValues.Count) onValueChanged?.Invoke(choiceValues[i]);
            });
            Show(value);
        }

        // Shows the value without calling onValueChanged
        public void Show(string value) {
            if (choiceValues != null) {
                int i = choiceValues.IndexOf(value ?? "");
                dropdown.SetValueWithoutNotify(Mathf.Max(0, i));
                ShowFontInCaption();
            } else
                inputField.SetTextWithoutNotify(value ?? "");
        }

        // --- Optional: each option of the dropdown written in its own font (ex: the font setting) ---

        // The font of each option (null: the one of the template). Null: every option in the font of the template
        List<TMP_FontAsset> optionFonts;
        TMP_FontAsset templateCaptionFont;
        bool optionListStyled;

        // Call it after InitChoice, with one font per option
        public void SetOptionFonts(IList<TMP_FontAsset> fonts) {
            if (dropdown == null || choiceValues == null) return;
            if (templateCaptionFont == null && dropdown.captionText != null)
                templateCaptionFont = dropdown.captionText.font;
            optionFonts = fonts != null ? new List<TMP_FontAsset>(fonts) : null;
            ShowFontInCaption();
        }

        TMP_FontAsset FontOfOption(int i) =>
            optionFonts != null && i >= 0 && i < optionFonts.Count && optionFonts[i] != null ? optionFonts[i] : templateCaptionFont;

        // The dropdown shows the chosen option with the font of its caption: it is changed to the one of the option
        void ShowFontInCaption() {
            if (optionFonts == null || dropdown == null || dropdown.captionText == null) return;
            TMP_FontAsset font = FontOfOption(dropdown.value);
            if (font != null && dropdown.captionText.font != font) dropdown.captionText.font = font;
        }

        // The options of a TMP_Dropdown all use the font of its template: when its list opens, each one gets its font.
        // The caption is kept in its font too (the font of the UI, MinigameUIContainer.ApplyAll, may change it)
        void LateUpdate() {
            if (optionFonts == null || dropdown == null) return;
            ShowFontInCaption();
            if (!dropdown.IsExpanded) {
                optionListStyled = false;
                return;
            }
            if (!optionListStyled)
                optionListStyled = StyleOptionList();
        }

        // The items of the list are named "Item <index>: <text>" by TMP_Dropdown. False: the list is not there yet
        bool StyleOptionList() {
            Transform list = dropdown.transform.Find("Dropdown List");
            if (list == null) return false;
            foreach (UnityEngine.UI.Toggle item in list.GetComponentsInChildren<UnityEngine.UI.Toggle>(true)) {
                string itemName = item.name;
                if (!itemName.StartsWith("Item ")) continue;
                int colon = itemName.IndexOf(':');
                if (colon < 0 || !int.TryParse(itemName.Substring(5, colon - 5), out int index)) continue;
                TMP_FontAsset font = FontOfOption(index);
                TMP_Text label = item.GetComponentInChildren<TMP_Text>(true);
                if (label != null && font != null) label.font = font;
            }
            return true;
        }

        // Changes the title shown (ex: to add the value of the original minigame)
        public void SetTitle(string text) {
            name = "Setting_" + text;
            if (title != null) {
                title.SetText(text);
                title.ForceMeshUpdate();
            } else
                Debug.LogWarning("[MinigameEditorSetting] Without a title text: " + text, this);
        }
    }
}
