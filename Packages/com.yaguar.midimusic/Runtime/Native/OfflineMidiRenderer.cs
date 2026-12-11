using System;
using System.Diagnostics;
using System.IO;
using MeltySynth;
using UnityEngine;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Plan B: renderiza un MIDI completo a un AudioClip (sin tiempo real).
    /// Sirve en cualquier plataforma donde se pueda cargar la SoundFont en C#,
    /// incluida WebGL si AudioClip.Create/SetData funcionan ahí.
    /// </summary>
    public static class OfflineMidiRenderer
    {
        public struct Result
        {
            public AudioClip clip;
            public float renderSeconds;
            public float audioSeconds;
        }

        public static Result Render(SoundFont soundFont, byte[] midiBytes, int sampleRate, float tailSeconds = 1f, float maxSeconds = 60f)
        {
            var sw = Stopwatch.StartNew();
            var midi = new MidiFile(new MemoryStream(midiBytes));
            var synth = new Synthesizer(soundFont, new SynthesizerSettings(sampleRate));
            var sequencer = new MidiFileSequencer(synth);
            sequencer.Play(midi, false);

            float seconds = Mathf.Min((float)midi.Length.TotalSeconds + tailSeconds, maxSeconds);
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
