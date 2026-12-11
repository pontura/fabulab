using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Yaguar.MidiMusic.Core.Tests
{
    public class MidiSequenceTests
    {
        [Theory]
        [InlineData("loop_aventura.mid", 8.0)]
        [InlineData("loop_misterio.mid", 12.0)]
        [InlineData("loop_persecucion.mid", 3.2)]
        [InlineData("fx_salto.mid", 0.25)]
        public void Length_matches_expected_and_MeltySynth(string file, double expected)
        {
            var bytes = File.ReadAllBytes(Paths.Midi(file));
            var seq = MidiSequence.Parse(bytes);
            var melty = new MeltySynth.MidiFile(new MemoryStream(bytes));

            Assert.Equal(expected, seq.Length, 3);
            Assert.Equal(melty.Length.TotalSeconds, seq.Length, 3);
            Assert.Equal(0, seq.LoopStart);
            Assert.Equal(seq.Length, seq.LoopEnd, 6);
        }

        [Fact]
        public void All_test_files_parse()
        {
            foreach (var f in Directory.GetFiles(Paths.MidiFolder, "*.mid"))
            {
                var seq = MidiSequence.Parse(File.ReadAllBytes(f));
                Assert.True(seq.Events.Length > 0, f);
                Assert.True(seq.Events.Zip(seq.Events.Skip(1), (a, b) => a.time <= b.time).All(x => x), "orden " + f);
            }
        }

        [Fact]
        public void Tracks_names_tempo_and_time_signature()
        {
            var seq = MidiSequence.Parse(File.ReadAllBytes(Paths.Midi("loop_aventura.mid")));
            Assert.Equal(5, seq.TrackCount);
            Assert.Equal("drums", seq.TrackNames[4]);
            Assert.Equal(120, seq.InitialBpm, 3);
            Assert.Equal(2.0, seq.BarSeconds, 6);
            Assert.Contains(seq.Events, e => e.track == 4 && e.Channel == 9);
        }

        [Fact]
        public void Loop_markers_and_tempo_change()
        {
            // 4 compases: los 2 primeros a 120 bpm (4 s), los 2 últimos a 60 bpm (8 s). Loop en el compás 2..4.
            const int bar = MidiBuilder.Ppq * 4;
            var bytes = new MidiBuilder()
                .Track(t => t.Tempo(0, 120).Marker(bar, "loopStart").Tempo(2 * bar, 60).Marker(4 * bar, "Loop End"))
                .Track(t => t.Program(0, 0, 0).Note(0, 0, 60, bar).Note(3 * bar, 0, 64, bar))
                .Build(4 * bar);
            var seq = MidiSequence.Parse(bytes);

            Assert.Equal(12.0, seq.Length, 6);
            Assert.Equal(2.0, seq.LoopStart, 6);
            Assert.Equal(12.0, seq.LoopEnd, 6);
            Assert.Equal(seq.FindIndex(2.0), seq.LoopStartIndex);
            var secondNote = seq.Events.First(e => e.IsNoteOn && e.data1 == 64);
            Assert.Equal(8.0, secondNote.time, 6); // 4 s + 1 compás a 60 bpm
        }

        [Fact]
        public void Same_tick_note_off_comes_before_note_on()
        {
            var bytes = new MidiBuilder()
                .Track(t => t.Note(0, 0, 60, 480).Note(480, 0, 60, 480))
                .Build(960);
            var seq = MidiSequence.Parse(bytes);
            var at480 = seq.Events.Where(e => e.tick == 480).ToArray();
            Assert.True(at480[0].IsNoteOff);
            Assert.True(at480[1].IsNoteOn);
        }

        [Fact]
        public void Running_status_is_supported()
        {
            // Note-on con running status (sin repetir el byte de estado), y note-off como note-on vel 0.
            var bytes = new MidiBuilder()
                .Track(t => t.Raw(0, 0x90, 60, 100).Raw(0, 64, 100).Raw(480, 60, 0).Raw(0, 64, 0))
                .Build(480);
            var seq = MidiSequence.Parse(bytes);
            Assert.Equal(2, seq.Events.Count(e => e.IsNoteOn));
            Assert.Equal(2, seq.Events.Count(e => e.IsNoteOff));
        }

        [Fact]
        public void Invalid_file_throws()
        {
            Assert.ThrowsAny<Exception>(() => MidiSequence.Parse(new byte[] { 1, 2, 3, 4, 5 }));
            Assert.ThrowsAny<Exception>(() => MidiSequence.Parse(File.ReadAllBytes(Paths.Midi("loop_aventura.mid")).Take(40).ToArray()));
        }
    }
}
