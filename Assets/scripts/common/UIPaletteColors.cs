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

    // The values of the options, in order ("" for the first one)
    public static List<string> FillDropdown(TMP_Dropdown dropdown, string defaultLabel = "Por defecto") {
        List<string> values = new List<string> { "" };
        List<string> labels = new List<string> { defaultLabel };
        foreach (string name in Names()) {
            values.Add(name);
            labels.Add(Label(name));
        }
        dropdown.ClearOptions();
        dropdown.AddOptions(labels);
        return values;
    }
}
