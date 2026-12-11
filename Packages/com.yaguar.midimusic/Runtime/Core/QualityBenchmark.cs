using System;
using System.Diagnostics;
using MeltySynth;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>
    /// Mide cuánto le cuesta al dispositivo sintetizar audio denso a la frecuencia completa.
    /// Lo usa la calidad automática: si el costo supera un umbral, la librería sintetiza a media
    /// frecuencia. Corre en un hilo aparte, antes de que suene nada.
    /// </summary>
    public static class QualityBenchmark
    {
        /// <summary>Cambiar si cambia el contenido de la medición (invalida los resultados guardados).</summary>
        public const int Version = 1;

        // 8 instrumentos GM variados (piano, cuerdas, bajo, flauta, bronces, vibráfono, guitarra, pad),
        // cada uno con un acorde de 4 notas sostenido, más bombo y hi-hat repetidos: ~34 voces.
        static readonly int[] Programs = { 0, 48, 33, 73, 61, 11, 24, 89 };
        static readonly int[] Chord = { 0, 4, 7, 12 };

        /// <summary>
        /// Devuelve la fracción del tiempo real que tomó el render (0,1 = el render de 1 s tardó 0,1 s).
        /// </summary>
        public static float Measure(SoundFont soundFont, int sampleRate, int maxPolyphony, bool reverbAndChorus, double seconds = 1.0)
        {
            var synth = new Synthesizer(soundFont, new SynthesizerSettings(sampleRate)
            {
                MaximumPolyphony = maxPolyphony,
                EnableReverbAndChorus = reverbAndChorus
            });

            for (int ch = 0; ch < Programs.Length; ch++)
            {
                synth.ProcessMidiMessage(ch, 0xC0, Programs[ch], 0);
                synth.ProcessMidiMessage(ch, 0xB0, 91, 80); // envío a reverb
                synth.ProcessMidiMessage(ch, 0xB0, 93, 40); // envío a chorus
                int root = 48 + ch * 3;
                foreach (int interval in Chord)
                    synth.NoteOn(ch, root + interval, 90);
            }

            const int block = 512;
            var left = new float[block];
            var right = new float[block];
            int warmupBlocks = sampleRate / 5 / block;          // 0,2 s para calentar cachés
            int measureBlocks = (int)(seconds * sampleRate / block);
            int drumEvery = sampleRate / 8 / block;             // golpe cada ~125 ms

            for (int i = 0; i < warmupBlocks; i++)
                synth.Render(left, right);

            var sw = Stopwatch.StartNew();
            for (int i = 0; i < measureBlocks; i++)
            {
                if (drumEvery > 0 && i % drumEvery == 0)
                {
                    synth.NoteOn(9, (i / drumEvery) % 2 == 0 ? 36 : 42, 100);
                }
                synth.Render(left, right);
            }
            sw.Stop();

            double audioSeconds = (double)measureBlocks * block / sampleRate;
            return (float)(sw.Elapsed.TotalSeconds / audioSeconds);
        }
    }
}
