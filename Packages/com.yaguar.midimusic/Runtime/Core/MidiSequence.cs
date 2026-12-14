using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>Evento de canal MIDI con su tiempo ya resuelto en segundos.</summary>
    public struct MidiEvent
    {
        public double time;   // segundos desde el inicio
        public long tick;
        public short track;   // pista del archivo (para silenciar pistas)
        public byte status;   // 0x80..0xEF (comando | canal)
        public byte data1;
        public byte data2;

        public int Command => status & 0xF0;
        public int Channel => status & 0x0F;
        public bool IsNoteOn => Command == 0x90 && data2 > 0;
        public bool IsNoteOff => Command == 0x80 || (Command == 0x90 && data2 == 0);
        public bool IsNote => Command == 0x80 || Command == 0x90;
    }

    public struct TempoChange
    {
        public long tick;
        public double time;
        public double bpm;
    }

    /// <summary>
    /// Archivo MIDI estándar (SMF formato 0 o 1) parseado a una lista de eventos ordenada por tiempo.
    /// A diferencia del MidiFile de MeltySynth, conserva la pista de cada evento, los nombres de
    /// pista, el mapa de tempo y los marcadores de loop ("loopStart" / "loopEnd").
    /// </summary>
    public sealed class MidiSequence
    {
        public MidiEvent[] Events { get; private set; }
        public TempoChange[] Tempos { get; private set; }
        public string[] TrackNames { get; private set; }
        public int TrackCount => TrackNames.Length;

        /// <summary>Duración en segundos (hasta el último End of Track).</summary>
        public double Length { get; private set; }
        public double LoopStart { get; private set; }
        public double LoopEnd { get; private set; }

        /// <summary>Índice del primer evento con time &gt;= LoopStart.</summary>
        public int LoopStartIndex { get; private set; }

        /// <summary>El archivo trae marcadores de loop válidos (si no, el loop es el archivo entero).</summary>
        public bool HasLoopMarkers { get; private set; }
        public long LengthTick { get; private set; }
        public long LoopStartTick { get; private set; }
        public long LoopEndTick { get; private set; }

        public int TicksPerQuarter { get; private set; }
        public int TimeSignatureNumerator { get; private set; } = 4;
        public int TimeSignatureDenominator { get; private set; } = 4;

        public double InitialBpm => Tempos.Length > 0 && Tempos[0].tick == 0 ? Tempos[0].bpm : 120.0;

        /// <summary>Duración de un compás en segundos según el tempo inicial (para cuantizar entradas).</summary>
        public double BarSeconds => 60.0 / InitialBpm * 4.0 * TimeSignatureNumerator / TimeSignatureDenominator;

        public static MidiSequence Parse(byte[] data)
        {
            var seq = new MidiSequence();
            seq.Load(data);
            return seq;
        }

        struct RawEvent
        {
            public long tick;
            public int order;     // para un orden estable
            public int priority;  // 0 note-off, 1 otros, 2 note-on: en el mismo tick se apaga antes de prender
            public short track;
            public byte status, data1, data2;
            public int tempoMicros; // > 0 si es cambio de tempo
            public string marker;   // != null si es marcador
        }

        void Load(byte[] data)
        {
            var r = new Reader(data);
            if (r.ReadAscii(4) != "MThd")
                throw new InvalidDataException("No es un archivo MIDI (falta MThd).");
            int headerLength = r.ReadInt32BE();
            int format = r.ReadInt16BE();
            int trackCount = r.ReadInt16BE();
            short division = (short)r.ReadInt16BE();
            r.Skip(headerLength - 6);

            if (format > 1)
                throw new NotSupportedException("Formato MIDI 2 no soportado.");

            bool smpte = division < 0;
            double secondsPerTickSmpte = 0;
            if (smpte)
            {
                int fps = -(division >> 8);
                int ticksPerFrame = division & 0xFF;
                secondsPerTickSmpte = 1.0 / (fps * ticksPerFrame);
                TicksPerQuarter = 480;
            }
            else
            {
                TicksPerQuarter = division;
            }

            var raw = new List<RawEvent>(4096);
            var names = new string[trackCount];
            long endTick = 0;
            int order = 0;

            for (int t = 0; t < trackCount; t++)
            {
                // Saltear chunks desconocidos hasta encontrar MTrk.
                string chunk;
                int chunkLength;
                while (true)
                {
                    chunk = r.ReadAscii(4);
                    chunkLength = r.ReadInt32BE();
                    if (chunk == "MTrk") break;
                    r.Skip(chunkLength);
                }

                int end = r.Position + chunkLength;
                long tick = 0;
                byte runningStatus = 0;
                while (r.Position < end)
                {
                    tick += r.ReadVarLen();
                    byte b = r.PeekByte();
                    byte status;
                    if (b >= 0x80) { status = b; r.Skip(1); }
                    else
                    {
                        if (runningStatus == 0) throw new InvalidDataException("Running status inválido.");
                        status = runningStatus;
                    }

                    if (status == 0xFF)
                    {
                        byte type = r.ReadByte();
                        int len = (int)r.ReadVarLen();
                        int metaStart = r.Position;
                        switch (type)
                        {
                            case 0x03: // nombre de pista
                                if (names[t] == null) names[t] = r.ReadText(len);
                                break;
                            case 0x06: // marcador
                                raw.Add(new RawEvent { tick = tick, order = order++, priority = 1, track = (short)t, marker = r.ReadText(len) });
                                break;
                            case 0x51: // tempo
                                int us = (r.ReadByte() << 16) | (r.ReadByte() << 8) | r.ReadByte();
                                raw.Add(new RawEvent { tick = tick, order = order++, priority = 0, track = (short)t, tempoMicros = us });
                                break;
                            case 0x58: // compás
                                if (tick == 0)
                                {
                                    TimeSignatureNumerator = r.ReadByte();
                                    TimeSignatureDenominator = 1 << r.ReadByte();
                                }
                                break;
                            case 0x2F: // fin de pista
                                if (tick > endTick) endTick = tick;
                                break;
                        }
                        r.Position = metaStart + len;
                        // Los meta eventos no cambian el running status en la práctica; se mantiene.
                    }
                    else if (status == 0xF0 || status == 0xF7)
                    {
                        int len = (int)r.ReadVarLen();
                        r.Skip(len); // SysEx: se ignora
                        runningStatus = 0;
                    }
                    else
                    {
                        runningStatus = status;
                        int cmd = status & 0xF0;
                        byte d1 = r.ReadByte();
                        byte d2 = (cmd == 0xC0 || cmd == 0xD0) ? (byte)0 : r.ReadByte();
                        int priority = 1;
                        if (cmd == 0x80 || (cmd == 0x90 && d2 == 0)) priority = 0;
                        else if (cmd == 0x90) priority = 2;
                        raw.Add(new RawEvent { tick = tick, order = order++, priority = priority, track = (short)t, status = status, data1 = d1, data2 = d2 });
                    }
                    if (tick > endTick) endTick = tick;
                }
                r.Position = end;
            }

            raw.Sort((a, b) =>
            {
                int c = a.tick.CompareTo(b.tick);
                if (c != 0) return c;
                c = a.priority.CompareTo(b.priority);
                return c != 0 ? c : a.order.CompareTo(b.order);
            });

            // Resolver tiempos con el mapa de tempo.
            var events = new List<MidiEvent>(raw.Count);
            var tempos = new List<TempoChange>();
            double secondsPerTick = smpte ? secondsPerTickSmpte : 0.5 / TicksPerQuarter; // 120 bpm por defecto
            long lastTick = 0;
            double time = 0;
            double? loopStart = null, loopEnd = null;
            long loopStartTick = 0, loopEndTick = 0;

            foreach (var e in raw)
            {
                time += (e.tick - lastTick) * secondsPerTick;
                lastTick = e.tick;
                if (e.tempoMicros > 0)
                {
                    if (!smpte) secondsPerTick = e.tempoMicros / 1e6 / TicksPerQuarter;
                    tempos.Add(new TempoChange { tick = e.tick, time = time, bpm = 60e6 / e.tempoMicros });
                }
                else if (e.marker != null)
                {
                    string m = e.marker.Trim().ToLowerInvariant().Replace("_", "").Replace(" ", "");
                    if (m == "loopstart") { loopStart = time; loopStartTick = e.tick; }
                    else if (m == "loopend") { loopEnd = time; loopEndTick = e.tick; }
                }
                else
                {
                    events.Add(new MidiEvent { time = time, tick = e.tick, track = e.track, status = e.status, data1 = e.data1, data2 = e.data2 });
                }
            }

            Length = time + (endTick - lastTick) * secondsPerTick;
            Events = events.ToArray();
            Tempos = tempos.ToArray();
            for (int i = 0; i < names.Length; i++) names[i] ??= "";
            TrackNames = names;

            LengthTick = endTick;
            LoopStart = loopStart ?? 0;
            LoopStartTick = loopStart.HasValue ? loopStartTick : 0;
            LoopEnd = loopEnd ?? Length;
            LoopEndTick = loopEnd.HasValue ? loopEndTick : endTick;
            HasLoopMarkers = loopStart.HasValue || loopEnd.HasValue;
            if (LoopEnd <= LoopStart)
            {
                LoopStart = 0; LoopEnd = Length;
                LoopStartTick = 0; LoopEndTick = endTick;
                HasLoopMarkers = false;
            }
            LoopStartIndex = FindIndex(LoopStart);
        }

        /// <summary>Índice del primer evento con time &gt;= t (búsqueda binaria).</summary>
        public int FindIndex(double t)
        {
            int lo = 0, hi = Events.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (Events[mid].time < t) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        sealed class Reader
        {
            readonly byte[] data;
            public int Position;

            public Reader(byte[] data) { this.data = data; }

            void Need(int n)
            {
                if (Position + n > data.Length) throw new EndOfStreamException("Archivo MIDI truncado.");
            }

            public byte ReadByte() { Need(1); return data[Position++]; }
            public byte PeekByte() { Need(1); return data[Position]; }
            public void Skip(int n) { Need(n); Position += n; }
            public int ReadInt16BE() { Need(2); int v = (data[Position] << 8) | data[Position + 1]; Position += 2; return v; }
            public int ReadInt32BE() { Need(4); int v = (data[Position] << 24) | (data[Position + 1] << 16) | (data[Position + 2] << 8) | data[Position + 3]; Position += 4; return v; }

            public long ReadVarLen()
            {
                long v = 0;
                for (int i = 0; i < 4; i++)
                {
                    byte b = ReadByte();
                    v = (v << 7) | (uint)(b & 0x7F);
                    if ((b & 0x80) == 0) return v;
                }
                throw new InvalidDataException("Número de longitud variable inválido.");
            }

            public string ReadAscii(int n) { Need(n); var s = Encoding.ASCII.GetString(data, Position, n); Position += n; return s; }
            public string ReadText(int n) { Need(n); var s = Encoding.UTF8.GetString(data, Position, n); Position += n; return s; }
        }
    }
}
