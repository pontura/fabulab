using Xunit;
using K = Yaguar.MidiMusic.Core.KeyframeMusicTimeline.Keyframe;

namespace Yaguar.MidiMusic.Core.Tests
{
    public class KeyframeMusicTimelineTests
    {
        const string Silence = KeyframeMusicTimeline.Silence;

        [Fact]
        public void Music_continues_until_another_keyframe_changes_it()
        {
            var t = new KeyframeMusicTimeline(new[] {
                new K(2), new K(2, "aventura"), new K(2), new K(2, "misterio"), new K(2, Silence), new K(2)
            });
            Assert.Equal(new string[] { null, "aventura", "aventura", "misterio", null, null },
                new[] { t.MusicOf(0), t.MusicOf(1), t.MusicOf(2), t.MusicOf(3), t.MusicOf(4), t.MusicOf(5) });
            Assert.Equal(1, t.MusicStartOf(2));
            Assert.Equal(3, t.MusicStartOf(3));
            Assert.Equal(-1, t.MusicStartOf(4));
            Assert.Equal(12f, t.TotalDuration);
        }

        [Fact]
        public void Choosing_the_same_music_again_does_not_restart_it()
        {
            var t = new KeyframeMusicTimeline(new[] { new K(1, "a"), new K(1, "a"), new K(1, "b"), new K(1, "a") });
            Assert.Equal(0, t.MusicStartOf(1));
            Assert.Equal(3, t.MusicStartOf(3)); // después de otra pieza sí vuelve a empezar
        }

        [Fact]
        public void State_at_a_time_gives_the_offset_inside_the_music()
        {
            var t = new KeyframeMusicTimeline(new[] { new K(1.5f), new K(2, "a"), new K(3), new K(1, Silence) });
            var s = t.StateAt(4.0f); // cuadro 2 (empieza en 3.5); la pieza empezó en el cuadro 1 (1.5)
            Assert.Equal("a", s.cueId);
            Assert.Equal(1, s.startKeyframe);
            Assert.Equal(2.5f, s.offset, 4);
            Assert.False(t.StateAt(0.2f).HasMusic);
            Assert.False(t.StateAt(7f).HasMusic);   // cuadro de silencio
            Assert.False(t.StateAt(100f).HasMusic); // pasado el final: último cuadro
        }

        [Fact]
        public void Keyframe_at_time_and_start_times()
        {
            var t = new KeyframeMusicTimeline(new[] { new K(1), new K(2), new K(0.5f) });
            Assert.Equal(0, t.KeyframeAt(0));
            Assert.Equal(0, t.KeyframeAt(0.99f));
            Assert.Equal(1, t.KeyframeAt(1f));
            Assert.Equal(2, t.KeyframeAt(3.2f));
            Assert.Equal(2, t.KeyframeAt(9f));
            Assert.Equal(3f, t.StartTime(2));
            Assert.Equal(3.5f, t.StartTime(3));
            Assert.Equal(-1, new KeyframeMusicTimeline(new K[0]).KeyframeAt(0));
        }

        [Fact]
        public void Fx_and_cue_ids()
        {
            var t = new KeyframeMusicTimeline(new[] {
                new K(1, "a", "salto"), new K(1, "", ""), new K(1, "b", "salto"), new K(1, Silence, "ganar")
            });
            Assert.Equal("salto", t.FxOf(0));
            Assert.Null(t.FxOf(1));
            Assert.Equal("ganar", t.FxOf(3));
            Assert.Null(t.FxOf(9));
            Assert.Equal(new[] { "a", "salto", "b", "ganar" }, t.CueIds());
        }
    }
}
