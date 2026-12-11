using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Yaguar.MidiMusic;
using Yaguar.MidiMusic.Native;

/// <summary>
/// Escena de la prueba de factibilidad. UI en IMGUI para no depender de prefabs:
/// funciona igual en Editor, Android, iOS y WebGL.
/// </summary>
public class MidiMusicSpike : MonoBehaviour
{
    const int MusicSlot = 0;
    const int FxSlot = 1;

    [SerializeField] MidiMusicPlayer player;
    [SerializeField] MidiAsset[] loops = new MidiAsset[0];
    [SerializeField] MidiAsset[] effects = new MidiAsset[0];
    [SerializeField] MidiAsset stress = null;

    float musicVolume = 0.8f;
    float fxVolume = 1f;
    float musicSpeed = 1f;
    float masterVolume = 1f;
    string currentLoop = "-";
    MidiAsset currentLoopAsset;

    string stats = "";
    float statsTimer;
    float avgFrameMs;
    Vector2 scroll;

    // Plan B (render offline)
    AudioSource offlineSource;
    string offlineReport = "";
    bool offlineBusy;
    MeltySynth.SoundFont offlineSoundFont;

    void Awake()
    {
        if (player == null) player = GetComponent<MidiMusicPlayer>();
        offlineSource = gameObject.AddComponent<AudioSource>();
        offlineSource.playOnAwake = false;
        offlineSource.loop = true;
        Application.targetFrameRate = 60;
    }

    void Update()
    {
        avgFrameMs = avgFrameMs * 0.95f + Time.unscaledDeltaTime * 1000f * 0.05f;
        statsTimer -= Time.unscaledDeltaTime;
        if (statsTimer <= 0f && player != null && player.Backend != null)
        {
            statsTimer = 0.5f;
            stats = BuildStats();
        }
    }

    static string ScriptingBackend =>
#if ENABLE_IL2CPP
        "IL2CPP";
#else
        "Mono";
#endif

    static readonly int[] PolyphonyOptions = { 16, 24, 32, 48, 64 };
    static readonly int[] DspBufferOptions = { 256, 512, 1024, 2048 };

    void QualityPanel()
    {
        var s = player.Settings;
        bool native = player.Backend is MeltySynthBackend;
        bool changed = false;

        GUILayout.Label("Calidad (se aplica al instante; la música vuelve a arrancar)");
        GUILayout.BeginHorizontal();
        GUILayout.Label("Voces máx:", GUILayout.Width(90));
        foreach (int p in PolyphonyOptions)
        {
            if (GUILayout.Toggle(s.maxPolyphony == p, p.ToString(), "Button", GUILayout.Height(32)) && s.maxPolyphony != p)
            {
                s.maxPolyphony = p;
                changed = true;
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        bool fx = GUILayout.Toggle(s.enableReverbAndChorus, s.enableReverbAndChorus ? "Reverb+chorus: SÍ" : "Reverb+chorus: NO", "Button", GUILayout.Height(32));
        if (fx != s.enableReverbAndChorus)
        {
            s.enableReverbAndChorus = fx;
            changed = true;
        }
        if (native)
        {
            bool half = GUILayout.Toggle(s.sampleRateDivisor == 2, s.sampleRateDivisor == 2 ? "Síntesis a media frecuencia: SÍ" : "Síntesis a media frecuencia: NO", "Button", GUILayout.Height(32));
            if (half != (s.sampleRateDivisor == 2))
            {
                s.sampleRateDivisor = half ? 2 : 1;
                changed = true;
            }
        }
        GUILayout.EndHorizontal();

        if (native)
        {
            AudioSettings.GetDSPBufferSize(out int bufferLength, out _);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Buffer DSP:", GUILayout.Width(90));
            foreach (int size in DspBufferOptions)
            {
                if (GUILayout.Toggle(bufferLength == size, size.ToString(), "Button", GUILayout.Height(32)) && bufferLength != size)
                {
                    // Más chico = menos latencia, más costo fijo por callback.
                    var config = AudioSettings.GetConfiguration();
                    config.dspBufferSize = size;
                    AudioSettings.Reset(config); // dispara OnAudioConfigurationChanged -> el backend se rearma
                    RestartMusic();
                }
            }
            GUILayout.EndHorizontal();
        }

        if (changed)
        {
            player.ApplySettings();
            RestartMusic();
        }
    }

    void RestartMusic()
    {
        if (currentLoopAsset != null)
            player.Play(MusicSlot, currentLoopAsset, true, musicVolume, musicSpeed);
        if (player.Backend is MeltySynthBackend native)
            native.ResetPeaks();
    }

    string BuildStats()
    {
        var sb = new StringBuilder();
        var b = player.Backend;
        sb.AppendLine($"Plataforma: {Application.platform} | Backend: {b.Name} | Estado: {b.State}");
        sb.AppendLine($"Build: {ScriptingBackend} | development: {Debug.isDebugBuild} | {SystemInfo.deviceModel} | CPU: {SystemInfo.processorType} x{SystemInfo.processorCount} {SystemInfo.processorFrequency} MHz");
        if (b.State == MidiMusicState.Error) sb.AppendLine("ERROR: " + b.Error);
        if (b.State == MidiMusicState.Ready)
        {
            sb.Append(b.GetStats());
            for (int i = 0; i < b.SlotCount; i++)
                sb.AppendLine($"Slot {i}: {(b.IsPlaying(i) ? "sonando" : "detenido")} | posición {b.GetPosition(i):0.00}s");
        }
        sb.AppendLine($"Frame prom: {avgFrameMs:0.0} ms | Memoria Unity: {Profiler.GetTotalAllocatedMemoryLong() / 1048576f:0} MB | GC: {System.GC.GetTotalMemory(false) / 1048576f:0} MB");
        return sb.ToString();
    }

    void OnGUI()
    {
        float scale = Mathf.Max(1f, Mathf.Min(Screen.width / 800f, Screen.height / 600f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;

        GUILayout.BeginArea(new Rect(10, 10, w - 20, h - 20));
        scroll = GUILayout.BeginScrollView(scroll);

        GUILayout.Label("<b>MIDI Music — prueba de factibilidad</b>", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16 });

        bool ready = player != null && player.IsReady;
        if (!ready)
        {
            GUILayout.Label(player == null ? "Falta MidiMusicPlayer" : $"Cargando motor... ({player.State})");
#if UNITY_WEBGL && !UNITY_EDITOR
            GUILayout.Label("En web, tocá la pantalla una vez para habilitar el audio.");
#endif
        }

        GUI.enabled = ready;

        GUILayout.Label($"Música (slot {MusicSlot}) — sonando: {currentLoop}");
        GUILayout.BeginHorizontal();
        foreach (var loop in loops)
        {
            if (loop != null && GUILayout.Button(loop.name, GUILayout.Height(40)))
            {
                player.Play(MusicSlot, loop, true, musicVolume, musicSpeed);
                currentLoop = loop.name;
                currentLoopAsset = loop;
            }
        }
        if (stress != null && GUILayout.Button("STRESS", GUILayout.Height(40)))
        {
            player.Play(MusicSlot, stress, true, musicVolume, musicSpeed);
            currentLoop = stress.name;
            currentLoopAsset = stress;
        }
        if (GUILayout.Button("Stop", GUILayout.Height(40)))
        {
            player.Stop(MusicSlot);
            currentLoop = "-";
            currentLoopAsset = null;
        }
        GUILayout.EndHorizontal();

        musicVolume = Slider("Volumen música", musicVolume, 0f, 1f, v => player.SetVolume(MusicSlot, v));
        musicSpeed = Slider("Velocidad música", musicSpeed, 0.5f, 2f, v => player.SetSpeed(MusicSlot, v));

        GUILayout.Space(8);
        GUILayout.Label($"Efectos (slot {FxSlot}) — tocar varias veces seguidas para probar latencia");
        GUILayout.BeginHorizontal();
        foreach (var fx in effects)
        {
            if (fx != null && GUILayout.Button(fx.name, GUILayout.Height(50)))
                player.Play(FxSlot, fx, false, fxVolume, 1f);
        }
        GUILayout.EndHorizontal();
        fxVolume = Slider("Volumen efectos", fxVolume, 0f, 1f, v => player.SetVolume(FxSlot, v));
        masterVolume = Slider("Volumen general", masterVolume, 0f, 1f, v => player.SetMasterVolume(v));

        if (player != null && player.Backend is MeltySynthBackend native && GUILayout.Button("Reiniciar picos de CPU"))
            native.ResetPeaks();

        GUILayout.Space(8);
        if (ready)
            QualityPanel();

        GUILayout.Space(8);
        GUILayout.Label("Plan B: render offline a AudioClip (MeltySynth en C#; en WebGL carga la SF2 en el heap de Unity)");
        GUI.enabled = !offlineBusy;
        GUILayout.BeginHorizontal();
        if (loops.Length > 0 && loops[0] != null && GUILayout.Button("Render offline: " + loops[0].name, GUILayout.Height(36)))
            StartCoroutine(OfflineRender(loops[0]));
        if (GUILayout.Button("Stop offline", GUILayout.Height(36)))
            offlineSource.Stop();
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        if (!string.IsNullOrEmpty(offlineReport)) GUILayout.Label(offlineReport);

        GUILayout.Space(8);
        GUILayout.Label(stats);

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    static float Slider(string label, float value, float min, float max, System.Action<float> onChange)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{label}: {value:0.00}", GUILayout.Width(180));
        float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(24));
        GUILayout.EndHorizontal();
        if (!Mathf.Approximately(v, value)) onChange(v);
        return v;
    }

    IEnumerator OfflineRender(MidiAsset midi)
    {
        offlineBusy = true;
        offlineReport = "Renderizando...";

        if (offlineSoundFont == null && player.Backend is MeltySynthBackend native && native.SoundFont != null)
            offlineSoundFont = native.SoundFont;

        if (offlineSoundFont == null)
        {
            string error = null;
            SoundFontLoader.Timings timings = default;
            string url = Application.streamingAssetsPath.TrimEnd('/') + "/" + player.Settings.soundFontPath;
            if (!url.Contains("://")) url = new System.Uri(url).AbsoluteUri;
            yield return SoundFontLoader.Load(url, (sf, t) => { offlineSoundFont = sf; timings = t; }, e => error = e);
            if (error != null)
            {
                offlineReport = error;
                offlineBusy = false;
                yield break;
            }
            offlineReport = $"SF2 en C#: descarga {timings.downloadSeconds:0.00}s, parseo {timings.parseSeconds:0.00}s. ";
        }
        else offlineReport = "";

        yield return null;
        try
        {
            var result = OfflineMidiRenderer.Render(offlineSoundFont, midi.Data, AudioSettings.outputSampleRate);
            offlineSource.clip = result.clip;
            offlineSource.Play();
            offlineReport += $"Render de {result.audioSeconds:0.0}s de audio en {result.renderSeconds:0.00}s (x{result.audioSeconds / Mathf.Max(0.001f, result.renderSeconds):0.0} tiempo real).";
        }
        catch (System.Exception e)
        {
            offlineReport += "Falló: " + e.Message;
        }
        offlineBusy = false;
    }
}
