using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yaguar.StoryMaker.Editor;

public class EditFieldUI : MonoBehaviour
{
    [Tooltip("Optional (old way): one button per font, in the order of their ids")]
    [SerializeField] GameObject[] fontsBtn;
    [Tooltip("Optional: the fonts of FontAssets (each option writes fontSampleText in its font)")]
    [SerializeField] TMP_Dropdown fontsDropdown;
    [Tooltip("Optional: background color of the balloon (UIPaletteColors)")]
    [SerializeField] TMP_Dropdown bgColorDropdown;
    [Tooltip("Optional: color of the text of the balloon (UIPaletteColors)")]
    [SerializeField] TMP_Dropdown fontColorDropdown;
    [Tooltip("Optional: the image of each color in the color dropdowns, tinted with it (empty: a square). The " +
             "dropdowns need their Caption Image and Item Image assigned to show it")]
    [SerializeField] Sprite colorSwatch;
    [SerializeField] GameObject panel;
    [SerializeField] TMPro.TMP_InputField field;
    WordBalloon objectSignal;

    // The value of each option of the dropdowns
    readonly List<int> fontIds = new List<int>();
    List<string> bgColorValues;
    List<string> fontColorValues;

    void Start() {
        Close();
        StoryMakerEvents.OnInputField += OnInputField;
        StoryMakerEvents.ShowSoButtons += ShowSoButtons;
        int id = 0;
        // foreach (GameObject btn in fontsBtn)
        // {
        //     int capturedId = id; // 👈 copia local
        //     btn.GetComponent<Button>().onClick.AddListener(() => FontClicked(capturedId));
        //     id++;
        // }
    }
    private void OnDestroy() {
        StoryMakerEvents.OnInputField -= OnInputField;
        StoryMakerEvents.ShowSoButtons -= ShowSoButtons;
    }

    bool dropdownsReady;

    // The first time the panel opens (the scenario and the palettes are loaded by then)
    void InitDropdowns() {
        if (dropdownsReady) return;
        dropdownsReady = true;
        if (fontsDropdown != null) {
            // Every option says the same text, each one written in its font (StyleFontOptions)
            fontsDropdown.ClearOptions();
            fontIds.Clear();
            fontOptionAssets.Clear();
            List<string> labels = new List<string>();
            foreach (Fonts font in Scenario.Instance.sceneObjectsManager.FontAssets.fonts) {
                fontIds.Add(font.Id);
                fontOptionAssets.Add(font.fontAsset);
                labels.Add(fontSampleText);
            }
            fontsDropdown.AddOptions(labels);
            fontsDropdown.onValueChanged.AddListener(i => {
                ShowFontInCaption();
                if (i >= 0 && i < fontIds.Count) FontClicked(fontIds[i]);
            });
        }
        if (bgColorDropdown != null) {
            bgColorValues = UIPaletteColors.FillDropdown(bgColorDropdown, swatch: colorSwatch);
            bgColorDropdown.onValueChanged.AddListener(_ => ColorsChanged());
        }
        if (fontColorDropdown != null) {
            fontColorValues = UIPaletteColors.FillDropdown(fontColorDropdown, swatch: colorSwatch);
            fontColorDropdown.onValueChanged.AddListener(_ => ColorsChanged());
        }
    }

    // The dropdowns show what the balloon has
    void ShowBalloonValues() {
        if (objectSignal == null || !(objectSignal.GetData() is SOWordBalloonData data)) return;
        if (fontsDropdown != null) {
            fontsDropdown.SetValueWithoutNotify(Mathf.Max(0, fontIds.IndexOf(data.fontId)));
            ShowFontInCaption();
        }
        if (bgColorDropdown != null)
            bgColorDropdown.SetValueWithoutNotify(Mathf.Max(0, bgColorValues.IndexOf(data.bgColor ?? "")));
        if (fontColorDropdown != null)
            fontColorDropdown.SetValueWithoutNotify(Mathf.Max(0, fontColorValues.IndexOf(data.fontColor ?? "")));
    }

    // --- The fonts dropdown: the same text in every option, each one in its font ---

    [Tooltip("Text of every option of the fonts dropdown, written in its font")]
    [SerializeField] string fontSampleText = "Hola";
    // The font of each option of the fonts dropdown
    readonly List<TMP_FontAsset> fontOptionAssets = new List<TMP_FontAsset>();
    bool fontListStyled;

    // The dropdown shows the chosen option with the font of the caption: it is changed to the one chosen
    void ShowFontInCaption() {
        int i = fontsDropdown.value;
        if (fontsDropdown.captionText != null && i >= 0 && i < fontOptionAssets.Count && fontOptionAssets[i] != null)
            fontsDropdown.captionText.font = fontOptionAssets[i];
    }

    // The options of a TMP_Dropdown all use the font of its template: when its list opens, each one gets its font
    void LateUpdate() {
        if (fontsDropdown == null) return;
        if (!fontsDropdown.IsExpanded) {
            fontListStyled = false;
            return;
        }
        if (!fontListStyled)
            fontListStyled = StyleFontOptions();
    }

    // The items of the list are named "Item <index>: <text>" by TMP_Dropdown. False: the list is not there yet
    bool StyleFontOptions() {
        Transform list = fontsDropdown.transform.Find("Dropdown List");
        if (list == null) return false;
        foreach (Toggle item in list.GetComponentsInChildren<Toggle>(true)) {
            string itemName = item.name;
            if (!itemName.StartsWith("Item ")) continue;
            int colon = itemName.IndexOf(':');
            if (colon < 0 || !int.TryParse(itemName.Substring(5, colon - 5), out int index)) continue;
            if (index < 0 || index >= fontOptionAssets.Count || fontOptionAssets[index] == null) continue;
            TMP_Text label = item.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.font = fontOptionAssets[index];
        }
        return true;
    }

    void ColorsChanged() {
        if (objectSignal == null || !(objectSignal.GetData() is SOWordBalloonData data)) return;
        string bg = bgColorDropdown != null ? bgColorValues[bgColorDropdown.value] : data.bgColor;
        string font = fontColorDropdown != null ? fontColorValues[fontColorDropdown.value] : data.fontColor;
        Scenario.Instance.sceneObjectsManager.ChangeBalloonColors(bg, font);
    }

    // In the web the text of the balloon is written in the page (StoryEditorScreen.WebSelected)
    bool InWeb => GetComponent<UI.MainApp.StoryEditorScreen>().InWeb;

    void ShowSoButtons(Vector3 pos, SOData data)
    {
        if (InWeb) return;
        print("ShowSoButtons " + data);
        if (data is SOWordBalloonData)
            OnInputField((WordBalloon)Scenario.Instance.sceneObjectsManager.selected);
    }
    void SetFocus() {
        field.Select();
    }

    void OnInputField(WordBalloon objectSignal) {
        if (InWeb) return;
        this.objectSignal = objectSignal;
        if (objectSignal.field.text != "")
            field.text = objectSignal.field.text;
        else
            Invoke("SetFocus", 0.1f);
        InitDropdowns();
        ShowBalloonValues();
        panel.SetActive(true);
    }
    public void OnFieldChanged()
    {
        SetField(field.text);
    }
    void SetField(string text) {
        objectSignal.SetField(text);
        Scenario.Instance.sceneObjectsManager.Commit(objectSignal);
    }
    public void Done() {
        string text = field.text;

        if (text == "") {
            //Events.OnUiSfx(UiSfxManager.UiSfxType.WRONG);
            return;
        }
        /*Events.OnUiSfx(UiSfxManager.UiSfxType.OK);
        if (objectSignal == null) {
            if (OnDone != null)
                OnDone(text);
        } else*/

        Debug.Log("&& : "+text);
        SetField(text);
        Close();
    }
    public void ClosePanel()
    {
        panel.SetActive(false);
    }
    void Close() {
        ClosePanel();
        GetComponent<UI.MainApp.StoryEditorScreen>().CloseTools();
    }
    public void Cancel() {
        //Events.OnUiSfx(UiSfxManager.UiSfxType.CANCEL);
        Close();
    }
    public void Delete()
    {
        GetComponent<UI.MainApp.StoryEditorScreen>().CloseTools();
        Scenario.Instance.sceneObjectsManager.RemoveSelected();
        Close();
    }
    public void FontClicked(int id)
    {
        //GetComponent<UI.MainApp.StoryEditorScreen>().CloseTools();
        print("id: " + id);
        Fonts font = Scenario.Instance.sceneObjectsManager.FontAssets.GetFont(id);
        field.fontAsset = font.fontAsset;
        Scenario.Instance.sceneObjectsManager.ChangeFont(id);

    }
}
