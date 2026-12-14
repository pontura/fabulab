using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MeltySynth;
using UnityEngine;
using Yaguar.MidiMusic.Core;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Backend para Editor, escritorio, Android e iOS: MidiSequencer + MeltySynth en OnAudioFilterRead.
    /// Cada paquete de sonidos (SoundFont) se carga una vez y lo comparten los slots que lo usen.
    /// </summary>
    public class MeltySynthBackend : IMidiMusicBackend
    {
        sealed class BankEntry
        {
            public SoundFont soundFont;
            public long bytes;
            public float loadSeconds;
        }

        MidiMusicSettings settings;
        MeltySynthVoice[] voices = Array.Empty<MeltySynthVoice>();
        GameObject root;
        readonly Dictionary<string, BankEntry> banks = new Dictionary<string, BankEntry>();
        readonly HashSet<string> loading = new HashSet<string>();
        float masterVolume = 1f;

        public string Name => "MeltySynth (nativo, C#)";
        public MidiMusicState State { get; private set; }
        public string Error { get; private set; }
        public int SlotCount => voices.Length;
        public event Action<int> SlotEnded;

        public void Initialize(MonoBehaviour host, MidiMusicSettings settings)
        {
            if (State == MidiMusicState.Ready) return;
            this.settings = settings;

            root = new GameObject("MidiMusic (MeltySynth)");
            root.transform.SetParent(host.transform, false);
            int rate = AudioSettings.outputSampleRate;
            voices = new MeltySynthVoice[settings.slotCount];
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Slot " + i, typeof(AudioSource));
                go.transform.SetParent(root.transform, false);
                var v = go.AddComponent<MeltySynthVoice>();
                v.SetupOutput(rate, settings.MixerGroupFor(i));
                v.MasterGain = masterVolume;
                voices[i] = v;
            }
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
            State = MidiMusicState.Ready;
        }

        public void Tick()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null && voices[i].ConsumeEnded())
                    SlotEnded?.Invoke(i);
            }
        }

        // ------------------------------------------------------------ paquetes

        public string BankFileFor(SoundBankInfo bank) => bank.sf2;

        public void PruneBankCache(System.Collections.Generic.IEnumerable<string> keepUrls) { /* FileCache.Prune */ }

        public bool IsBankLoaded(string bankId) => bankId != null && banks.ContainsKey(bankId);

        public IEnumerator LoadBank(string bankId, string url, string sha256, Action<string> onError)
        {
            if (banks.ContainsKey(bankId)) yield break;
            if (loading.Contains(bankId))
            {
                while (loading.Contains(bankId)) yield return null; // otra corrutina ya lo está cargando
                if (!banks.ContainsKey(bankId)) onError?.Invoke($"No se pudo cargar el paquete {bankId}.");
                yield break;
            }

            loading.Add(bankId);
            var sw = Stopwatch.StartNew();
            byte[] bytes = null;
            string error = null;
            yield return FileCache.Load(url, sha256, b => bytes = b, e => error = e);

            SoundFont soundFont = null;
            if (error == null)
            {
                var task = Task.Run(() => new SoundFont(new MemoryStream(bytes)));
                while (!task.IsCompleted) yield return null;
                if (task.IsFaulted) error = $"Paquete {bankId} inválido: {task.Exception?.GetBaseException().Message}";
                else soundFont = task.Result;
            }
            loading.Remove(bankId);

            if (error != null)
            {
                Debug.LogError("[MidiMusic] " + error);
                onError?.Invoke(error);
                yield break;
            }
            banks[bankId] = new BankEntry { soundFont = soundFont, bytes = bytes.Length, loadSeconds = (float)sw.Elapsed.TotalSeconds };
        }

        /// <summary>SoundFont de un paquete cargado (para render offline), o null.</summary>
        public SoundFont GetSoundFont(string bankId) => bankId != null && banks.TryGetValue(bankId, out var b) ? b.soundFont : null;

        public void UnloadBank(string bankId)
        {
            // Los slots que todavía usen el paquete conservan su motor; el SoundFont se libera cuando nadie lo referencia.
            banks.Remove(bankId);
        }

        // ------------------------------------------------------------ reproducción

        bool Valid(int slot) => State == MidiMusicState.Ready && slot >= 0 && slot < voices.Length;

        public void Play(int slot, string bankId, PreparedMidi midi, PlayParams p)
        {
            if (!Valid(slot)) return;
            if (!banks.TryGetValue(bankId, out var bank))
            {
                Debug.LogError($"[MidiMusic] Paquete no cargado: {bankId}");
                return;
            }
            var v = voices[slot];
            if (v.BankId != bankId)
                v.SetEngine(new MeltySynthVoice.Engine(bank.soundFont, AudioSettings.outputSampleRate, settings), bankId);
            v.Play(midi.sequence, p);
        }

        public void Stop(int slot, float fadeOutSeconds) { if (Valid(slot)) voices[slot].Stop(fadeOutSeconds); }
        public void Pause(int slot) { if (Valid(slot)) voices[slot].Pause(); }
        public void Resume(int slot) { if (Valid(slot)) voices[slot].Resume(); }
        public void Seek(int slot, double seconds) { if (Valid(slot)) voices[slot].Seek(seconds); }
        public void SetVolume(int slot, float volume, float fadeSeconds) { if (Valid(slot)) voices[slot].SetVolume(volume, fadeSeconds); }
        public void SetSpeed(int slot, float speed) { if (Valid(slot)) voices[slot].SetSpeed(speed); }
        public void SetTranspose(int slot, int semitones) { if (Valid(slot)) voices[slot].SetTranspose(semitones); }
        public void SetTrackMuted(int slot, int track, bool muted) { if (Valid(slot)) voices[slot].SetTrackMuted(track, muted); }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            foreach (var v in voices) if (v != null) v.MasterGain = masterVolume;
        }

        public double GetPosition(int slot) => Valid(slot) ? voices[slot].PositionSeconds : 0;
        public bool IsPlaying(int slot) => Valid(slot) && voices[slot].IsPlaying;
        public bool IsPaused(int slot) => Valid(slot) && voices[slot].IsPaused;

        // ------------------------------------------------------------ configuración

        public void Reconfigure(MidiMusicSettings newSettings)
        {
            settings = newSettings;
            if (State != MidiMusicState.Ready) return;
            int rate = AudioSettings.outputSampleRate;
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                v.SetupOutput(rate, settings.MixerGroupFor(i));
                if (v.BankId != null && banks.TryGetValue(v.BankId, out var bank))
                    v.SetEngine(new MeltySynthVoice.Engine(bank.soundFont, rate, settings), v.BankId);
            }
        }

        // Tras AudioSettings.Reset o un cambio de dispositivo, Unity detiene los AudioSource
        // y puede cambiar la frecuencia de salida: se rearman las salidas y los motores.
        void OnAudioConfigurationChanged(bool deviceWasChanged) => Reconfigure(settings);

        public void ResetPeaks()
        {
            foreach (var v in voices) v.ResetMax();
        }

        public string GetStats()
        {
            var sb = new StringBuilder();
            AudioSettings.GetDSPBufferSize(out int bufferLength, out int numBuffers);
            sb.AppendLine($"Sample rate: {AudioSettings.outputSampleRate} Hz | DSP buffer: {bufferLength} x {numBuffers}");
            foreach (var kv in banks)
                sb.AppendLine($"Paquete '{kv.Key}': {kv.Value.bytes / (1024f * 1024f):0.0} MB, cargado en {kv.Value.loadSeconds:0.00}s");
            int synthRate = voices.Length > 0 ? voices[0].SynthSampleRate : 0;
            sb.AppendLine($"Polifonía máx/slot: {settings?.maxPolyphony} | reverb+chorus: {settings?.enableReverbAndChorus} | síntesis a {synthRate} Hz");
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                float load = v.BufferMs > 0 ? v.AvgRenderMs / v.BufferMs * 100f : 0f;
                float peak = v.BufferMs > 0 ? v.MaxRenderMs / v.BufferMs * 100f : 0f;
                sb.AppendLine($"Slot {i} [{v.BankId ?? "-"}]: voces {v.ActiveVoices,3} | render {v.AvgRenderMs:0.00} ms (pico {v.MaxRenderMs:0.00}) / {v.BufferMs:0.0} ms | carga {load:0}% (pico {peak:0}%)");
            }
            return sb.ToString();
        }

        public void Dispose()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            if (root != null) Object.Destroy(root);
            voices = Array.Empty<MeltySynthVoice>();
            banks.Clear();
            State = MidiMusicState.Uninitialized;
        }
    }
}
