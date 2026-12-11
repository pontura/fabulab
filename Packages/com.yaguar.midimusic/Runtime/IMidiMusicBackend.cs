using System;
using UnityEngine;
using UnityEngine.Audio;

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
        [Tooltip("Ruta de la SoundFont relativa a StreamingAssets.")]
        public string soundFontPath = "MidiMusic/GeneralUser-GS.sf2";

        [Tooltip("Carpeta (relativa a StreamingAssets) con spessasynth_bundle.min.js y spessasynth_processor.min.js. Solo WebGL.")]
        public string webLibraryFolder = "MidiMusic/web/";

        [Tooltip("Cantidad de reproductores simultáneos (ej. 0 = música, 1 = efectos).")]
        [Range(1, 8)] public int slotCount = 2;

        [Tooltip("Voces máximas por reproductor (solo nativo).")]
        [Range(8, 256)] public int maxPolyphony = 64;

        [Tooltip("Reverb y chorus del sintetizador (cuestan CPU).")]
        public bool enableReverbAndChorus = true;

        [Tooltip("Solo nativo. 1 = sintetiza a la frecuencia de salida. 2 = a la mitad (ej. 24 kHz) e interpola: ~mitad de CPU, menos brillo.")]
        [Range(1, 2)] public int sampleRateDivisor = 1;

        [Tooltip("Grupo del AudioMixer al que sale el audio (solo nativo; en WebGL el audio sale por un AudioContext propio).")]
        public AudioMixerGroup outputMixerGroup;
    }

    /// <summary>
    /// Contrato común de los motores de síntesis. Cada "slot" es un reproductor
    /// independiente (sintetizador + secuenciador) que puede sonar en paralelo con los demás.
    /// </summary>
    public interface IMidiMusicBackend : IDisposable
    {
        string Name { get; }
        MidiMusicState State { get; }
        string Error { get; }

        /// <summary>Segundos desde Initialize hasta Ready (descarga + parseo de la SoundFont).</summary>
        float LoadTimeSeconds { get; }

        int SlotCount { get; }

        void Initialize(MonoBehaviour host, MidiMusicSettings settings);

        /// <summary>Llamar una vez por frame desde el hilo principal.</summary>
        void Tick();

        /// <summary>
        /// Aplica polifonía, efectos y divisor de frecuencia sin recargar la SoundFont.
        /// En nativo recrea los sintetizadores (corta lo que esté sonando). No cambia la cantidad de slots.
        /// </summary>
        void Reconfigure(MidiMusicSettings settings);

        void Play(int slot, byte[] midiBytes, bool loop, float volume, float speed);
        void Stop(int slot);
        void SetVolume(int slot, float volume);
        void SetSpeed(int slot, float speed);
        void SetMasterVolume(float volume);

        /// <summary>Posición de reproducción en segundos.</summary>
        double GetPosition(int slot);
        bool IsPlaying(int slot);

        /// <summary>Texto con métricas para el diagnóstico de la prueba.</summary>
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
