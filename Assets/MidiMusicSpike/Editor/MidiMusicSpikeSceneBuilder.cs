using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using Yaguar.MidiMusic;

public static class MidiMusicSpikeSceneBuilder
{
    const string Folder = "Assets/MidiMusicSpike";
    const string ScenePath = Folder + "/MidiMusicSpike.unity";

    [MenuItem("Fabulab/MIDI Music/Crear escena de prueba")]
    public static void CreateScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); // cámara con AudioListener

        var go = new GameObject("MidiMusicSpike");
        var player = go.AddComponent<MidiMusicPlayer>();
        var spike = go.AddComponent<MidiMusicSpike>();

        var midis = AssetDatabase.FindAssets("t:MidiAsset", new[] { Folder + "/Midi" })
            .Select(g => AssetDatabase.LoadAssetAtPath<MidiAsset>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null)
            .OrderBy(m => m.name)
            .ToArray();

        var so = new SerializedObject(spike);
        so.FindProperty("player").objectReferenceValue = player;
        SetArray(so.FindProperty("loops"), midis.Where(m => m.name.StartsWith("loop_")).ToArray());
        SetArray(so.FindProperty("effects"), midis.Where(m => m.name.StartsWith("fx_")).ToArray());
        so.FindProperty("stress").objectReferenceValue = midis.FirstOrDefault(m => m.name.StartsWith("stress_"));
        so.ApplyModifiedPropertiesWithoutUndo();

        // Salida al grupo "Music" del mixer del proyecto, si existe.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/Mixer.mixer");
        var group = mixer != null ? mixer.FindMatchingGroups("Music").FirstOrDefault() : null;
        if (group != null)
        {
            var pso = new SerializedObject(player);
            pso.FindProperty("settings.outputMixerGroup").objectReferenceValue = group;
            pso.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[MidiMusic] Escena creada: {ScenePath} ({midis.Length} MIDI, grupo de mixer: {(group != null ? group.name : "ninguno")})");
    }

    static void SetArray(SerializedProperty prop, Object[] items)
    {
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
