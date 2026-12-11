using UnityEngine;
using Yaguar.MidiMusic.Native;
using Yaguar.MidiMusic.Web;

namespace Yaguar.MidiMusic
{
    /// <summary>
    /// Fachada: elige el backend según la plataforma y expone una API única.
    /// WebGL -> SpessaSynth (JS). Resto (Editor incluido) -> MeltySynth (C#).
    /// </summary>
    public class MidiMusicPlayer : MonoBehaviour
    {
        [SerializeField] MidiMusicSettings settings = new MidiMusicSettings();
        [SerializeField] bool initializeOnStart = true;

        public IMidiMusicBackend Backend { get; private set; }
        public MidiMusicSettings Settings => settings;
        public MidiMusicState State => Backend?.State ?? MidiMusicState.Uninitialized;
        public bool IsReady => State == MidiMusicState.Ready;

        void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Backend = new WebMidiBackend();
#else
            Backend = new MeltySynthBackend();
#endif
        }

        void Start()
        {
            if (initializeOnStart)
                Initialize();
        }

        public void Initialize() => Backend.Initialize(this, settings);

        /// <summary>Aplica los cambios hechos en Settings (polifonía, efectos, divisor) sin recargar la SoundFont.</summary>
        public void ApplySettings() => Backend.Reconfigure(settings);

        void Update() => Backend?.Tick();

        void OnDestroy()
        {
            Backend?.Dispose();
            Backend = null;
        }

        public void Play(int slot, MidiAsset midi, bool loop, float volume = 1f, float speed = 1f)
        {
            if (midi != null && midi.Data != null)
                Backend.Play(slot, midi.Data, loop, volume, speed);
        }

        public void Stop(int slot) => Backend.Stop(slot);
        public void SetVolume(int slot, float volume) => Backend.SetVolume(slot, volume);
        public void SetSpeed(int slot, float speed) => Backend.SetSpeed(slot, speed);
        public void SetMasterVolume(float volume) => Backend.SetMasterVolume(volume);
        public double GetPosition(int slot) => Backend.GetPosition(slot);
        public bool IsPlaying(int slot) => Backend.IsPlaying(slot);
    }
}
