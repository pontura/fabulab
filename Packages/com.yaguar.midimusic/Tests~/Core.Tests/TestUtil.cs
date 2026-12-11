using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MeltySynth;

namespace Yaguar.MidiMusic.Core.Tests
{
    static class Paths
    {
        public static string RepoRoot
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets")))
                    dir = dir.Parent;
                if (dir == null) throw new DirectoryNotFoundException("No se encontró la raíz del proyecto Unity.");
                return dir.FullName;
            }
        }

        public static string SoundFont => Path.Combine(RepoRoot, "Assets", "StreamingAssets", "MidiMusic", "GeneralUser-GS.sf2");

        public static string MidiFolder
        {
            get
            {
                foreach (var candidate in new[] { "Assets/StreamingAssets/MidiMusic/midi", "Assets/MidiMusicSpike/Midi" })
                {
                    var p = Path.Combine(RepoRoot, candidate);
                    if (Directory.Exists(p) && Directory.GetFiles(p, "*.mid").Length > 0) return p;
                }
                throw new DirectoryNotFoundException("No se encontraron los MIDI de prueba.");
            }
        }

        public static string Midi(string name) => Path.Combine(MidiFolder, name);
    }

    /// <summary>SoundFont compartida por todas las pruebas (se carga una vez).</summary>
    public sealed class SoundFontFixture
    {
        public SoundFont SoundFont { get; } = new SoundFont(Paths.SoundFont);

        public Synthesizer NewSynth(int sampleRate = 48000) =>
            new Synthesizer(SoundFont, new SynthesizerSettings(sampleRate) { MaximumPolyphony = 64 });
    }

    /// <summary>Arma archivos MIDI chicos para pruebas puntuales.</summary>
    sealed class MidiBuilder
    {
        public const int Ppq = 480;
        readonly List<List<(long tick, byte[] data, int order)>> tracks = new();
        int order;

        public MidiBuilder Track(Action<TrackWriter> fill)
        {
            var list = new List<(long, byte[], int)>();
            fill(new TrackWriter(list, () => order++));
            tracks.Add(list);
            return this;
        }

        public byte[] Build(long endTick)
        {
            var ms = new MemoryStream();
            void W(params byte[] b) => ms.Write(b, 0, b.Length);
            void U32(int v) => W((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
            W(Encoding.ASCII.GetBytes("MThd"));
            U32(6);
            W(0, 1, 0, (byte)tracks.Count, (byte)(Ppq >> 8), unchecked((byte)Ppq));
            foreach (var t in tracks)
            {
                var body = new List<byte>();
                long last = 0;
                foreach (var e in t.OrderBy(e => e.tick).ThenBy(e => e.order))
                {
                    body.AddRange(VarLen(e.tick - last));
                    body.AddRange(e.data);
                    last = e.tick;
                }
                body.AddRange(VarLen(Math.Max(0, endTick - last)));
                body.AddRange(new byte[] { 0xFF, 0x2F, 0x00 });
                W(Encoding.ASCII.GetBytes("MTrk"));
                U32(body.Count);
                W(body.ToArray());
            }
            return ms.ToArray();
        }

        static IEnumerable<byte> VarLen(long v)
        {
            var bytes = new List<byte> { (byte)(v & 0x7F) };
            while ((v >>= 7) > 0) bytes.Insert(0, (byte)((v & 0x7F) | 0x80));
            return bytes;
        }

        public sealed class TrackWriter
        {
            readonly List<(long, byte[], int)> list;
            readonly Func<int> nextOrder;

            public TrackWriter(List<(long, byte[], int)> list, Func<int> nextOrder)
            {
                this.list = list;
                this.nextOrder = nextOrder;
            }

            public TrackWriter Raw(long tick, params byte[] data) { list.Add((tick, data, nextOrder())); return this; }

            public TrackWriter Tempo(long tick, double bpm)
            {
                int us = (int)Math.Round(60000000 / bpm);
                return Raw(tick, 0xFF, 0x51, 3, (byte)(us >> 16), (byte)(us >> 8), (byte)us);
            }

            public TrackWriter Marker(long tick, string text)
            {
                var b = Encoding.ASCII.GetBytes(text);
                return Raw(tick, new byte[] { 0xFF, 0x06, (byte)b.Length }.Concat(b).ToArray());
            }

            public TrackWriter Name(string text)
            {
                var b = Encoding.ASCII.GetBytes(text);
                return Raw(0, new byte[] { 0xFF, 0x03, (byte)b.Length }.Concat(b).ToArray());
            }

            public TrackWriter Program(long tick, int ch, int program) => Raw(tick, (byte)(0xC0 | ch), (byte)program);
            public TrackWriter CC(long tick, int ch, int cc, int value) => Raw(tick, (byte)(0xB0 | ch), (byte)cc, (byte)value);

            public TrackWriter Note(long tick, int ch, int key, long duration, int velocity = 100)
            {
                Raw(tick, (byte)(0x90 | ch), (byte)key, (byte)velocity);
                return Raw(tick + duration, (byte)(0x80 | ch), (byte)key, 0);
            }
        }
    }

    static class Audio
    {
        /// <summary>Renderiza 'seconds' en bloques de 'block' muestras (como lo haría OnAudioFilterRead).</summary>
        public delegate void RenderFn(Span<float> left, Span<float> right);

        public static (float[] left, float[] right) Render(RenderFn render, double seconds, int sampleRate = 48000, int block = 1024)
        {
            int frames = (int)(seconds * sampleRate);
            var l = new float[frames];
            var r = new float[frames];
            for (int i = 0; i < frames; i += block)
            {
                int n = Math.Min(block, frames - i);
                render(l.AsSpan(i, n), r.AsSpan(i, n));
            }
            return (l, r);
        }

        public static double Rms(float[] x, int start = 0, int count = -1)
        {
            if (count < 0) count = x.Length - start;
            double sum = 0;
            for (int i = start; i < start + count; i++) sum += x[i] * x[i];
            return Math.Sqrt(sum / Math.Max(1, count));
        }
    }
}
