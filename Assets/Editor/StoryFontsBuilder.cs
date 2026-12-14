using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Yaguar.StoryMaker.Editor;

// The fonts of the word balloons of the stories: one TMP font asset (dynamic: the glyphs are made when they are
// used, so every letter and accent works) per font of Assets/fonts/StoryTextStyles, and the list of FontAssets
// replaced by them. Running it again reuses the font assets already made
public static class StoryFontsBuilder
{
    const string Folder = "Assets/fonts/StoryTextStyles";
    const string FontAssetsPath = "Assets/ScriptableObjects/FontAssets.asset";

    // The order is the id saved in each balloon (SOWordBalloonData.fontId): never reorder, only add at the end
    static readonly string[] Files = {
        "Aladin-Regular",          // 0 (the default)
        "Boogaloo-Regular",        // 1
        "CaesarDressing-Regular",  // 2
        "ConcertOne-Regular",      // 3
        "Creepster-Regular",       // 4
        "Grandstander-ExtraBold",  // 5
        "Grandstander-SemiBold",   // 6
        "PirataOne-Regular",       // 7
        "PressStart2P-Regular",    // 8
        "SpicyRice-Regular",       // 9
        "Sriracha-Regular",        // 10
        "Tektur-ExtraBold",        // 11
        "Tektur-Medium",           // 12
    };

    [MenuItem("Tools/Story fonts/Build from StoryTextStyles")]
    public static void Build()
    {
        FontAssets list = AssetDatabase.LoadAssetAtPath<FontAssets>(FontAssetsPath);
        if (list == null) {
            Debug.LogError("[StoryFonts] Not found: " + FontAssetsPath);
            return;
        }

        SerializedObject so = new SerializedObject(list);
        SerializedProperty fonts = so.FindProperty("<fonts>k__BackingField");
        fonts.ClearArray();
        int count = 0;
        for (int id = 0; id < Files.Length; id++) {
            TMP_FontAsset asset = GetOrCreate(Files[id]);
            if (asset == null) continue;
            fonts.InsertArrayElementAtIndex(count);
            SerializedProperty entry = fonts.GetArrayElementAtIndex(count);
            entry.FindPropertyRelative("<Id>k__BackingField").intValue = id;
            entry.FindPropertyRelative("<fontAsset>k__BackingField").objectReferenceValue = asset;
            count++;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        Debug.Log("[StoryFonts] " + count + " fonts in " + FontAssetsPath);
    }

    static TMP_FontAsset GetOrCreate(string fileName)
    {
        string fontPath = Folder + "/" + fileName + ".ttf";
        string assetPath = Folder + "/" + fileName + " SDF.asset";
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
            return existing;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
        if (font == null) {
            Debug.LogError("[StoryFonts] Not found: " + fontPath);
            return null;
        }
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic);
        if (asset == null) {
            Debug.LogError("[StoryFonts] Could not make the font asset of " + fontPath);
            return null;
        }
        asset.name = Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(asset, assetPath);
        // The atlas and the material go inside the font asset, as the TMP menu does
        asset.atlasTextures[0].name = asset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
        asset.material.name = asset.name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }
}
