using System.Collections.Generic;
using UnityEngine;
using Yaguar.StoryMaker.Editor;

namespace MiniGames
{
    // The light of the background of a minigame, the same as the one of the stories (BackgroundLighting, the button of
    // the light of the story editor): a color, more or less transparent, over the background and under the rest.
    // Saved in MiniGameConfig.backgroundLight as "<palette id>:<step>" (ex: "default:1"). Empty: none
    public static class MiniGameBackgroundLight
    {
        // The palettes of the stories: the one of the stage, else the one of the story editor of the scene
        public static BackgroundLighting Lighting(MiniGameStage stage = null)
        {
            if (stage != null && stage.BackgroundLighting != null) return stage.BackgroundLighting;
            Scenario scenario = Scenario.Instance;
            if (scenario == null || scenario.sceneObjectsManager == null) return null;
            return scenario.sceneObjectsManager.BackgroundLighting;
        }

        public static string Value(string paletteId, int step) => paletteId + ":" + step;

        // False: none (empty, or a palette or step that doesn't exist)
        public static bool TryGetColor(BackgroundLighting lighting, string value, out Color color)
        {
            color = Color.clear;
            if (lighting == null || lighting.LightingPalettes == null || string.IsNullOrEmpty(value)) return false;
            int colon = value.LastIndexOf(':');
            if (colon <= 0 || !int.TryParse(value.Substring(colon + 1), out int step)) return false;
            string id = value.Substring(0, colon);
            BgLigthtingPalette palette = lighting.LightingPalettes.Find(p => p != null && p.Id == id);
            if (palette == null || palette.StepColors == null || step < 0 || step >= palette.StepColors.Count) return false;
            color = palette.StepColors[step];
            return true;
        }

        // The options of the editor: first none (saved empty), then each step of each palette, as "Oscuro 2",
        // "Cálido claro 1"... (1: the softest)
        public static void GetChoices(BackgroundLighting lighting, string noneLabel, List<string> values, List<string> labels)
        {
            values.Add("");
            labels.Add(noneLabel);
            if (lighting == null || lighting.LightingPalettes == null) return;
            foreach (BgLigthtingPalette palette in lighting.LightingPalettes) {
                if (palette == null || palette.StepColors == null) continue;
                // Each side (darker or lighter than the background), from the softest (the most transparent)
                List<int> dark = new List<int>(), light = new List<int>();
                for (int i = 0; i < palette.StepColors.Count; i++)
                    (IsDark(palette.StepColors[i]) ? dark : light).Add(i);
                dark.Sort((a, b) => palette.StepColors[a].a.CompareTo(palette.StepColors[b].a));
                light.Sort((a, b) => palette.StepColors[a].a.CompareTo(palette.StepColors[b].a));
                string name = PaletteName(palette.Id);
                for (int i = 0; i < dark.Count; i++) {
                    values.Add(Value(palette.Id, dark[i]));
                    labels.Add(Side(name, true) + " " + (i + 1));
                }
                for (int i = 0; i < light.Count; i++) {
                    values.Add(Value(palette.Id, light[i]));
                    labels.Add(Side(name, false) + " " + (i + 1));
                }
            }
        }

        static bool IsDark(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f < 0.5f;

        // The name of each palette of the stories, for the kids (an unknown one: its id)
        static string PaletteName(string id) => id switch {
            "default" => "",
            "calida" => "Cálido",
            "fria" => "Frío",
            _ => id
        };

        static string Side(string name, bool dark) =>
            string.IsNullOrEmpty(name) ? (dark ? "Oscuro" : "Claro") : name + (dark ? " oscuro" : " claro");
    }
}
