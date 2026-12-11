using System.Diagnostics;
using MeltySynth;
using UnityEngine;
using Yaguar.MidiMusic.Core;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Plan B: renderiza un MIDI completo a un AudioClip (sin tiempo real). No hizo falta en
    /// Android, pero queda disponible (por ejemplo, para exportar audio de una historia).
    /// </summary>
    public static class OfflineMidiRenderer
    {
        public struct Result
        {
            public AudioClip clip;
            public float renderSeconds;
            public float audioSeconds;
        }

        public static Result Render(SoundFont soundFont, MidiSequence sequence, int sampleRate, PlayParams p, float tailSeconds = 1f, float maxSeconds = 120f)
        {
            var sw = Stopwatch.StartNew();
            var sequencer = new MidiSequencer(new Synthesizer(soundFont, new SynthesizerSettings(sampleRate)))
            {
                Volume = p.volume <= 0 ? 1f : p.volume,
                Speed = p.speed <= 0 ? 1f : p.speed,
                Transpose = p.transpose
            };
            if (p.mutedTracks != null) foreach (int t in p.mutedTracks) sequencer.SetTrackMuted(t, true);
            if (p.programOverrides != null) foreach (var o in p.programOverrides) sequencer.SetProgramOverride(o.channel, o.program);
            sequencer.Play(sequence, loop: false, p.startTime, p.fadeIn);

            float seconds = Mathf.Min((float)((sequence.Length - p.startTime) / sequencer.Speed) + tailSeconds, maxSeconds);
            int frames = Mathf.CeilToInt(seconds * sampleRate);
            var left = new float[frames];
            var right = new float[frames];
            sequencer.Render(left, right);

            var interleaved = new float[frames * 2];
            for (int i = 0; i < frames; i++)
            {
                interleaved[2 * i] = left[i];
                interleaved[2 * i + 1] = right[i];
            }
            var clip = AudioClip.Create("MidiOffline", frames, 2, sampleRate, false);
            clip.SetData(interleaved, 0);
            return new Result { clip = clip, renderSeconds = (float)sw.Elapsed.TotalSeconds, audioSeconds = seconds };
        }
    }
}
