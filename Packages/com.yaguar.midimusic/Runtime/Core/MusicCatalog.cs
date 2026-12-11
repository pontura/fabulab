using System;
using System.Collections.Generic;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>
    /// Catálogo de música: paquetes de SoundFonts y piezas MIDI. Se lee de un JSON (local o remoto).
    /// Las rutas de archivos son relativas a la ubicación del catálogo y deben estar versionadas
    /// (ej. "banks/fx.v3.sf2"): un cambio de contenido es un archivo nuevo, así el caché nunca
    /// devuelve una versión vieja.
    /// </summary>
    [Serializable]
    public class MusicCatalog
    {
        public int version = 1;
        public List<SoundBankInfo> banks = new List<SoundBankInfo>();
        public List<MusicItem> items = new List<MusicItem>();

        [NonSerialized] Dictionary<string, SoundBankInfo> bankIndex;
        [NonSerialized] Dictionary<string, MusicItem> itemIndex;

        public SoundBankInfo GetBank(string id)
        {
            if (bankIndex == null) BuildIndex();
            return id != null && bankIndex.TryGetValue(id, out var b) ? b : null;
        }

        public MusicItem GetItem(string id)
        {
            if (itemIndex == null) BuildIndex();
            return id != null && itemIndex.TryGetValue(id, out var i) ? i : null;
        }

        void BuildIndex()
        {
            bankIndex = new Dictionary<string, SoundBankInfo>();
            foreach (var b in banks) if (b?.id != null) bankIndex[b.id] = b;
            itemIndex = new Dictionary<string, MusicItem>();
            foreach (var i in items) if (i?.id != null) itemIndex[i.id] = i;
        }

        /// <summary>Errores de consistencia (IDs repetidos, paquetes inexistentes, archivos faltantes).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var bankIds = new HashSet<string>();
            foreach (var b in banks)
            {
                if (string.IsNullOrEmpty(b.id)) errors.Add("Paquete sin id.");
                else if (!bankIds.Add(b.id)) errors.Add($"Paquete repetido: {b.id}");
                if (string.IsNullOrEmpty(b.sf2) && string.IsNullOrEmpty(b.sf3)) errors.Add($"Paquete {b.id} sin archivo sf2/sf3.");
            }
            var itemIds = new HashSet<string>();
            foreach (var i in items)
            {
                if (string.IsNullOrEmpty(i.id)) errors.Add("Pieza sin id.");
                else if (!itemIds.Add(i.id)) errors.Add($"Pieza repetida: {i.id}");
                if (string.IsNullOrEmpty(i.midi)) errors.Add($"Pieza {i.id} sin archivo midi.");
                if (!bankIds.Contains(i.bank)) errors.Add($"Pieza {i.id}: paquete '{i.bank}' no existe.");
            }
            return errors;
        }
    }

    [Serializable]
    public class SoundBankInfo
    {
        public string id;
        /// <summary>Archivo SF2 (lo usa el backend nativo).</summary>
        public string sf2;
        /// <summary>Archivo SF3 opcional (más chico; lo usa el backend web si existe).</summary>
        public string sf3;
        public long bytes;
        /// <summary>SHA-256 en hexadecimal del archivo sf2 (opcional): si está, se verifica al descargar.</summary>
        public string sha256;
        /// <summary>Si es true, se carga al iniciar y no se descarga de memoria.</summary>
        public bool preload;
    }

    public static class MusicItemTypes
    {
        public const string Loop = "loop";
        public const string Fx = "fx";
        public const string Stinger = "stinger";
    }

    [Serializable]
    public class MusicItem
    {
        public string id;
        /// <summary>loop, fx o stinger (ver MusicItemTypes).</summary>
        public string type = MusicItemTypes.Loop;
        public string bank;
        public string midi;
        public string title;
        public string mood;
        public List<string> tags = new List<string>();
        public float bpm;
        public int bars;
        public string icon;

        public bool IsLoop => type == MusicItemTypes.Loop;
    }
}
