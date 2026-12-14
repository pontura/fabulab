using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Yaguar.MidiMusic;

// The MidiMusicPlayer of the app (package com.yaguar.midimusic): the one in the scene, or one created on first use
// that lives across scenes. Slot 0 (music) goes to the mixer group of the MusicManager, slot 1 (effects) to sfx
public static class AppMidiMusic
{
    static MidiMusicPlayer player;

    public static MidiMusicPlayer Player {
        get {
            if (player == null)
                player = Object.FindFirstObjectByType<MidiMusicPlayer>();
            if (player == null)
                player = Create();
            return player;
        }
    }

    static MidiMusicPlayer Create() {
        GameObject go = new GameObject("MidiMusicPlayer");
        Object.DontDestroyOnLoad(go);
        MidiMusicPlayer p = go.AddComponent<MidiMusicPlayer>();
        // Before its Start, where it creates the engine with these settings
        AudioManager audio = AudioManager.Instance;
        if (audio != null) {
            AudioSource musicSource = audio.musicManager != null ? audio.musicManager.GetComponent<AudioSource>() : null;
            AudioMixerGroup musicGroup = musicSource != null ? musicSource.outputAudioMixerGroup : null;
            p.Settings.outputMixerGroup = audio.sfx;
            p.Settings.slotMixerGroups = new List<AudioMixerGroup> { musicGroup != null ? musicGroup : audio.sfx, audio.sfx };
        }
        return p;
    }

    // The music of the app (MusicManager) stops while a story or a game plays its own
    public static void StopAppMusic() {
        AudioManager audio = AudioManager.Instance;
        if (audio != null && audio.musicManager != null)
            audio.musicManager.StopLoop();
    }
}
