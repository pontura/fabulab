using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Yaguar.MidiMusic.Core;
using Yaguar.MidiMusic.Native;
using Yaguar.MidiMusic.Web;

namespace Yaguar.MidiMusic
{
    /// <summary>
    /// Punto de entrada de la librería. Carga el catálogo, prepara piezas (MIDI + paquete de
    /// sonidos) bajo demanda y las reproduce en slots. Elige el motor según la plataforma:
    /// WebGL -> SpessaSynth (JS); resto, Editor incluido -> MeltySynth (C#).
    ///
    /// Uso típico:
    ///   player.Play(MidiMusicPlayer.MusicSlot, "loop_aventura");
    ///   player.Play(MidiMusicPlayer.FxSlot, "fx_salto");
    ///   player.Stop(MidiMusicPlayer.MusicSlot, fadeOutSeconds: 1f);
    ///
    /// Play no bloquea: si la pieza no está preparada, la descarga/carga y suena al terminar
    /// (CueStarted avisa cuándo). Para un arranque inmediato, llamar antes a Prepare/PrepareAll.
    /// </summary>
    public class MidiMusicPlayer : MonoBehaviour
    {
        public const int MusicSlot = 0;
        public const int FxSlot = 1;

        [SerializeField] MidiMusicSettings settings = new MidiMusicSettings();
        [SerializeField] bool initializeOnStart = true;

        public IMidiMusicBackend Backend { get; private set; }
        public MidiMusicSettings Settings => settings;
        public MusicCatalog Catalog { get; private set; }
        public string CatalogError { get; private set; }

        /// <summary>Motor iniciado, catálogo cargado y paquetes marcados como preload listos.</summary>
        public bool IsReady { get; private set; }

        public event Action Ready;
        public event Action<int, MidiCue> CueStarted;
        /// <summary>La pieza terminó sola (sin loop) o terminó su fade de salida.</summary>
        public event Action<int, MidiCue> CueEnded;
        public event Action<int, string, string> CueFailed; // slot, cueId, error

        string catalogBaseUrl;
        readonly Dictionary<string, PreparedMidi> midiCache = new Dictionary<string, PreparedMidi>();
        readonly HashSet<string> loadedBanks = new HashSet<string>();
        MidiCue[] current = Array.Empty<MidiCue>();
        string[] slotBank = Array.Empty<string>();
        int[] requestId = Array.Empty<int>();
        bool initialized;

        void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Backend = new WebMidiBackend();
#else
            Backend = new MeltySynthBackend();
#endif
            Backend.SlotEnded += OnSlotEnded;
        }

        void Start()
        {
            if (initializeOnStart)
                Initialize();
        }

        void Update() => Backend?.Tick();

        void OnDestroy()
        {
            if (Backend != null)
            {
                Backend.SlotEnded -= OnSlotEnded;
                Backend.Dispose();
                Backend = null;
            }
        }

        // ------------------------------------------------------------ inicio y catálogo

        /// <summary>Inicia el motor y carga el catálogo de settings.catalogPath.</summary>
        public void Initialize()
        {
            if (initialized) return;
            InitBackend();
            StartCoroutine(LoadCatalogRoutine(FileCache.ToUrl(settings.catalogPath)));
        }

        /// <summary>Inicia el motor con un catálogo armado por código (por ejemplo, de un backend propio).</summary>
        public void Initialize(MusicCatalog catalog, string filesBaseUrl)
        {
            if (initialized) return;
            InitBackend();
            StartCoroutine(UseCatalogRoutine(catalog, FileCache.ToUrl(filesBaseUrl)));
        }

        void InitBackend()
        {
            initialized = true;
            LoadSavedQuality(); // antes de crear motores: la frecuencia de síntesis ya queda decidida
            Backend.Initialize(this, settings);
            int n = Backend.SlotCount > 0 ? Backend.SlotCount : settings.slotCount;
            current = new MidiCue[n];
            slotBank = new string[n];
            requestId = new int[n];
        }

        IEnumerator LoadCatalogRoutine(string url)
        {
            string json = null;
            yield return FileCache.Load(url, null, b => json = System.Text.Encoding.UTF8.GetString(b), e => CatalogError = e);
            if (json == null)
            {
                Debug.LogError("[MidiMusic] " + CatalogError);
                yield break;
            }
            MusicCatalog catalog;
            try { catalog = JsonUtility.FromJson<MusicCatalog>(json); }
            catch (Exception e)
            {
                CatalogError = $"Catálogo inválido ({url}): {e.Message}";
                Debug.LogError("[MidiMusic] " + CatalogError);
                yield break;
            }
            yield return UseCatalogRoutine(catalog, FileCache.BaseOf(url));
        }

        IEnumerator UseCatalogRoutine(MusicCatalog catalog, string baseUrl)
        {
            var problems = catalog.Validate();
            foreach (var p in problems) Debug.LogWarning("[MidiMusic] Catálogo: " + p);
            Catalog = catalog;
            catalogBaseUrl = baseUrl;

            if (FileCache.IsRemote(baseUrl))
                PruneCache();

            foreach (var bank in catalog.banks)
            {
                if (bank.preload)
                    yield return EnsureBank(bank.id, null);
            }

            // Web: los paquetes quedan en Cache Storage aunque vengan de StreamingAssets; se borran
            // las versiones que ya no están en el catálogo. (Después de cargar: el motor tiene que estar listo.)
            var bankUrls = new List<string>();
            foreach (var bank in catalog.banks)
            {
                string file = Backend.BankFileFor(bank);
                if (!string.IsNullOrEmpty(file)) bankUrls.Add(FileCache.Combine(catalogBaseUrl, file));
            }
            Backend.PruneBankCache(bankUrls);
            IsReady = true;
            Ready?.Invoke();
        }

        /// <summary>Borra del caché local los archivos que ya no figuran en el catálogo (versiones viejas).</summary>
        public void PruneCache()
        {
            if (Catalog == null) return;
            var keep = new List<string>();
            foreach (var b in Catalog.banks)
            {
                if (!string.IsNullOrEmpty(b.sf2)) keep.Add(FileCache.Combine(catalogBaseUrl, b.sf2));
                if (!string.IsNullOrEmpty(b.sf3)) keep.Add(FileCache.Combine(catalogBaseUrl, b.sf3));
            }
            foreach (var i in Catalog.items)
                if (!string.IsNullOrEmpty(i.midi)) keep.Add(FileCache.Combine(catalogBaseUrl, i.midi));
            int removed = FileCache.Prune(keep);
            if (removed > 0) Debug.Log($"[MidiMusic] Caché: {removed} archivo(s) viejo(s) borrado(s).");
        }

        // ------------------------------------------------------------ preparación

        public bool IsPrepared(string cueId)
        {
            var item = Catalog?.GetItem(cueId);
            return item != null && midiCache.ContainsKey(cueId) && Backend.IsBankLoaded(item.bank);
        }

        /// <summary>Descarga y carga el MIDI y el paquete de sonidos de una pieza.</summary>
        public IEnumerator Prepare(string cueId, Action<string> onError = null)
        {
            while (!IsReady && CatalogError == null) yield return null;
            var item = Catalog?.GetItem(cueId);
            if (item == null)
            {
                onError?.Invoke(CatalogError ?? $"La pieza '{cueId}' no está en el catálogo.");
                yield break;
            }

            string error = null;
            if (!midiCache.ContainsKey(cueId))
            {
                byte[] bytes = null;
                yield return FileCache.Load(FileCache.Combine(catalogBaseUrl, item.midi), null, b => bytes = b, e => error = e);
                if (error == null && !midiCache.ContainsKey(cueId))
                {
                    try { midiCache[cueId] = new PreparedMidi(bytes); }
                    catch (Exception e) { error = $"MIDI inválido en '{cueId}': {e.Message}"; }
                }
            }
            if (error == null)
                yield return EnsureBank(item.bank, e => error = e);
            if (error != null)
                onError?.Invoke(error);
        }

        /// <summary>Prepara varias piezas (por ejemplo, todas las de una historia antes de reproducirla).</summary>
        public IEnumerator PrepareAll(IEnumerable<string> cueIds, Action<string, string> onError = null)
        {
            foreach (var id in cueIds)
                yield return Prepare(id, e => onError?.Invoke(id, e));
        }

        IEnumerator EnsureBank(string bankId, Action<string> onError)
        {
            if (Backend.IsBankLoaded(bankId))
            {
                loadedBanks.Add(bankId);
                while (qualityRunning) yield return null; // que la frecuencia de síntesis quede decidida antes de sonar
                yield break;
            }
            var bank = Catalog?.GetBank(bankId);
            if (bank == null)
            {
                onError?.Invoke($"El paquete '{bankId}' no está en el catálogo.");
                yield break;
            }
            string file = Backend.BankFileFor(bank);
            string sha = file == bank.sf2 ? bank.sha256 : null;
            string error = null;
            yield return Backend.LoadBank(bankId, FileCache.Combine(catalogBaseUrl, file), sha, e => error = e);
            if (error != null) { onError?.Invoke(error); yield break; }
            loadedBanks.Add(bankId);

            // Calidad automática: se mide con el primer paquete cargado, antes de que suene nada.
            if (NeedsQualityCheck)
                yield return MeasureQuality(bankId, reconfigure: false);
            while (qualityRunning) yield return null;
        }

        // ------------------------------------------------------------ calidad automática

        public struct QualityCheckResult
        {
            /// <summary>Hay un resultado (medido ahora o guardado de una sesión anterior).</summary>
            public bool done;
            /// <summary>Fracción del tiempo real que tomó la medición a frecuencia completa.</summary>
            public float load;
            public int sampleRateDivisor;
            public bool fromSavedResult;
        }

        /// <summary>Resultado de la calidad automática (solo nativo).</summary>
        public QualityCheckResult QualityCheck { get; private set; }

        const string QualityPrefsKey = "Yaguar.MidiMusic.QualityCheck";
        bool qualityRunning;

        bool NeedsQualityCheck => settings.autoQuality && Backend is MeltySynthBackend && !QualityCheck.done && !qualityRunning;

        void LoadSavedQuality()
        {
            if (!settings.autoQuality || !(Backend is MeltySynthBackend)) return;
            // Formato: versión;divisor;carga. Si cambia la medición (Version), se vuelve a medir.
            // La decisión se recalcula con el umbral vigente: ajustar el umbral no obliga a medir de nuevo.
            var parts = PlayerPrefs.GetString(QualityPrefsKey, "").Split(';');
            if (parts.Length != 3 || parts[0] != QualityBenchmark.Version.ToString()) return;
            if (!int.TryParse(parts[1], out int divisor) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float load))
                return;
            settings.sampleRateDivisor = load > settings.autoQualityThreshold ? 2 : 1;
            QualityCheck = new QualityCheckResult { done = true, load = load, sampleRateDivisor = settings.sampleRateDivisor, fromSavedResult = true };
        }

        IEnumerator MeasureQuality(string bankId, bool reconfigure)
        {
            var soundFont = (Backend as MeltySynthBackend)?.GetSoundFont(bankId);
            if (soundFont == null) yield break;
            qualityRunning = true;
            int rate = AudioSettings.outputSampleRate;
            int polyphony = settings.maxPolyphony;
            bool effects = settings.enableReverbAndChorus;
            var task = System.Threading.Tasks.Task.Run(() => QualityBenchmark.Measure(soundFont, rate, polyphony, effects));
            while (!task.IsCompleted) yield return null;
            qualityRunning = false;
            if (task.IsFaulted)
            {
                Debug.LogWarning("[MidiMusic] No se pudo medir la calidad: " + task.Exception?.GetBaseException().Message);
                yield break;
            }

            float load = task.Result;
            int divisor = load > settings.autoQualityThreshold ? 2 : 1;
            settings.sampleRateDivisor = divisor;
            QualityCheck = new QualityCheckResult { done = true, load = load, sampleRateDivisor = divisor };
            PlayerPrefs.SetString(QualityPrefsKey, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1};{2}", QualityBenchmark.Version, divisor, load));
            PlayerPrefs.Save();
            Debug.Log($"[MidiMusic] Calidad automática: medición {load:P1} del tiempo real (umbral {settings.autoQualityThreshold:P0}) -> síntesis a {(divisor == 2 ? "media frecuencia" : "frecuencia completa")}.");
            if (reconfigure) Backend.Reconfigure(settings);
        }

        /// <summary>
        /// Borra el resultado guardado y vuelve a medir con un paquete ya cargado. Aplica el
        /// resultado al instante (corta lo que esté sonando).
        /// </summary>
        public IEnumerator RerunQualityCheck()
        {
            PlayerPrefs.DeleteKey(QualityPrefsKey);
            QualityCheck = default;
            string bankId = null;
            foreach (var id in loadedBanks) { bankId = id; break; }
            if (bankId == null || qualityRunning) yield break;
            yield return MeasureQuality(bankId, reconfigure: true);
        }

        /// <summary>Libera de memoria los paquetes que no usa ningún slot (salvo los de preload).</summary>
        public void UnloadUnusedBanks()
        {
            var used = new HashSet<string>(slotBank);
            if (Catalog != null)
                foreach (var b in Catalog.banks) if (b.preload) used.Add(b.id);
            foreach (var id in new List<string>(loadedBanks))
            {
                if (used.Contains(id)) continue;
                Backend.UnloadBank(id);
                loadedBanks.Remove(id);
            }
        }

        // ------------------------------------------------------------ reproducción

        /// <summary>Reproduce una pieza del catálogo con sus valores por defecto (loop según su tipo).</summary>
        public void Play(int slot, string cueId, float volume = 1f)
        {
            var item = Catalog?.GetItem(cueId);
            Play(slot, new MidiCue(cueId, loop: item == null || item.IsLoop, volume));
        }

        /// <summary>Reproduce una pieza con los parámetros guardados (historia, juego).</summary>
        public void Play(int slot, MidiCue cue)
        {
            if (!ValidSlot(slot) || cue == null) return;
            int token = ++requestId[slot];
            if (IsPrepared(cue.cueId))
                PlayPrepared(slot, cue);
            else
                StartCoroutine(PlayWhenPrepared(slot, cue.Clone(), token));
        }

        /// <summary>Reproduce un MidiAsset importado en el proyecto, con un paquete del catálogo.</summary>
        public void Play(int slot, MidiAsset midi, string bankId, MidiCue parameters = null)
        {
            if (!ValidSlot(slot) || midi == null) return;
            string key = "asset:" + midi.name + ":" + midi.GetInstanceID();
            if (!midiCache.ContainsKey(key)) midiCache[key] = new PreparedMidi(midi.Data);
            var cue = parameters != null ? parameters.Clone() : new MidiCue();
            cue.cueId = key;
            int token = ++requestId[slot];
            StartCoroutine(PlayAssetRoutine(slot, cue, bankId, token));
        }

        IEnumerator PlayAssetRoutine(int slot, MidiCue cue, string bankId, int token)
        {
            string error = null;
            yield return EnsureBank(bankId, e => error = e);
            if (requestId[slot] != token) yield break;
            if (error != null) { Fail(slot, cue.cueId, error); yield break; }
            StartOnBackend(slot, cue, bankId, midiCache[cue.cueId]);
        }

        IEnumerator PlayWhenPrepared(int slot, MidiCue cue, int token)
        {
            string error = null;
            yield return Prepare(cue.cueId, e => error = e);
            if (requestId[slot] != token) yield break; // otro Play o Stop en este slot lo reemplazó
            if (error != null) { Fail(slot, cue.cueId, error); yield break; }
            PlayPrepared(slot, cue);
        }

        void PlayPrepared(int slot, MidiCue cue)
        {
            var item = Catalog.GetItem(cue.cueId);
            StartOnBackend(slot, cue.Clone(), item.bank, midiCache[cue.cueId]);
        }

        void StartOnBackend(int slot, MidiCue cue, string bankId, PreparedMidi midi)
        {
            slotBank[slot] = bankId;
            current[slot] = cue;
            Backend.Play(slot, bankId, midi, PlayParams.From(cue));
            CueStarted?.Invoke(slot, cue);
        }

        void Fail(int slot, string cueId, string error)
        {
            Debug.LogError($"[MidiMusic] Slot {slot}, '{cueId}': {error}");
            CueFailed?.Invoke(slot, cueId, error);
        }

        public void Stop(int slot, float fadeOutSeconds = 0f)
        {
            if (!ValidSlot(slot)) return;
            requestId[slot]++; // cancela un Play pendiente
            Backend.Stop(slot, fadeOutSeconds);
            if (fadeOutSeconds <= 0) current[slot] = null;
        }

        public void StopAll(float fadeOutSeconds = 0f)
        {
            for (int i = 0; i < current.Length; i++) Stop(i, fadeOutSeconds);
        }

        public void Pause(int slot) { if (ValidSlot(slot)) Backend.Pause(slot); }
        public void Resume(int slot) { if (ValidSlot(slot)) Backend.Resume(slot); }
        public void PauseAll() { for (int i = 0; i < current.Length; i++) Pause(i); }
        public void ResumeAll() { for (int i = 0; i < current.Length; i++) Resume(i); }

        /// <summary>Salta a una posición (segundos) de la pieza actual. En loop, se ajusta dentro del loop.</summary>
        public void Seek(int slot, double seconds) { if (ValidSlot(slot)) Backend.Seek(slot, seconds); }

        public void SetVolume(int slot, float volume, float fadeSeconds = 0f)
        {
            if (!ValidSlot(slot)) return;
            if (current[slot] != null) current[slot].volume = volume;
            Backend.SetVolume(slot, volume, fadeSeconds);
        }

        public void SetSpeed(int slot, float speed)
        {
            if (!ValidSlot(slot)) return;
            if (current[slot] != null) current[slot].speed = speed;
            Backend.SetSpeed(slot, speed);
        }

        public void SetTranspose(int slot, int semitones)
        {
            if (!ValidSlot(slot)) return;
            if (current[slot] != null) current[slot].transpose = semitones;
            Backend.SetTranspose(slot, semitones);
        }

        public void SetTrackMuted(int slot, int track, bool muted)
        {
            if (!ValidSlot(slot)) return;
            var cue = current[slot];
            if (cue != null)
            {
                cue.mutedTracks.Remove(track);
                if (muted) cue.mutedTracks.Add(track);
            }
            Backend.SetTrackMuted(slot, track, muted);
        }

        public void SetMasterVolume(float volume) => Backend.SetMasterVolume(volume);

        /// <summary>Aplica cambios hechos en Settings (polifonía, efectos, divisor). Corta lo que esté sonando.</summary>
        public void ApplySettings() => Backend.Reconfigure(settings);

        // ------------------------------------------------------------ consultas

        public double GetPosition(int slot) => ValidSlot(slot) ? Backend.GetPosition(slot) : 0;
        public bool IsPlaying(int slot) => ValidSlot(slot) && Backend.IsPlaying(slot);
        public bool IsPaused(int slot) => ValidSlot(slot) && Backend.IsPaused(slot);

        /// <summary>La pieza que suena en el slot con sus parámetros actuales (para guardar en una historia).</summary>
        public MidiCue GetCurrentCue(int slot) => ValidSlot(slot) ? current[slot]?.Clone() : null;

        /// <summary>Secuencia parseada de una pieza ya preparada: duración, pistas, tempo, loop.</summary>
        public MidiSequence GetSequence(string cueId) => midiCache.TryGetValue(cueId, out var m) ? m.sequence : null;

        bool ValidSlot(int slot) => Backend != null && slot >= 0 && slot < current.Length;

        void OnSlotEnded(int slot)
        {
            if (!ValidSlot(slot)) return;
            var cue = current[slot];
            current[slot] = null;
            if (cue != null) CueEnded?.Invoke(slot, cue);
        }
    }
}
