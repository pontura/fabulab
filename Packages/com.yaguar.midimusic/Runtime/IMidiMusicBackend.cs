using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Yaguar.MidiMusic.Core;

namespace Yaguar.MidiMusic
{
    public enum MidiMusicState
    {
        Uninitialized,
        Loading,
        Ready,
        Error
    }

    [Serializable]
    public class MidiMusicSettings
    {
        [Tooltip("Catálogo JSON: ruta relativa a StreamingAssets o URL absoluta (http/https).")]
        public string catalogPath = "MidiMusic/catalog.json";

        [Tooltip("Carpeta (relativa a StreamingAssets) con spessasynth_bundle.min.js y spessasynth_processor.min.js. Solo WebGL.")]
        public string webLibraryFolder = "MidiMusic/web/";

        [Tooltip("Cantidad de reproductores simultáneos (ej. 0 = música, 1 = efectos).")]
        [Range(1, 8)] public int slotCount = 2;

        [Tooltip("Voces máximas por reproductor.")]
        [Range(8, 256)] public int maxPolyphony = 64;

        [Tooltip("Reverb y chorus del sintetizador (cuestan CPU).")]
        public bool enableReverbAndChorus = true;

        [Tooltip("Solo nativo. 1 = sintetiza a la frecuencia de salida. 2 = a la mitad (ej. 24 kHz) e interpola: ~mitad de CPU, menos brillo. Si autoQuality está activo, lo decide la medición.")]
        [Range(1, 2)] public int sampleRateDivisor = 1;

        [Tooltip("Solo nativo. La primera vez en cada dispositivo mide el costo de sintetizar y, si supera el umbral, usa media frecuencia. El resultado se guarda.")]
        public bool autoQuality = true;

        [Tooltip("Fracción del tiempo real que puede tomar la medición (render denso de 1 s a frecuencia completa) antes de pasar a media frecuencia. 0,12 = 12 %. Calibrado: una Galaxy Tab S6 Lite y un Moto G Stylus 2025 miden ~4 %, y su peor caso en tiempo real fue ~7,5 veces la medición.")]
        [Range(0.01f, 1f)] public float autoQualityThreshold = 0.12f;

        [Tooltip("Grupo del AudioMixer por defecto (solo nativo; en WebGL el audio sale por un AudioContext propio).")]
        public AudioMixerGroup outputMixerGroup;

        [Tooltip("Grupo del AudioMixer por slot (opcional; si falta, se usa el de por defecto). Ej.: slot 0 -> Music, slot 1 -> Sfx.")]
        public List<AudioMixerGroup> slotMixerGroups = new List<AudioMixerGroup>();

        public AudioMixerGroup MixerGroupFor(int slot) =>
            slot >= 0 && slot < slotMixerGroups.Count && slotMixerGroups[slot] != null ? slotMixerGroups[slot] : outputMixerGroup;
    }

    /// <summary>Parámetros de reproducción que recibe un backend (ya resueltos desde un MidiCue).</summary>
    public struct PlayParams
    {
        public bool loop;
        public float volume;
        public float speed;
        public int transpose;
        public float fadeIn;
        public float startTime;
        public IReadOnlyList<int> mutedTracks;
        public IReadOnlyList<ProgramOverride> programOverrides;

        public static PlayParams From(MidiCue cue) => new PlayParams
        {
            loop = cue.loop,
            volume = cue.volume,
            speed = cue.speed <= 0 ? 1f : cue.speed,
            transpose = cue.transpose,
            fadeIn = cue.fadeIn,
            startTime = cue.startTime,
            mutedTracks = cue.mutedTracks,
            programOverrides = cue.programOverrides
        };
    }

    /// <summary>MIDI listo para reproducir: los bytes (web) y la secuencia parseada (nativo y metadatos).</summary>
    public sealed class PreparedMidi
    {
        public readonly byte[] bytes;
        public readonly MidiSequence sequence;

        public PreparedMidi(byte[] bytes)
        {
            this.bytes = bytes;
            sequence = MidiSequence.Parse(bytes);
        }
    }

    /// <summary>
    /// Contrato de los motores de síntesis. Cada "slot" es un reproductor independiente
    /// (sintetizador + secuenciador) que suena en paralelo con los demás y usa un paquete de sonidos.
    /// Todos los métodos se llaman desde el hilo principal.
    /// </summary>
    public interface IMidiMusicBackend : IDisposable
    {
        string Name { get; }
        MidiMusicState State { get; }
        string Error { get; }
        int SlotCount { get; }

        /// <summary>Se dispara (en el hilo principal, desde Tick) cuando una pieza termina sola o tras un Stop con fade.</summary>
        event Action<int> SlotEnded;

        void Initialize(MonoBehaviour host, MidiMusicSettings settings);

        /// <summary>Llamar una vez por frame desde el hilo principal.</summary>
        void Tick();

        /// <summary>Polifonía, efectos y divisor de frecuencia, sin recargar paquetes. Corta lo que esté sonando.</summary>
        void Reconfigure(MidiMusicSettings settings);

        bool IsBankLoaded(string bankId);
        /// <param name="url">URL ya resuelta del archivo del paquete para este backend (sf2 en nativo, sf3 o sf2 en web).</param>
        IEnumerator LoadBank(string bankId, string url, string sha256, Action<string> onError);
        void UnloadBank(string bankId);
        /// <summary>Paquete que el backend prefiere para este info (sf2 en nativo, sf3 si existe en web).</summary>
        string BankFileFor(SoundBankInfo bank);
        /// <summary>Borra del caché propio del backend los paquetes que no están en la lista (web: Cache Storage). En nativo no hace nada: lo maneja FileCache.</summary>
        void PruneBankCache(IEnumerable<string> keepUrls);

        void Play(int slot, string bankId, PreparedMidi midi, PlayParams p);
        void Stop(int slot, float fadeOutSeconds);
        void Pause(int slot);
        void Resume(int slot);
        void Seek(int slot, double seconds);
        void SetVolume(int slot, float volume, float fadeSeconds);
        void SetSpeed(int slot, float speed);
        void SetTranspose(int slot, int semitones);
        void SetTrackMuted(int slot, int track, bool muted);
        void SetMasterVolume(float volume);

        double GetPosition(int slot);
        bool IsPlaying(int slot);
        bool IsPaused(int slot);

        /// <summary>Texto con métricas para diagnóstico.</summary>
        string GetStats();
    }

    internal static class MidiMusicPaths
    {
        public static string StreamingAssetUrl(string relativePath)
        {
            string root = Application.streamingAssetsPath.TrimEnd('/', '\\');
            string path = root + "/" + relativePath.TrimStart('/', '\\');
            if (path.Contains("://"))
                return path; // Android (jar:file://) y WebGL (http/https)
            return new Uri(path).AbsoluteUri; // Editor, escritorio, iOS: file:///
        }
    }
}
