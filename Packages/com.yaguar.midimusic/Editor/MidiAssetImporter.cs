using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Yaguar.MidiMusic.Editor
{
    /// <summary>Importa archivos .mid / .midi como MidiAsset.</summary>
    [ScriptedImporter(1, new[] { "mid", "midi" })]
    public class MidiAssetImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] bytes = File.ReadAllBytes(ctx.assetPath);
            float length = 0f;
            int tracks = 0;
            try
            {
                var midi = new MeltySynth.MidiFile(new MemoryStream(bytes));
                length = (float)midi.Length.TotalSeconds;
                if (bytes.Length >= 12)
                    tracks = (bytes[10] << 8) | bytes[11]; // cabecera MThd: cantidad de pistas
            }
            catch (System.Exception e)
            {
                ctx.LogImportError($"MIDI inválido ({ctx.assetPath}): {e.Message}");
            }

            var asset = ScriptableObject.CreateInstance<MidiAsset>();
            asset.SetData(bytes, length, tracks);
            ctx.AddObjectToAsset("midi", asset);
            ctx.SetMainObject(asset);
        }
    }
}
