using System.Runtime.InteropServices;
using UnityEngine;

namespace Yaguar.MidiMusic.Web
{
    /// <summary>
    /// Backend para WebGL: SpessaSynth (JS) en un AudioWorklet, controlado por MidiMusic.jslib.
    /// Unity WebGL no soporta OnAudioFilterRead, por eso la síntesis vive fuera de Unity,
    /// en un AudioContext propio. El estado se consulta por polling (sin callbacks).
    /// </summary>
    public class WebMidiBackend : IMidiMusicBackend
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MidiMusic_Init(string libraryBaseUrl, string soundFontUrl, int slotCount);
        [DllImport("__Internal")] static extern int MidiMusic_GetState();
        [DllImport("__Internal")] static extern string MidiMusic_GetError();
        [DllImport("__Internal")] static extern double MidiMusic_GetLoadTime();
        [DllImport("__Internal")] static extern void MidiMusic_Play(int slot, byte[] data, int length, int loop, float volume, float speed);
        [DllImport("__Internal")] static extern void MidiMusic_Stop(int slot);
        [DllImport("__Internal")] static extern void MidiMusic_SetVolume(int slot, float volume);
        [DllImport("__Internal")] static extern void MidiMusic_SetSpeed(int slot, float speed);
        [DllImport("__Internal")] static extern void MidiMusic_SetMasterVolume(float volume);
        [DllImport("__Internal")] static extern double MidiMusic_GetPosition(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_IsPlaying(int slot);
        [DllImport("__Internal")] static extern string MidiMusic_GetStats();
        [DllImport("__Internal")] static extern void MidiMusic_Dispose();
        [DllImport("__Internal")] static extern void MidiMusic_SetQuality(int voiceCap, int effectsEnabled);
#else
        // Stubs para que compile en otras plataformas; este backend solo se usa en builds WebGL.
        static void MidiMusic_Init(string a, string b, int c) { }
        static int MidiMusic_GetState() => 3;
        static string MidiMusic_GetError() => "WebMidiBackend solo funciona en builds WebGL.";
        static double MidiMusic_GetLoadTime() => 0;
        static void MidiMusic_Play(int s, byte[] d, int l, int loop, float v, float sp) { }
        static void MidiMusic_Stop(int s) { }
        static void MidiMusic_SetVolume(int s, float v) { }
        static void MidiMusic_SetSpeed(int s, float v) { }
        static void MidiMusic_SetMasterVolume(float v) { }
        static double MidiMusic_GetPosition(int s) => 0;
        static int MidiMusic_IsPlaying(int s) => 0;
        static string MidiMusic_GetStats() => "";
        static void MidiMusic_Dispose() { }
        static void MidiMusic_SetQuality(int voiceCap, int effectsEnabled) { }
#endif

        int slotCount;
        string cachedError;

        public string Name => "SpessaSynth (WebGL, AudioWorklet)";
        public MidiMusicState State { get; private set; }
        public string Error => cachedError;
        public float LoadTimeSeconds { get; private set; }
        public int SlotCount => slotCount;

        public void Initialize(MonoBehaviour host, MidiMusicSettings settings)
        {
            if (State == MidiMusicState.Loading || State == MidiMusicState.Ready)
                return;
            this.settings = settings;
            slotCount = settings.slotCount;
            State = MidiMusicState.Loading;
            string libUrl = MidiMusicPaths.StreamingAssetUrl(settings.webLibraryFolder.TrimEnd('/') + "/");
            if (!libUrl.EndsWith("/")) libUrl += "/";
            string sfUrl = MidiMusicPaths.StreamingAssetUrl(settings.soundFontPath);
            MidiMusic_Init(libUrl, sfUrl, slotCount);
        }

        MidiMusicSettings settings;

        public void Reconfigure(MidiMusicSettings newSettings)
        {
            settings = newSettings;
            if (State == MidiMusicState.Ready)
                MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
        }

        public void Tick()
        {
            if (State != MidiMusicState.Loading)
                return;
            switch (MidiMusic_GetState())
            {
                case 2:
                    State = MidiMusicState.Ready;
                    LoadTimeSeconds = (float)MidiMusic_GetLoadTime();
                    MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
                    break;
                case 3:
                    State = MidiMusicState.Error;
                    cachedError = MidiMusic_GetError();
                    Debug.LogError("[MidiMusic] " + cachedError);
                    break;
            }
        }

        bool Valid(int slot) => State == MidiMusicState.Ready && slot >= 0 && slot < slotCount;

        public void Play(int slot, byte[] midiBytes, bool loop, float volume, float speed)
        {
            if (Valid(slot)) MidiMusic_Play(slot, midiBytes, midiBytes.Length, loop ? 1 : 0, volume, speed);
        }

        public void Stop(int slot) { if (Valid(slot)) MidiMusic_Stop(slot); }
        public void SetVolume(int slot, float volume) { if (Valid(slot)) MidiMusic_SetVolume(slot, volume); }
        public void SetSpeed(int slot, float speed) { if (Valid(slot)) MidiMusic_SetSpeed(slot, speed); }
        public void SetMasterVolume(float volume) => MidiMusic_SetMasterVolume(Mathf.Clamp01(volume));
        public double GetPosition(int slot) => Valid(slot) ? MidiMusic_GetPosition(slot) : 0;
        public bool IsPlaying(int slot) => Valid(slot) && MidiMusic_IsPlaying(slot) != 0;

        public string GetStats()
        {
            return $"Carga total (script + worklet + SoundFont): {LoadTimeSeconds:0.00}s\n" + MidiMusic_GetStats();
        }

        public void Dispose()
        {
            MidiMusic_Dispose();
            State = MidiMusicState.Uninitialized;
        }
    }
}
