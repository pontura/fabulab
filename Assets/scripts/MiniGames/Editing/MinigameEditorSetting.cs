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
            } else
                inputField.SetTextWithoutNotify(value ?? "");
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
