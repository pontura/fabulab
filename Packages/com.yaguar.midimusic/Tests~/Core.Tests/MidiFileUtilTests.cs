using System.Linq;
using Xunit;

namespace Yaguar.MidiMusic.Core.Tests
{
    public class MidiFileUtilTests
    {
        const int Bar = MidiBuilder.Ppq * 4;

        [Fact]
        public void Loop_markers_are_added_without_changing_events()
        {
            // Pieza con silencio inicial: SpessaSynth loopearía desde la primera nota; con los marcadores, desde 0.
            var bytes = new MidiBuilder()
                .Track(t => t.Tempo(0, 120))
                .Track(t => t.Program(0, 0, 0).Note(Bar, 0, 60, Bar))
                .Build(3 * Bar);
            var original = MidiSequence.Parse(bytes);
            Assert.False(original.HasLoopMarkers);
            Assert.Equal(3 * Bar, original.LengthTick);

            var patched = MidiSequence.Parse(MidiFileUtil.WithLoopMarkers(bytes, original.LoopStartTick, original.LoopEndTick, original.LengthTick));
            Assert.True(patched.HasLoopMarkers);
            Assert.Equal(original.Length, patched.Length, 9);
            Assert.Equal(0.0, patched.LoopStart, 9);
            Assert.Equal(original.Length, patched.LoopEnd, 9);
            Assert.Equal(3, patched.TrackCount);
            Assert.Equal(
                original.Events.Select(e => (e.tick, e.status, e.data1, e.data2)),
                patched.Events.Select(e => (e.tick, e.status, e.data1, e.data2)));
        }

        [Fact]
        public void Lenient_marker_names_become_canonical()
        {
            var bytes = new MidiBuilder()
                .Track(t => t.Tempo(0, 120).Marker(Bar, "Loop Start").Marker(2 * Bar, "loop_end").Note(0, 0, 60, Bar))
                .Build(3 * Bar);
            var seq = MidiSequence.Parse(bytes);
            Assert.True(seq.HasLoopMarkers);
            Assert.Equal(Bar, seq.LoopStartTick);
            Assert.Equal(2 * Bar, seq.LoopEndTick);

            var patched = MidiFileUtil.WithLoopMarkers(bytes, seq.LoopStartTick, seq.LoopEndTick, seq.LengthTick);
            var reparsed = MidiSequence.Parse(patched);
            Assert.Equal(seq.LoopStart, reparsed.LoopStart, 9);
            Assert.Equal(seq.LoopEnd, reparsed.LoopEnd, 9);
            Assert.Contains("loopStart", System.Text.Encoding.ASCII.GetString(patched));
        }

        [Fact]
        public void Format_0_becomes_format_1()
        {
            var bytes = new MidiBuilder().Track(t => t.Note(0, 0, 60, 480)).Build(960);
            bytes[9] = 0; // la prueba usa una sola pista: se marca como formato 0
            var patched = MidiFileUtil.WithLoopMarkers(bytes, 0, 960, 960);
            Assert.Equal(1, patched[9]);
            Assert.Equal(2, (patched[10] << 8) | patched[11]);
            Assert.Equal(2, MidiSequence.Parse(patched).TrackCount);
        }

        [Fact]
        public void Channels_by_track()
        {
            var bytes = new MidiBuilder()
                .Track(t => t.Tempo(0, 120))
                .Track(t => t.Note(0, 0, 60, 480).Note(0, 2, 64, 480))
                .Track(t => t.Note(0, 9, 36, 480))
                .Build(960);
            var masks = MidiFileUtil.ChannelsByTrack(MidiSequence.Parse(bytes));
            Assert.Equal(new[] { 0, (1 << 0) | (1 << 2), 1 << 9 }, masks);
        }
    }
}
