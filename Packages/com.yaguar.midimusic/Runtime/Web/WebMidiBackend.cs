using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using Yaguar.MidiMusic.Core;

namespace Yaguar.MidiMusic.Web
{
    /// <summary>
    /// Backend para WebGL: SpessaSynth (JS) en AudioWorklets, a través de yaguar_midimusic.js y
    /// MidiMusic.jslib. Unity WebGL no soporta OnAudioFilterRead, por eso la síntesis vive fuera de
    /// Unity, en un AudioContext propio. El estado se consulta por polling (sin callbacks).
    ///
    /// Diferencias con nativo:
    /// - Cada slot tiene su copia de cada paquete cargado (memoria = tamaño x slots).
    /// - Silenciar pistas silencia los canales que esas pistas usan: si una pista silenciada comparte
    ///   canal con otra que no, se silencian las dos.
    /// - Los paquetes quedan en Cache Storage del navegador (no en disco).
    /// </summary>
    public class WebMidiBackend : IMidiMusicBackend
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MidiMusic_Init(string libraryBaseUrl, int slotCount);
        [DllImport("__Internal")] static extern int MidiMusic_GetState();
        [DllImport("__Internal")] static extern string MidiMusic_GetError();
        [DllImport("__Internal")] static extern void MidiMusic_LoadBank(string id, string url, string sha256);
        [DllImport("__Internal")] static extern int MidiMusic_BankState(string id);
        [DllImport("__Internal")] static extern string MidiMusic_BankError(string id);
        [DllImport("__Internal")] static extern void MidiMusic_UnloadBank(string id);
        [DllImport("__Internal")] static extern void MidiMusic_PruneCache(string urls);
        [DllImport("__Internal")] static extern void MidiMusic_Play(int slot, string bankId, byte[] data, int length, int loop, float volume, float speed, float startTime, float fadeIn, int transpose, int mutedMask, int[] overrides, int overridesCount);
        [DllImport("__Internal")] static extern void MidiMusic_Stop(int slot, float fadeOut);
        [DllImport("__Internal")] static extern void MidiMusic_Pause(int slot);
        [DllImport("__Internal")] static extern void MidiMusic_Resume(int slot);
        [DllImport("__Internal")] static extern void MidiMusic_Seek(int slot, double seconds);
        [DllImport("__Internal")] static extern void MidiMusic_SetVolume(int slot, float volume, float fadeSeconds);
        [DllImport("__Internal")] static extern void MidiMusic_SetSpeed(int slot, float speed);
        [DllImport("__Internal")] static extern void MidiMusic_SetTranspose(int slot, int semitones);
        [DllImport("__Internal")] static extern void MidiMusic_SetChannelMuted(int slot, int channel, int muted);
        [DllImport("__Internal")] static extern void MidiMusic_SetMasterVolume(float volume);
        [DllImport("__Internal")] static extern void MidiMusic_SetQuality(int voiceCap, int effectsEnabled);
        [DllImport("__Internal")] static extern double MidiMusic_GetPosition(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_IsPlaying(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_IsPaused(int slot);
        [DllImport("__Internal")] static extern int MidiMusic_ConsumeEnded(int slot);
        [DllImport("__Internal")] static extern string MidiMusic_GetStats();
        [DllImport("__Internal")] static extern void MidiMusic_Dispose();
#else
        // Stubs para que compile en otras plataformas; este backend solo se usa en builds WebGL.
        static void MidiMusic_Init(string a, int b) { }
        static int MidiMusic_GetState() => 3;
        static string MidiMusic_GetError() => "WebMidiBackend solo funciona en builds WebGL.";
        static void MidiMusic_LoadBank(string id, string url, string sha) { }
        static int MidiMusic_BankState(string id) => 3;
        static string MidiMusic_BankError(string id) => MidiMusic_GetError();
        static void MidiMusic_UnloadBank(string id) { }
        static void MidiMusic_PruneCache(string urls) { }
        static void MidiMusic_Play(int s, string b, byte[] d, int l, int loop, float v, float sp, float st, float f, int tr, int mm, int[] o, int oc) { }
        static void MidiMusic_Stop(int s, float f) { }
        static void MidiMusic_Pause(int s) { }
        static void MidiMusic_Resume(int s) { }
        static void MidiMusic_Seek(int s, double t) { }
        static void MidiMusic_SetVolume(int s, float v, float f) { }
        static void MidiMusic_SetSpeed(int s, float v) { }
        static void MidiMusic_SetTranspose(int s, int t) { }
        static void MidiMusic_SetChannelMuted(int s, int c, int m) { }
        static void MidiMusic_SetMasterVolume(float v) { }
        static void MidiMusic_SetQuality(int voiceCap, int effectsEnabled) { }
        static double MidiMusic_GetPosition(int s) => 0;
        static int MidiMusic_IsPlaying(int s) => 0;
        static int MidiMusic_IsPaused(int s) => 0;
        static int MidiMusic_ConsumeEnded(int s) => 0;
        static string MidiMusic_GetStats() => "";
        static void MidiMusic_Dispose() { }
#endif

        const int BankLoading = 1, BankReady = 2, BankFailed = 3;

        /// <summary>Lo que el backend recuerda de la pieza de cada slot.</summary>
        class SlotInfo
        {
            public MidiSequence sequence;
            public bool loop;
            public int[] channelsByTrack = Array.Empty<int>();
            public readonly HashSet<int> mutedTracks = new HashSet<int>();
            public int mutedChannels;
        }

        // Bytes que se envían a SpessaSynth: el MIDI con marcadores de loop explícitos (ver PatchedBytes).
        static readonly ConditionalWeakTable<PreparedMidi, byte[]> patched = new ConditionalWeakTable<PreparedMidi, byte[]>();

        MidiMusicSettings settings;
        int slotCount;
        string error;
        SlotInfo[] slots = Array.Empty<SlotInfo>();
        readonly HashSet<string> readyBanks = new HashSet<string>();
        bool warnedSharedChannel;

        public string Name => "SpessaSynth (WebGL, AudioWorklet)";
        public MidiMusicState State { get; private set; }
        public string Error => error;
        public int SlotCount => slotCount;
        public event Action<int> SlotEnded;

        public void Initialize(MonoBehaviour host, MidiMusicSettings settings)
        {
            this.settings = settings;
            slotCount = settings.slotCount;
            slots = new SlotInfo[slotCount];
            for (int i = 0; i < slotCount; i++) slots[i] = new SlotInfo();
            string libUrl = MidiMusicPaths.StreamingAssetUrl(settings.webLibraryFolder.TrimEnd('/') + "/");
            if (!libUrl.EndsWith("/")) libUrl += "/";
            MidiMusic_Init(libUrl, slotCount);
            State = MidiMusicState.Loading;
        }

        bool EngineReady => State == MidiMusicState.Ready;

        void UpdateState()
        {
            if (State != MidiMusicState.Loading) return;
            int s = MidiMusic_GetState();
            if (s == 2)
            {
                State = MidiMusicState.Ready;
                MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
            }
            else if (s == 3)
            {
                error = MidiMusic_GetError();
                State = MidiMusicState.Error;
                Debug.LogError("[MidiMusic] " + error);
            }
        }

        public void Tick()
        {
            UpdateState();
            if (!EngineReady) return;
            for (int i = 0; i < slotCount; i++)
                if (MidiMusic_ConsumeEnded(i) != 0)
                    SlotEnded?.Invoke(i);
        }

        public void Reconfigure(MidiMusicSettings newSettings)
        {
            settings = newSettings;
            if (EngineReady)
                MidiMusic_SetQuality(settings.maxPolyphony, settings.enableReverbAndChorus ? 1 : 0);
        }

        // ------------------------------------------------------------ paquetes

        public string BankFileFor(SoundBankInfo bank) => !string.IsNullOrEmpty(bank.sf3) ? bank.sf3 : bank.sf2;

        public bool IsBankLoaded(string bankId) => bankId != null && readyBanks.Contains(bankId);

        public IEnumerator LoadBank(string bankId, string url, string sha256, Action<string> onError)
        {
            while (State == MidiMusicState.Loading) { UpdateState(); yield return null; }
            if (!EngineReady)
            {
                onError?.Invoke(error ?? "El motor web no está listo.");
                yield break;
            }

            if (MidiMusic_BankState(bankId) != BankLoading && MidiMusic_BankState(bankId) != BankReady)
                MidiMusic_LoadBank(bankId, url, sha256 ?? "");
            int state;
            while ((state = MidiMusic_BankState(bankId)) == BankLoading) yield return null;

            if (state == BankReady)
            {
                readyBanks.Add(bankId);
            }
            else
            {
                string e = state == BankFailed ? MidiMusic_BankError(bankId) : "No se pudo cargar el paquete " + bankId;
                Debug.LogError("[MidiMusic] " + e);
                onError?.Invoke(e);
            }
        }

        public void UnloadBank(string bankId)
        {
            readyBanks.Remove(bankId);
            if (EngineReady) MidiMusic_UnloadBank(bankId);
        }

        public void PruneBankCache(IEnumerable<string> keepUrls)
        {
            if (EngineReady) MidiMusic_PruneCache(string.Join("\n", keepUrls));
        }

        // ------------------------------------------------------------ reproducción

        bool Valid(int slot) => EngineReady && slot >= 0 && slot < slotCount;

        /// <summary>
        /// SpessaSynth, sin marcadores, loopea desde la primera nota (no desde 0) y solo reconoce los
        /// nombres exactos "loopStart"/"loopEnd". Para que el loop sea idéntico al nativo, se le
        /// envía el MIDI con los puntos que resolvió el parser propio como marcadores explícitos.
        /// </summary>
        static byte[] PatchedBytes(PreparedMidi midi)
        {
            if (patched.TryGetValue(midi, out var bytes)) return bytes;
            var seq = midi.sequence;
            try
            {
                bytes = MidiFileUtil.WithLoopMarkers(midi.bytes, seq.LoopStartTick, seq.LoopEndTick, Math.Max(seq.LengthTick, seq.LoopEndTick));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MidiMusic] No se pudieron agregar marcadores de loop: " + e.Message);
                bytes = midi.bytes;
            }
            patched.Add(midi, bytes);
            return bytes;
        }

        double WrapTime(SlotInfo info, double seconds)
        {
            var seq = info.sequence;
            if (seconds < 0 || seq == null) return 0;
            if (info.loop)
            {
                double len = seq.LoopEnd - seq.LoopStart;
                if (seconds >= seq.LoopEnd && len > 0) seconds = seq.LoopStart + (seconds - seq.LoopEnd) % len;
            }
            else if (seconds >= seq.Length)
            {
                seconds = seq.Length;
            }
            return seconds;
        }

        int MutedChannelMask(SlotInfo info)
        {
            int muted = 0, audible = 0;
            for (int t = 0; t < info.channelsByTrack.Length; t++)
            {
                if (info.mutedTracks.Contains(t)) muted |= info.channelsByTrack[t];
                else audible |= info.channelsByTrack[t];
            }
            if ((muted & audible) != 0 && !warnedSharedChannel)
            {
                warnedSharedChannel = true;
                Debug.LogWarning("[MidiMusic] WebGL: una pista silenciada comparte canal con otra que suena; en web se silencian las dos.");
            }
            return muted;
        }

        public void Play(int slot, string bankId, PreparedMidi midi, PlayParams p)
        {
            if (!Valid(slot) || midi?.bytes == null || midi.sequence == null) return;
            var info = slots[slot];
            info.sequence = midi.sequence;
            info.loop = p.loop;
            info.channelsByTrack = MidiFileUtil.ChannelsByTrack(midi.sequence);
            info.mutedTracks.Clear();
            if (p.mutedTracks != null) foreach (int t in p.mutedTracks) info.mutedTracks.Add(t);
            info.mutedChannels = MutedChannelMask(info);

            int[] overrides = Array.Empty<int>();
            int overrideCount = 0;
            if (p.programOverrides != null && p.programOverrides.Count > 0)
            {
                overrides = new int[p.programOverrides.Count * 2];
                foreach (var o in p.programOverrides)
                {
                    overrides[overrideCount * 2] = o.channel;
                    overrides[overrideCount * 2 + 1] = o.program;
                    overrideCount++;
                }
            }

            var bytes = PatchedBytes(midi);
            MidiMusic_Play(slot, bankId, bytes, bytes.Length, p.loop ? 1 : 0, p.volume, p.speed,
                (float)WrapTime(info, p.startTime), p.fadeIn, Mathf.Clamp(p.transpose, -24, 24),
                info.mutedChannels, overrides, overrideCount);
        }

        public void Stop(int slot, float fadeOutSeconds) { if (Valid(slot)) MidiMusic_Stop(slot, fadeOutSeconds); }
        public void Pause(int slot) { if (Valid(slot)) MidiMusic_Pause(slot); }
        public void Resume(int slot) { if (Valid(slot)) MidiMusic_Resume(slot); }
        public void Seek(int slot, double seconds) { if (Valid(slot)) MidiMusic_Seek(slot, WrapTime(slots[slot], seconds)); }
        public void SetVolume(int slot, float volume, float fadeSeconds) { if (Valid(slot)) MidiMusic_SetVolume(slot, volume, fadeSeconds); }
        public void SetSpeed(int slot, float speed) { if (Valid(slot)) MidiMusic_SetSpeed(slot, speed); }
        public void SetTranspose(int slot, int semitones) { if (Valid(slot)) MidiMusic_SetTranspose(slot, Mathf.Clamp(semitones, -24, 24)); }

        public void SetTrackMuted(int slot, int track, bool muted)
        {
            if (!Valid(slot)) return;
            var info = slots[slot];
            if (muted) info.mutedTracks.Add(track); else info.mutedTracks.Remove(track);
            int mask = MutedChannelMask(info);
            int changed = mask ^ info.mutedChannels;
            for (int c = 0; c < 16; c++)
                if ((changed & (1 << c)) != 0)
                    MidiMusic_SetChannelMuted(slot, c, (mask & (1 << c)) != 0 ? 1 : 0);
            info.mutedChannels = mask;
        }

        public void SetMasterVolume(float volume) { if (EngineReady) MidiMusic_SetMasterVolume(Mathf.Clamp01(volume)); }
        public double GetPosition(int slot) => Valid(slot) ? MidiMusic_GetPosition(slot) : 0;
        public bool IsPlaying(int slot) => Valid(slot) && MidiMusic_IsPlaying(slot) != 0;
        public bool IsPaused(int slot) => Valid(slot) && MidiMusic_IsPaused(slot) != 0;

        public string GetStats() => EngineReady ? MidiMusic_GetStats() : "Motor web: " + State + (error != null ? " - " + error : "");

        public void Dispose()
        {
            MidiMusic_Dispose();
            readyBanks.Clear();
            State = MidiMusicState.Uninitialized;
        }
    }
}
