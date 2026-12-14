using System;
using System.Collections.Generic;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>Utilidades sobre los bytes de un archivo MIDI estándar.</summary>
    public static class MidiFileUtil
    {
        /// <summary>
        /// Devuelve una copia del archivo con una pista extra que contiene los marcadores "loopStart" y
        /// "loopEnd" en los ticks indicados (y su fin de pista en endTick). Un archivo formato 0 pasa a
        /// formato 1. Sirve para que otro reproductor (SpessaSynth en web) use exactamente los mismos
        /// puntos de loop que el secuenciador propio.
        /// </summary>
        public static byte[] WithLoopMarkers(byte[] data, long loopStartTick, long loopEndTick, long endTick)
        {
            if (data == null || data.Length < 14 || data[0] != 'M' || data[1] != 'T' || data[2] != 'h' || data[3] != 'd')
                throw new ArgumentException("No es un archivo MIDI (falta MThd).", nameof(data));
            if (loopStartTick < 0 || loopEndTick < loopStartTick || endTick < loopEndTick)
                throw new ArgumentException("Puntos de loop inválidos.");

            var track = new List<byte>(32);
            WriteVarLen(track, loopStartTick);
            WriteMarker(track, "loopStart");
            WriteVarLen(track, loopEndTick - loopStartTick);
            WriteMarker(track, "loopEnd");
            WriteVarLen(track, endTick - loopEndTick);
            track.Add(0xFF); track.Add(0x2F); track.Add(0x00);

            var result = new byte[data.Length + 8 + track.Count];
            Buffer.BlockCopy(data, 0, result, 0, data.Length);

            int format = (data[8] << 8) | data[9];
            int tracks = (data[10] << 8) | data[11];
            if (format == 0) { result[8] = 0; result[9] = 1; }
            tracks++;
            result[10] = (byte)(tracks >> 8);
            result[11] = (byte)tracks;

            int p = data.Length;
            result[p++] = (byte)'M'; result[p++] = (byte)'T'; result[p++] = (byte)'r'; result[p++] = (byte)'k';
            int n = track.Count;
            result[p++] = (byte)(n >> 24); result[p++] = (byte)(n >> 16); result[p++] = (byte)(n >> 8); result[p++] = (byte)n;
            track.CopyTo(result, p);
            return result;
        }

        static void WriteMarker(List<byte> track, string text)
        {
            track.Add(0xFF);
            track.Add(0x06);
            WriteVarLen(track, text.Length);
            foreach (char c in text) track.Add((byte)c);
        }

        static void WriteVarLen(List<byte> b, long value)
        {
            var tmp = new Stack<byte>();
            tmp.Push((byte)(value & 0x7F));
            while ((value >>= 7) > 0) tmp.Push((byte)((value & 0x7F) | 0x80));
            while (tmp.Count > 0) b.Add(tmp.Pop());
        }

        /// <summary>Por pista, máscara de canales (bit c = canal c) en los que la pista toca notas.</summary>
        public static int[] ChannelsByTrack(MidiSequence sequence)
        {
            var masks = new int[sequence.TrackCount];
            foreach (var e in sequence.Events)
                if (e.IsNoteOn && e.track < masks.Length)
                    masks[e.track] |= 1 << e.Channel;
            return masks;
        }
    }
}
