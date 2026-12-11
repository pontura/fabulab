using System;
using System.IO;
using System.Linq;
using MeltySynth;
using Xunit;

namespace Yaguar.MidiMusic.Core.Tests
{
    public class MidiSequencerTests : IClassFixture<SoundFontFixture>
    {
        const int Rate = 48000;
        readonly SoundFontFixture fx;

        public MidiSequencerTests(SoundFontFixture fixture) { fx = fixture; }

        MidiSequence Load(string name) => MidiSequence.Parse(File.ReadAllBytes(Paths.Midi(name)));

        [Theory]
        [InlineData("loop_aventura.mid")]
        [InlineData("loop_misterio.mid")]
        [InlineData("fx_ganar.mid")]
        public void Renders_like_MeltySynth_sequencer(string file)
        {
            var bytes = File.ReadAllBytes(Paths.Midi(file));

            var refSynth = fx.NewSynth(Rate);
            var refSeq = new MidiFileSequencer(refSynth);
            refSeq.Play(new MidiFile(new MemoryStream(bytes)), false);
            var expected = Audio.Render((l, r) => refSeq.Render(l, r), 4.0);

            var ours = new MidiSequencer(fx.NewSynth(Rate));
            ours.Play(MidiSequence.Parse(bytes), loop: false);
            var actual = Audio.Render((l, r) => ours.Render(l, r), 4.0);

            double refRms = Audio.Rms(expected.left);
            Assert.True(refRms > 0.001, "la referencia tiene que sonar");

            // Comparación por envolvente (RMS en ventanas de 50 ms), no muestra a muestra: MeltySynth
            // redondea el tiempo a unidades de 100 ns y dispara algunos eventos un bloque (1,3 ms) tarde.
            // Ese corrimiento no se oye pero cambia la fase, así que la diferencia muestra a muestra no sirve.
            int window = Rate / 20;
            double sumDiff = 0, sumRef = 0;
            for (int i = 0; i + window <= expected.left.Length; i += window)
            {
                double a = Audio.Rms(expected.left, i, window), b = Audio.Rms(actual.left, i, window);
                sumDiff += Math.Abs(a - b);
                sumRef += a;
            }
            Assert.True(sumDiff < sumRef * 0.05, $"envolvente: diferencia {sumDiff / sumRef:P1}");
        }

        [Fact]
        public void Loop_wraps_without_drift_and_counts_loops()
        {
            var seq = Load("loop_aventura.mid"); // 8 s
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(seq, loop: true);
            Audio.Render((l, r) => s.Render(l, r), 8.0 * 3 + 1.0); // 3 vueltas + 1 s

            Assert.Equal(3, s.LoopCount);
            Assert.True(s.IsPlaying);
            Assert.InRange(s.Position, 1.0 - 0.01, 1.0 + 0.01);
        }

        [Fact]
        public void Non_loop_ends_and_raises_flag()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("fx_salto.mid"), loop: false); // 0.25 s
            Audio.Render((l, r) => s.Render(l, r), 0.5);
            Assert.False(s.IsPlaying);
            Assert.True(s.EndedFlag);
        }

        [Fact]
        public void Stop_with_fade_out_lowers_volume_then_stops()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("loop_aventura.mid"), loop: true);
            Audio.Render((l, r) => s.Render(l, r), 1.0);

            s.Stop(fadeOutSeconds: 0.5f);
            var (left, _) = Audio.Render((l, r) => s.Render(l, r), 1.0);

            Assert.False(s.IsPlaying);
            Assert.True(s.EndedFlag);
            double first = Audio.Rms(left, 0, Rate / 10);
            double afterFade = Audio.Rms(left, (int)(0.6 * Rate), Rate / 10);
            Assert.True(first > 0.001);
            Assert.True(afterFade < first * 0.01, $"después del fade {afterFade:E2} vs {first:E2}");
        }

        [Fact]
        public void Pause_freezes_position_and_silences_then_resumes()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("loop_misterio.mid"), loop: true);
            Audio.Render((l, r) => s.Render(l, r), 1.0);

            s.Pause();
            Audio.Render((l, r) => s.Render(l, r), 0.1); // fade corto de pausa
            double pos = s.Position;
            var (paused, _) = Audio.Render((l, r) => s.Render(l, r), 1.0);
            Assert.Equal(pos, s.Position, 9);
            Assert.All(paused, x => Assert.Equal(0f, x));

            s.Resume();
            var (resumed, _) = Audio.Render((l, r) => s.Render(l, r), 0.5);
            Assert.True(s.Position > pos + 0.4);
            Assert.True(Audio.Rms(resumed) > 0.001);
        }

        [Fact]
        public void Seek_sets_position_and_restores_programs()
        {
            // Programa definido solo al principio: después del seek tiene que seguir vigente.
            const int bar = MidiBuilder.Ppq * 4;
            var bytes = new MidiBuilder()
                .Track(t => t.Tempo(0, 120).Program(0, 0, 73).CC(0, 0, 7, 50).Note(0, 0, 60, bar).Note(2 * bar, 0, 72, bar))
                .Build(4 * bar);
            var seq = MidiSequence.Parse(bytes);

            // Referencia: tocar desde 0 la nota del compás 3 (con flauta, programa 73).
            var a = new MidiSequencer(fx.NewSynth(Rate));
            a.Play(seq, loop: false);
            var full = Audio.Render((l, r) => a.Render(l, r), 5.0);

            var b = new MidiSequencer(fx.NewSynth(Rate));
            b.Play(seq, loop: false, startTime: 3.9);
            Assert.Equal(3.9, b.Position, 6);
            var fromSeek = Audio.Render((l, r) => b.Render(l, r), 1.1);

            // Comparar el segundo 4..5 en ambos: misma nota, mismo instrumento y volumen.
            int start = 4 * Rate;
            var refSlice = full.left.Skip(start).Take(Rate / 2).ToArray();
            int offset = (int)(0.1 * Rate);
            var seekSlice = fromSeek.left.Skip(offset).Take(Rate / 2).ToArray();
            double rmsRef = Audio.Rms(refSlice), rmsSeek = Audio.Rms(seekSlice);
            Assert.True(rmsRef > 0.001);
            Assert.InRange(rmsSeek / rmsRef, 0.8, 1.25);
        }

        [Fact]
        public void Seek_past_loop_end_wraps_into_loop()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("loop_aventura.mid"), loop: true, startTime: 19.0); // 8 s de loop
            Assert.Equal(3.0, s.Position, 6);
        }

        [Fact]
        public void Transpose_change_while_playing_leaves_no_stuck_notes()
        {
            var synth = fx.NewSynth(Rate);
            var s = new MidiSequencer(synth);
            s.Play(Load("loop_misterio.mid"), loop: false); // acordes largos de cuerdas
            Audio.Render((l, r) => s.Render(l, r), 1.0);
            s.Transpose = 5;
            Audio.Render((l, r) => s.Render(l, r), 1.0);
            s.Transpose = -3;
            Audio.Render((l, r) => s.Render(l, r), 11.0); // hasta el final (12 s) + release
            Audio.Render((l, r) => s.Render(l, r), 4.0);
            Assert.False(s.IsPlaying);
            Assert.Equal(0, synth.ActiveVoiceCount);
        }

        [Fact]
        public void Transpose_does_not_affect_drums()
        {
            var bytes = new MidiBuilder().Track(t => t.Note(0, 9, 36, 240).Note(0, 0, 60, 240)).Build(480);
            var synth = fx.NewSynth(Rate);
            var s = new MidiSequencer(synth) { Transpose = 12 };
            s.Play(MidiSequence.Parse(bytes), loop: false);
            Audio.Render((l, r) => s.Render(l, r), 0.1);
            Assert.True(synth.ActiveVoiceCount > 0);
            Audio.Render((l, r) => s.Render(l, r), 4.0);
            Assert.Equal(0, synth.ActiveVoiceCount);
        }

        [Fact]
        public void Muted_track_does_not_sound()
        {
            var seq = Load("loop_aventura.mid"); // pista 4 = batería
            var synth = fx.NewSynth(Rate);
            var s = new MidiSequencer(synth);
            for (int t = 0; t < seq.TrackCount; t++) s.SetTrackMuted(t, t != 4); // solo batería
            s.Play(seq, loop: true);
            int maxVoices = 0;
            Audio.Render((l, r) => { s.Render(l, r); maxVoices = Math.Max(maxVoices, synth.ActiveVoiceCount); }, 4.0);
            Assert.InRange(maxVoices, 1, 6); // solo hi-hat, bombo y redoblante

            s.SetTrackMuted(4, true);
            Audio.Render((l, r) => s.Render(l, r), 3.0);
            Assert.Equal(0, synth.ActiveVoiceCount);
        }

        [Fact]
        public void Program_override_replaces_instrument()
        {
            var bytes = File.ReadAllBytes(Paths.Midi("fx_salto.mid")); // xilofón (13)
            var a = new MidiSequencer(fx.NewSynth(Rate));
            a.Play(MidiSequence.Parse(bytes), loop: false);
            var xylo = Audio.Render((l, r) => a.Render(l, r), 0.5).left;

            var b = new MidiSequencer(fx.NewSynth(Rate));
            b.SetProgramOverride(0, 19); // órgano de iglesia
            b.Play(MidiSequence.Parse(bytes), loop: false);
            var organ = Audio.Render((l, r) => b.Render(l, r), 0.5).left;

            double diff = Math.Sqrt(xylo.Zip(organ, (x, y) => (double)(x - y) * (x - y)).Average());
            Assert.True(diff > Audio.Rms(xylo) * 0.3, "el instrumento tendría que cambiar");
        }

        [Fact]
        public void Volume_ramp_reaches_target()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("loop_misterio.mid"), loop: true);
            var (before, _) = Audio.Render((l, r) => s.Render(l, r), 1.0);
            s.VolumeTo(0.25f, 0.5f);
            Audio.Render((l, r) => s.Render(l, r), 0.6);
            Assert.Equal(0.25f, s.Volume, 3);
            var (after, _) = Audio.Render((l, r) => s.Render(l, r), 1.0);
            double ratio = Audio.Rms(after) / Audio.Rms(before);
            Assert.InRange(ratio, 0.15, 0.4); // ~0,25 (la música varía un poco entre ventanas)
        }

        [Fact]
        public void Render_does_not_allocate()
        {
            var s = new MidiSequencer(fx.NewSynth(Rate));
            s.Play(Load("stress_denso.mid"), loop: true);
            var l = new float[1024];
            var r = new float[1024];
            for (int i = 0; i < 50; i++) s.Render(l, r); // calentar
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 500; i++) s.Render(l, r); // ~10 s, varias vueltas del loop
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
        }
    }
}
