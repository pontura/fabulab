using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Yaguar.MidiMusic;
using Yaguar.MidiMusic.Core;
using Yaguar.MidiMusic.Native;

/// <summary>
/// Escena de prueba de la librería (etapas 2 y 3): catálogo, transporte, parámetros, calidad y métricas.
/// UI en IMGUI para no depender de prefabs: funciona igual en Editor, Android, iOS y WebGL.
/// </summary>
public class MidiMusicSpike : MonoBehaviour
{
    const int MusicSlot = MidiMusicPlayer.MusicSlot;
    const int FxSlot = MidiMusicPlayer.FxSlot;

    [SerializeField] MidiMusicPlayer player;

    float musicVolume = 0.8f;
    float fxVolume = 1f;
    float musicSpeed = 1f;
    int transpose;
    float masterVolume = 1f;
    float fadeSeconds = 1f;

    string stats = "";
    float statsTimer;
    float avgFrameMs;
    Vector2 scroll;
    readonly List<string> log = new List<string>();

    void Awake()
    {
        if (player == null) player = GetComponent<MidiMusicPlayer>();
        Application.targetFrameRate = 60;
        player.Ready += () => Log("Listo: catálogo y paquetes de preload cargados");
        player.CueStarted += (slot, cue) => Log($"Slot {slot}: empieza {cue.cueId}");
        player.CueEnded += (slot, cue) => Log($"Slot {slot}: terminó {cue.cueId}");
        player.CueFailed += (slot, id, error) => Log($"Slot {slot}: ERROR {id}: {error}");
    }

    void Log(string line)
    {
        log.Insert(0, $"{Time.realtimeSinceStartup:0.0}s  {line}");
        if (log.Count > 8) log.RemoveAt(log.Count - 1);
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

    string BuildStats()
    {
        var sb = new StringBuilder();
        var b = player.Backend;
        sb.AppendLine($"Plataforma: {Application.platform} | Backend: {b.Name} | Listo: {player.IsReady}");
        sb.AppendLine($"Build: {ScriptingBackend} | development: {Debug.isDebugBuild} | {SystemInfo.deviceModel} | CPU: {SystemInfo.processorType} x{SystemInfo.processorCount}");
        if (player.CatalogError != null) sb.AppendLine("ERROR catálogo: " + player.CatalogError);
        if (b.State == MidiMusicState.Error) sb.AppendLine("ERROR motor: " + b.Error);
        var q = player.QualityCheck;
        if (b is MeltySynthBackend)
            sb.AppendLine(q.done
                ? $"Calidad automática: medición {q.load:P1} (umbral {player.Settings.autoQualityThreshold:P0}) -> {(q.sampleRateDivisor == 2 ? "media frecuencia" : "frecuencia completa")}{(q.fromSavedResult ? " [guardado]" : "")}"
                : "Calidad automática: sin medir");
        sb.Append(b.GetStats());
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
        GUILayout.Label("<b>MIDI Music — prueba de la librería</b>", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16 });

        if (player == null || !player.IsReady)
        {
            GUILayout.Label(player?.CatalogError ?? "Cargando catálogo y paquetes...");
#if UNITY_WEBGL && !UNITY_EDITOR
            GUILayout.Label("En web, tocá la pantalla una vez para habilitar el audio.");
#endif
            GUILayout.Label(stats);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            return;
        }

        var catalog = player.Catalog;
        MusicSection(catalog);
        GUILayout.Space(8);
        FxSection(catalog);
        GUILayout.Space(8);
        QualityPanel();
        GUILayout.Space(8);
        GUILayout.Label("Eventos:\n" + string.Join("\n", log));
        GUILayout.Space(8);
        GUILayout.Label(stats);

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void MusicSection(MusicCatalog catalog)
    {
        var cue = player.GetCurrentCue(MusicSlot);
        string state = cue == null ? "-" : cue.cueId + (player.IsPaused(MusicSlot) ? " (pausa)" : "");
        GUILayout.Label($"Música (slot {MusicSlot}) — {state}");

        GUILayout.BeginHorizontal();
        foreach (var item in catalog.items.Where(i => i.IsLoop))
        {
            if (GUILayout.Button(item.title, GUILayout.Height(40)))
            {
                var c = new MidiCue(item.id, loop: true, musicVolume) { speed = musicSpeed, transpose = transpose, fadeIn = 0.3f };
                player.Play(MusicSlot, c);
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(player.IsPaused(MusicSlot) ? "Reanudar" : "Pausa", GUILayout.Height(36)))
        {
            if (player.IsPaused(MusicSlot)) player.Resume(MusicSlot); else player.Pause(MusicSlot);
        }
        if (GUILayout.Button("Stop", GUILayout.Height(36))) player.Stop(MusicSlot);
        if (GUILayout.Button($"Stop con fade ({fadeSeconds:0.0}s)", GUILayout.Height(36))) player.Stop(MusicSlot, fadeSeconds);
        if (GUILayout.Button("Volumen a 0,2 con fade", GUILayout.Height(36))) { musicVolume = 0.2f; player.SetVolume(MusicSlot, musicVolume, fadeSeconds); }
        if (GUILayout.Button("Volumen a 0,8 con fade", GUILayout.Height(36))) { musicVolume = 0.8f; player.SetVolume(MusicSlot, musicVolume, fadeSeconds); }
        GUILayout.EndHorizontal();

        // Posición y seek.
        var seq = cue != null ? player.GetSequence(cue.cueId) : null;
        if (seq != null)
        {
            float pos = (float)player.GetPosition(MusicSlot);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Posición {pos:0.00}s / {seq.Length:0.00}s (loop {seq.LoopStart:0.0}–{seq.LoopEnd:0.0}, {seq.InitialBpm:0} bpm)", GUILayout.Width(380));
            float v = GUILayout.HorizontalSlider(pos, 0f, (float)seq.Length, GUILayout.Height(24));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(v - pos) > 0.25f) player.Seek(MusicSlot, v); // el usuario movió el slider

            // Pistas: silenciar por nombre.
            GUILayout.BeginHorizontal();
            GUILayout.Label("Pistas:", GUILayout.Width(60));
            for (int t = 0; t < seq.TrackCount; t++)
            {
                if (!seq.Events.Any(e => e.track == t && e.IsNoteOn)) continue; // pista sin notas (conductor)
                bool muted = cue.mutedTracks.Contains(t);
                string name = string.IsNullOrEmpty(seq.TrackNames[t]) ? "pista " + t : seq.TrackNames[t];
                bool on = GUILayout.Toggle(!muted, name, "Button", GUILayout.Height(32));
                if (on == muted) player.SetTrackMuted(MusicSlot, t, !on);
            }
            GUILayout.EndHorizontal();
        }

        musicVolume = Slider("Volumen música", musicVolume, 0f, 1f, v => player.SetVolume(MusicSlot, v));
        musicSpeed = Slider("Velocidad", musicSpeed, 0.5f, 2f, v => player.SetSpeed(MusicSlot, v));
        transpose = Mathf.RoundToInt(Slider("Transponer (semitonos)", transpose, -12f, 12f, v => player.SetTranspose(MusicSlot, Mathf.RoundToInt(v))));
        fadeSeconds = Slider("Duración de fades", fadeSeconds, 0.1f, 4f, _ => { });
    }

    void FxSection(MusicCatalog catalog)
    {
        GUILayout.Label($"Efectos (slot {FxSlot})");
        GUILayout.BeginHorizontal();
        foreach (var item in catalog.items.Where(i => !i.IsLoop))
        {
            if (GUILayout.Button(item.title, GUILayout.Height(50)))
                player.Play(FxSlot, new MidiCue(item.id, loop: false, fxVolume));
        }
        GUILayout.EndHorizontal();
        fxVolume = Slider("Volumen efectos", fxVolume, 0f, 1f, v => player.SetVolume(FxSlot, v));
        masterVolume = Slider("Volumen general", masterVolume, 0f, 1f, v => player.SetMasterVolume(v));
    }

    static readonly int[] PolyphonyOptions = { 16, 24, 32, 48, 64 };
    static readonly int[] DspBufferOptions = { 256, 512, 1024, 2048 };

    void QualityPanel()
    {
        var s = player.Settings;
        bool native = player.Backend is MeltySynthBackend;
        bool changed = false;

        GUILayout.Label("Calidad (corta lo que suena)");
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
        if (fx != s.enableReverbAndChorus) { s.enableReverbAndChorus = fx; changed = true; }
        if (native)
        {
            bool half = GUILayout.Toggle(s.sampleRateDivisor == 2, s.sampleRateDivisor == 2 ? "Media frecuencia: SÍ" : "Media frecuencia: NO", "Button", GUILayout.Height(32));
            if (half != (s.sampleRateDivisor == 2)) { s.sampleRateDivisor = half ? 2 : 1; changed = true; }
            if (GUILayout.Button("Reiniciar picos", GUILayout.Height(32))) ((MeltySynthBackend)player.Backend).ResetPeaks();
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
                    var config = AudioSettings.GetConfiguration();
                    config.dspBufferSize = size;
                    AudioSettings.Reset(config); // el backend se rearma solo (OnAudioConfigurationChanged)
                }
            }
            GUILayout.EndHorizontal();
        }

        if (native)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Repetir medición (umbral 12%)", GUILayout.Height(32)))
            {
                s.autoQualityThreshold = 0.12f;
                StartCoroutine(player.RerunQualityCheck());
            }
            if (GUILayout.Button("Repetir medición con umbral 1% (fuerza media frecuencia)", GUILayout.Height(32)))
            {
                s.autoQualityThreshold = 0.01f;
                StartCoroutine(player.RerunQualityCheck());
            }
            GUILayout.EndHorizontal();
        }

        if (changed) player.ApplySettings();
    }

    static float Slider(string label, float value, float min, float max, System.Action<float> onChange)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{label}: {value:0.00}", GUILayout.Width(220));
        float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(24));
        GUILayout.EndHorizontal();
        if (!Mathf.Approximately(v, value)) onChange(v);
        return v;
    }
}
