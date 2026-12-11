using UnityEngine;

namespace Yaguar.MidiMusic
{
    /// <summary>
    /// Archivo .mid importado. Lo crea el importador del editor (MidiAssetImporter).
    /// </summary>
    public class MidiAsset : ScriptableObject
    {
        [SerializeField, HideInInspector] byte[] data;
        [SerializeField] float lengthSeconds;
        [SerializeField] int trackCount;

        public byte[] Data => data;
        public float LengthSeconds => lengthSeconds;
        public int TrackCount => trackCount;

        public void SetData(byte[] bytes, float length, int tracks)
        {
            data = bytes;
            lengthSeconds = length;
            trackCount = tracks;
        }
    }
}
