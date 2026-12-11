using System.Diagnostics;
using System.Text;
using MeltySynth;
using UnityEngine;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Backend para Editor, escritorio, Android e iOS: MeltySynth (C#) en OnAudioFilterRead.
    /// Una sola SoundFont en memoria, compartida por todos los slots.
    /// </summary>
    public class MeltySynthBackend : IMidiMusicBackend
    {
        MidiMusicSettings settings;
        MeltySynthVoice[] voices = new MeltySynthVoice[0];
        GameObject root;
        readonly Stopwatch loadWatch = new Stopwatch();
        SoundFontLoader.Timings timings;
        float masterVolume = 1f;

        public string Name => "MeltySynth (nativo, C#)";
        public MidiMusicState State { get; private set; }
        public string Error { get; private set; }
        public float LoadTimeSeconds { get; private set; }
        public int SlotCount => voices.Length;
        public SoundFont SoundFont { get; private set; }

        public void Initialize(MonoBehaviour host, MidiMusicSettings settings)
        {
            if (State == MidiMusicState.Loading || State == MidiMusicState.Ready)
                return;
            this.settings = settings;
            State = MidiMusicState.Loading;
            loadWatch.Restart();
            string url = MidiMusicPaths.StreamingAssetUrl(settings.soundFontPath);
            host.StartCoroutine(SoundFontLoader.Load(url,
                (sf, t) => OnSoundFontLoaded(host, sf, t),
                err => { State = MidiMusicState.Error; Error = err; UnityEngine.Debug.LogError("[MidiMusic] " + err); }));
        }

        void OnSoundFontLoaded(MonoBehaviour host, SoundFont soundFont, SoundFontLoader.Timings t)
        {
            SoundFont = soundFont;
            timings = t;
            int sampleRate = AudioSettings.outputSampleRate;

            root = new GameObject("MidiMusic (MeltySynth)");
            root.transform.SetParent(host.transform, false);
            voices = new MeltySynthVoice[settings.slotCount];
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Slot " + i, typeof(AudioSource));
                go.transform.SetParent(root.transform, false);
                var voice = go.AddComponent<MeltySynthVoice>();
                voice.Initialize(soundFont, sampleRate, settings);
                voice.MasterGain = masterVolume;
                voices[i] = voice;
            }

            LoadTimeSeconds = (float)loadWatch.Elapsed.TotalSeconds;
            State = MidiMusicState.Ready;
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        // Tras AudioSettings.Reset o un cambio de dispositivo, Unity detiene los AudioSource
        // y puede cambiar la frecuencia de salida: se rearman los sintetizadores.
        void OnAudioConfigurationChanged(bool deviceWasChanged) => Reconfigure(settings);

        public void Tick() { }

        public void Reconfigure(MidiMusicSettings newSettings)
        {
            settings = newSettings;
            if (State != MidiMusicState.Ready)
                return;
            // También cubre el caso de AudioSettings.Reset (cambio de buffer DSP o de frecuencia).
            int sampleRate = AudioSettings.outputSampleRate;
            foreach (var v in voices)
            {
                v.Initialize(SoundFont, sampleRate, settings);
                v.MasterGain = masterVolume;
            }
        }

        bool Valid(int slot) => State == MidiMusicState.Ready && slot >= 0 && slot < voices.Length;

        public void Play(int slot, byte[] midiBytes, bool loop, float volume, float speed)
        {
            if (Valid(slot)) voices[slot].Play(midiBytes, loop, volume, speed);
        }

        public void Stop(int slot) { if (Valid(slot)) voices[slot].Stop(); }
        public void SetVolume(int slot, float volume) { if (Valid(slot)) voices[slot].SetVolume(volume); }
        public void SetSpeed(int slot, float speed) { if (Valid(slot)) voices[slot].SetSpeed(speed); }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            foreach (var v in voices) v.MasterGain = masterVolume;
        }

        public double GetPosition(int slot) => Valid(slot) ? voices[slot].PositionSeconds : 0;
        public bool IsPlaying(int slot) => Valid(slot) && voices[slot].IsPlaying;

        public void ResetPeaks()
        {
            foreach (var v in voices) v.ResetMax();
        }

        public string GetStats()
        {
            var sb = new StringBuilder();
            AudioSettings.GetDSPBufferSize(out int bufferLength, out int numBuffers);
            sb.AppendLine($"Sample rate: {AudioSettings.outputSampleRate} Hz | DSP buffer: {bufferLength} x {numBuffers}");
            sb.AppendLine($"SoundFont: {timings.bytes / (1024f * 1024f):0.0} MB | lectura {timings.downloadSeconds:0.00}s | parseo {timings.parseSeconds:0.00}s | total {LoadTimeSeconds:0.00}s");
            int synthRate = voices.Length > 0 ? voices[0].SynthSampleRate : 0;
            sb.AppendLine($"Polifonía máx/slot: {settings?.maxPolyphony} | reverb+chorus: {settings?.enableReverbAndChorus} | síntesis a {synthRate} Hz");
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                float load = v.BufferMs > 0 ? v.AvgRenderMs / v.BufferMs * 100f : 0f;
                float peak = v.BufferMs > 0 ? v.MaxRenderMs / v.BufferMs * 100f : 0f;
                sb.AppendLine($"Slot {i}: voces {v.ActiveVoices,3} | render prom {v.AvgRenderMs:0.00} ms (pico {v.MaxRenderMs:0.00}) / buffer {v.BufferMs:0.0} ms | carga {load:0}% (pico {peak:0}%)");
            }
            return sb.ToString();
        }

        public void Dispose()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            if (root != null)
                Object.Destroy(root);
            voices = new MeltySynthVoice[0];
            State = MidiMusicState.Uninitialized;
        }
    }
}
