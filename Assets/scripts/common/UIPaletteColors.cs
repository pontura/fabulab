using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The colors the user can give to a piece of UI (the UI of a minigame, the balloons of a story): the ones of
// PalettesManager.colors, saved by their name (PalettesManager.colorNames). Empty: it keeps the color of its prefab
public static class UIPaletteColors
{
    // The names of the colors to choose from, in the order of PalettesManager.colors
    public static List<string> Names() {
        List<string> names = new List<string>();
        PalettesManager palettes = Data.Instance != null ? Data.Instance.palettesManager : null;
        if (palettes == null || palettes.colors == null)
            return names;
        foreach (PalettesManager.ColorsData data in palettes.colors) {
            string name = data.name.ToString();
            if (!names.Contains(name))
                names.Add(name);
        }
        return names;
    }

    // False when the name is empty or it is not one of the colors
    public static bool TryGet(string name, out Color color) {
        color = default;
        PalettesManager palettes = Data.Instance != null ? Data.Instance.palettesManager : null;
        if (string.IsNullOrEmpty(name) || palettes == null || palettes.colors == null
            || !Enum.TryParse(name, out PalettesManager.colorNames colorName))
            return false;
        PalettesManager.ColorsData data = palettes.colors.Find(c => c.name == colorName);
        if (data == null)
            return false;
        color = data.color;
        return true;
    }

    // "AMARILLO2" -> "Amarillo 2", "BG_CELESTE" -> "Bg celeste"
    public static string Label(string name) {
        if (string.IsNullOrEmpty(name)) return name;
        string text = name.Replace('_', ' ').ToLowerInvariant();
        if (char.IsDigit(text[text.Length - 1]) && text.Length > 1 && !char.IsDigit(text[text.Length - 2]))
            text = text.Substring(0, text.Length - 1) + " " + text[text.Length - 1];
        return char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    // --- A dropdown of the colors. Its first option is defaultLabel (the color of the prefab, saved empty) ---

    // The options: each color is its swatch tinted with it, without text (TMP_Dropdown tints the Item Image and the
    // Caption Image of the dropdown with the color of the option). A transparent color shows TransparentLabel instead.
    // swatch: the sprite to tint (null: a white square). values: the value of each option ("" for the first one)
    public static List<TMP_Dropdown.OptionData> Options(string defaultLabel, Sprite swatch, out List<string> values) {
        if (swatch == null) swatch = WhiteSwatch;
        values = new List<string> { "" };
        List<TMP_Dropdown.OptionData> options = new List<TMP_Dropdown.OptionData> {
            new TMP_Dropdown.OptionData(defaultLabel, null, Color.white)
        };
        foreach (string name in Names()) {
            TryGet(name, out Color color);
            values.Add(name);
            options.Add(color.a > 0
                ? new TMP_Dropdown.OptionData("", swatch, color)
                : new TMP_Dropdown.OptionData(TransparentLabel, null, Color.white));
        }
        return options;
    }

    // The first option of the color dropdowns: no color of its own (the one of the prefab). Short: it fits a
    // narrow dropdown
    public const string DefaultLabel = "Auto";
    // A transparent color of the palette (nothing to show in its swatch)
    public const string TransparentLabel = "-";

    // Fills the dropdown with Options. Returns the value of each option, in order
    public static List<string> FillDropdown(TMP_Dropdown dropdown, string defaultLabel = DefaultLabel, Sprite swatch = null) {
        List<TMP_Dropdown.OptionData> options = Options(defaultLabel, swatch, out List<string> values);
        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        return values;
    }

    static Sprite whiteSwatch;
    static Sprite WhiteSwatch {
        get {
            if (whiteSwatch == null) {
                Texture2D tex = new Texture2D(4, 4);
                Color[] pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                whiteSwatch = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100);
            }
            return whiteSwatch;
        }
    }
}
