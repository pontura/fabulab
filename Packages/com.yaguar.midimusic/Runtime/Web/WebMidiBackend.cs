using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using Yaguar.MidiMusic.Core;

namespace Yaguar.MidiMusic.Web
{
    /// <summary>
    /// Backend para WebGL: SpessaSynth (JS) en un AudioWorklet, controlado por MidiMusic.jslib.
    /// Unity WebGL no soporta OnAudioFilterRead, por eso la síntesis vive fuera de Unity,
    /// en un AudioContext propio. El estado se consulta por polling (sin callbacks).
    ///
    /// Limitaciones de la etapa 2 (se resuelven en la etapa 3):
    /// - Un solo paquete de sonidos: el primero que se carga inicia el motor; los demás usan ese.
    /// - Transponer y silenciar pistas todavía no están implementados en web.
    /// - Pausa: al reanudar, las notas largas que sonaban no se retoman.
    /// - Sin caché propio (Cache Storage API).
    /// </summary>
    public class WebMidiBackend : IMidiMusicBackend
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MidiMusic_Init(string libraryBaseUrl, string soundFontUrl, int slotCount);
        [DllImport("__Internal")] static extern int MidiMusic_GetState();
        [DllImport("__Internal")] static extern string MidiMusic_GetError();
        [DllImport("__Internal")] static extern double MidiMusic_GetLoadTime();
        [DllImport("__Internal")] static extern void MidiMusic_Play(int slot, byte[] data, int length, int loop, float volume, float speed, float startTime, float fadeIn);
        [DllImport("__Internal")] static extern void MidiMusic_Stop(int slot, float fadeOut);
        [DllImport("__Internal")] static extern void MidiMusic_Pause(int slot);
        [DllImport("__Internal")] static extern void MidiMusic_Resume(int slot);
        [DllImport("__Internal")] static extern void MidiMusic_Seek(int slot, double seconds);
        [DllImport("__Internal")] static extern void MidiMusic_SetVolume(int slot, float volume, float fadeSeconds);
        [DllImport("__Internal")] static extern void MidiMusic_SetSpeed(int slot, float speed);
        [DllImport("__Internal")] static extern void MidiMusic_SetMasterVolume(float volume);
        [DllImport("__Internal")] static extern double MidiMusic_GetPosition(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_IsPlaying(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_IsPaused(int slot);
        [DllImport("__Internal")] static extern string MidiMusic_GetStats();
        [DllImport("__Internal")] static extern void MidiMusic_Dispose();
        [DllImport("__Internal")] static extern void MidiMusic_SetQuality(int voiceCap, int effectsEnabled);
#else
        // Stubs para que compile en otras plataformas; este backend solo se usa en builds WebGL.
        static void MidiMusic_Init(string a, string b, int c) { }
        static int MidiMusic_GetState() => 3;
        static string MidiMusic_GetError() => "WebMidiBackend solo funciona en builds WebGL.";
        static double MidiMusic_GetLoadTime() => 0;
        static void MidiMusic_Play(int s, byte[] d, int l, int loop, float v, float sp, float st, float f) { }
        static void MidiMusic_Stop(int s, float f) { }
        static void MidiMusic_Pause(int s) { }
        static void MidiMusic_Resume(int s) { }
        static void MidiMusic_Seek(int s, double t) { }
        static void MidiMusic_SetVolume(int s, float v, float f) { }
        static void MidiMusic_SetSpeed(int s, float v) { }
        static void MidiMusic_SetMasterVolume(float v) { }
        static double MidiMusic_GetPosition(int s) => 0;
        static int MidiMusic_IsPlaying(int s) => 0;
        static int MidiMusic_IsPaused(int s) => 0;
        static string MidiMusic_GetStats() => "";
        static void MidiMusic_Dispose() { }
        static void MidiMusic_SetQuality(int voiceCap, int effectsEnabled) { }
#endif

        MidiMusicSettings settings;
        int slotCount;
        string engineBankId;      // el paquete con el que se inició el motor
        string error;
        bool[] wasPlaying = Array.Empty<bool>();
        bool[] stopRequested = Array.Empty<bool>();
        bool warnedTranspose, warnedMute, warnedBanks;

        public string Name => "SpessaSynth (WebGL, AudioWorklet)";
        public MidiMusicState State { get; private set; }
        public string Error => error;
        public int SlotCount => slotCount;
        public float LoadTimeSeconds { get; private set; }
        public event Action<int> SlotEnded;

        public void Initialize(MonoBehaviour host, MidiMusicSettings settings)
        {
            this.settings = settings;
            slotCount = settings.slotCount;
            wasPlaying = new bool[slotCount];
            stopRequested = new bool[slotCount];
            // El motor JS se inicia con el primer paquete (ver LoadBank).
            State = MidiMusicState.Ready;
        }

        public void Tick()
        {
            if (engineBankId == null) return;
            for (int i = 0; i < slotCount; i++)
            {
                bool now = MidiMusic_IsPlaying(i) != 0;
                if (wasPlaying[i] && !now && !stopRequested[i])
                    SlotEnded?.Invoke(i);
                if (!now) stopRequested[i] = false;
                wasPlaying[i] = now;
            }
        }

        public void Reconfigure(MidiMusicSettings newSettings)
        {
            settings = newSettings;
            if (EngineReady)
                MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
        }

        bool EngineReady => engineBankId != null && MidiMusic_GetState() == 2;

        // ------------------------------------------------------------ paquetes

        public string BankFileFor(SoundBankInfo bank) => !string.IsNullOrEmpty(bank.sf3) ? bank.sf3 : bank.sf2;

        // Etapa 2: hay un solo motor con un solo paquete; cualquier paquete "está cargado" si el motor está listo.
        public bool IsBankLoaded(string bankId) => EngineReady;

        public IEnumerator LoadBank(string bankId, string url, string sha256, Action<string> onError)
        {
            if (engineBankId != null)
            {
                if (bankId != engineBankId && !warnedBanks)
                {
                    warnedBanks = true;
                    Debug.LogWarning($"[MidiMusic] WebGL (etapa 2) usa un solo paquete: '{bankId}' suena con '{engineBankId}'. Varios paquetes llegan en la etapa 3.");
                }
                while (MidiMusic_GetState() == 1) yield return null;
                yield break;
            }

            engineBankId = bankId;
            string libUrl = MidiMusicPaths.StreamingAssetUrl(settings.webLibraryFolder.TrimEnd('/') + "/");
            if (!libUrl.EndsWith("/")) libUrl += "/";
            MidiMusic_Init(libUrl, url, slotCount);

            while (MidiMusic_GetState() == 1) yield return null;
            if (MidiMusic_GetState() == 3)
            {
                error = MidiMusic_GetError();
                State = MidiMusicState.Error;
                engineBankId = null;
                Debug.LogError("[MidiMusic] " + error);
                onError?.Invoke(error);
                yield break;
            }
            LoadTimeSeconds = (float)MidiMusic_GetLoadTime();
            MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
        }

        public void UnloadBank(string bankId) { /* etapa 3 */ }

        // ------------------------------------------------------------ reproducción

        bool Valid(int slot) => EngineReady && slot >= 0 && slot < slotCount;

        public void Play(int slot, string bankId, PreparedMidi midi, PlayParams p)
        {
            if (!Valid(slot)) return;
            if ((p.transpose != 0) && !warnedTranspose) { warnedTranspose = true; Debug.LogWarning("[MidiMusic] WebGL: transponer todavía no está implementado (etapa 3)."); }
            if (p.mutedTracks != null && p.mutedTracks.Count > 0 && !warnedMute) { warnedMute = true; Debug.LogWarning("[MidiMusic] WebGL: silenciar pistas todavía no está implementado (etapa 3)."); }
            stopRequested[slot] = false;
            MidiMusic_Play(slot, midi.bytes, midi.bytes.Length, p.loop ? 1 : 0, p.volume, p.speed, p.startTime, p.fadeIn);
            wasPlaying[slot] = true;
        }

        public void Stop(int slot, float fadeOutSeconds)
        {
            if (!Valid(slot)) return;
            // Con fade, el fin se avisa como SlotEnded (igual que en nativo); sin fade, no.
            stopRequested[slot] = fadeOutSeconds <= 0;
            MidiMusic_Stop(slot, fadeOutSeconds);
        }

        public void Pause(int slot) { if (Valid(slot)) MidiMusic_Pause(slot); }
        public void Resume(int slot) { if (Valid(slot)) MidiMusic_Resume(slot); }
        public void Seek(int slot, double seconds) { if (Valid(slot)) MidiMusic_Seek(slot, seconds); }
        public void SetVolume(int slot, float volume, float fadeSeconds) { if (Valid(slot)) MidiMusic_SetVolume(slot, volume, fadeSeconds); }
        public void SetSpeed(int slot, float speed) { if (Valid(slot)) MidiMusic_SetSpeed(slot, speed); }

        public void SetTranspose(int slot, int semitones)
        {
            if (!warnedTranspose) { warnedTranspose = true; Debug.LogWarning("[MidiMusic] WebGL: transponer todavía no está implementado (etapa 3)."); }
        }

        public void SetTrackMuted(int slot, int track, bool muted)
        {
            if (!warnedMute) { warnedMute = true; Debug.LogWarning("[MidiMusic] WebGL: silenciar pistas todavía no está implementado (etapa 3)."); }
        }

        public void SetMasterVolume(float volume) => MidiMusic_SetMasterVolume(Mathf.Clamp01(volume));
        public double GetPosition(int slot) => Valid(slot) ? MidiMusic_GetPosition(slot) : 0;
        public bool IsPlaying(int slot) => Valid(slot) && MidiMusic_IsPlaying(slot) != 0;
        public bool IsPaused(int slot) => Valid(slot) && MidiMusic_IsPaused(slot) != 0;

        public string GetStats() =>
            $"Paquete del motor: {engineBankId ?? "-"} | carga total (script + worklet + SoundFont): {LoadTimeSeconds:0.00}s\n" + MidiMusic_GetStats();

        public void Dispose()
        {
            MidiMusic_Dispose();
            engineBankId = null;
            State = MidiMusicState.Uninitialized;
        }
    }
}
