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

        var so = new SerializedObject(spike);
        so.FindProperty("player").objectReferenceValue = player;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Salidas: slot de música -> grupo "Music", slot de efectos -> grupo "Sfx" (si existen).
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/Mixer.mixer");
        AudioMixerGroup Find(string name) => mixer != null ? mixer.FindMatchingGroups(name).FirstOrDefault(g => g.name == name) : null;
        var music = Find("Music");
        var sfx = Find("Sfx");

        var pso = new SerializedObject(player);
        pso.FindProperty("settings.outputMixerGroup").objectReferenceValue = music;
        var groups = pso.FindProperty("settings.slotMixerGroups");
        groups.arraySize = 2;
        groups.GetArrayElementAtIndex(MidiMusicPlayer.MusicSlot).objectReferenceValue = music;
        groups.GetArrayElementAtIndex(MidiMusicPlayer.FxSlot).objectReferenceValue = sfx;
        pso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[MidiMusic] Escena creada: {ScenePath} (música -> {(music != null ? music.name : "sin grupo")}, efectos -> {(sfx != null ? sfx.name : "sin grupo")})");
    }
}
