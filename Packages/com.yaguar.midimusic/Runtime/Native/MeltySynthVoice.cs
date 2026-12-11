using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using MeltySynth;
using Unity.IL2CPP.CompilerServices;
using UnityEngine;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Un reproductor: sintetizador MeltySynth + secuenciador, que genera el audio en
    /// OnAudioFilterRead (hilo de audio) sobre un AudioSource. El hilo principal solo
    /// encola comandos; el hilo de audio los aplica antes de cada bloque.
    ///
    /// Con sampleRateDivisor = 2 el sintetizador trabaja a la mitad de la frecuencia de salida
    /// (ej. 24 kHz) y se interpola linealmente a la salida: cerca de la mitad de CPU, con algo
    /// menos de brillo en los agudos.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("")]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public class MeltySynthVoice : MonoBehaviour
    {
        enum CommandType { Play, Stop, Speed, Volume }

        struct Command
        {
            public CommandType type;
            public MidiFile midi;
            public bool loop;
            public float value;
        }

        readonly ConcurrentQueue<Command> commands = new ConcurrentQueue<Command>();

        // Estado de síntesis. Se reemplaza entero en Initialize; el hilo de audio toma una
        // referencia local al inicio de cada callback.
        sealed class Engine
        {
            public Synthesizer synth;
            public MidiFileSequencer sequencer;
            public int outputRate;
            public int divisor;
            public float[] left = new float[4096];
            public float[] right = new float[4096];
            // Interpolación (divisor 2): última muestra del bloque anterior y fase (0 o 0.5).
            public float prevL, prevR;
            public float phase;
        }

        volatile Engine engine;
        AudioSource source;

        float targetGain = 1f;
        float currentGain = 1f;
        volatile float masterGain = 1f;

        readonly Stopwatch stopwatch = new Stopwatch();

        // Métricas escritas por el hilo de audio, leídas por el principal.
        volatile float avgRenderMs;
        volatile float maxRenderMs;
        volatile float bufferMs;
        volatile int activeVoices;
        volatile bool playing;      // lo escribe solo el hilo de audio
        volatile bool pendingPlay;  // Play encolado y todavía no aplicado
        long positionTicks;

        public float MasterGain { set => masterGain = value; }

        public void Initialize(SoundFont soundFont, int outputSampleRate, MidiMusicSettings settings)
        {
            int divisor = settings.sampleRateDivisor == 2 ? 2 : 1;
            var synthSettings = new SynthesizerSettings(outputSampleRate / divisor)
            {
                MaximumPolyphony = settings.maxPolyphony,
                EnableReverbAndChorus = settings.enableReverbAndChorus
            };
            var synth = new Synthesizer(soundFont, synthSettings);
            engine = new Engine
            {
                synth = synth,
                sequencer = new MidiFileSequencer(synth),
                outputRate = outputSampleRate,
                divisor = divisor
            };
            playing = false;
            pendingPlay = false;
            avgRenderMs = 0f;
            maxRenderMs = 0f;

            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.outputAudioMixerGroup = settings.outputMixerGroup;
            // Clip silencioso: mantiene el AudioSource "sonando" para que Unity llame a OnAudioFilterRead.
            source.clip = AudioClip.Create("MidiMusicSilence", outputSampleRate, 1, outputSampleRate, false);
            source.Play();
        }

        public void Play(byte[] midiBytes, bool loop, float volume, float speed)
        {
            // El parseo se hace en el hilo principal (es rápido: archivos de pocos KB).
            var midi = new MidiFile(new MemoryStream(midiBytes));
            commands.Enqueue(new Command { type = CommandType.Volume, value = volume });
            commands.Enqueue(new Command { type = CommandType.Speed, value = speed });
            pendingPlay = true;
            commands.Enqueue(new Command { type = CommandType.Play, midi = midi, loop = loop });
        }

        public void Stop()
        {
            pendingPlay = false;
            commands.Enqueue(new Command { type = CommandType.Stop });
        }

        public void SetVolume(float volume) => commands.Enqueue(new Command { type = CommandType.Volume, value = volume });
        public void SetSpeed(float speed) => commands.Enqueue(new Command { type = CommandType.Speed, value = speed });

        public bool IsPlaying => pendingPlay || playing;
        public double PositionSeconds => TimeSpan.FromTicks(System.Threading.Interlocked.Read(ref positionTicks)).TotalSeconds;
        public float AvgRenderMs => avgRenderMs;
        public float MaxRenderMs => maxRenderMs;
        public float BufferMs => bufferMs;
        public int ActiveVoices => activeVoices;
        public int SynthSampleRate => engine != null ? engine.synth.SampleRate : 0;
        public void ResetMax() => maxRenderMs = 0f;

        void OnAudioFilterRead(float[] data, int channels)
        {
            var e = engine;
            if (e == null)
                return;

            while (commands.TryDequeue(out var cmd))
            {
                switch (cmd.type)
                {
                    case CommandType.Play: e.sequencer.Play(cmd.midi, cmd.loop); playing = true; pendingPlay = false; break;
                    case CommandType.Stop: e.sequencer.Stop(); playing = false; break;
                    case CommandType.Speed: e.sequencer.Speed = Mathf.Clamp(cmd.value, 0.1f, 4f); break;
                    case CommandType.Volume: targetGain = Mathf.Clamp01(cmd.value); break;
                }
            }

            int frames = data.Length / channels;

            stopwatch.Restart();
            if (e.divisor == 1)
            {
                EnsureCapacity(e, frames);
                e.sequencer.Render(e.left.AsSpan(0, frames), e.right.AsSpan(0, frames));
            }
            else
            {
                RenderHalfRate(e, frames);
            }
            stopwatch.Stop();

            // Rampa de ganancia por bloque para evitar clicks al cambiar el volumen.
            float g0 = currentGain;
            float g1 = targetGain * masterGain;
            float step = (g1 - g0) / frames;
            float g = g0;
            float[] left = e.left, right = e.right;
            if (channels >= 2)
            {
                for (int i = 0, idx = 0; i < frames; i++, idx += channels)
                {
                    g += step;
                    data[idx] = left[i] * g;
                    data[idx + 1] = right[i] * g;
                    for (int c = 2; c < channels; c++)
                        data[idx + c] = 0f;
                }
            }
            else
            {
                for (int i = 0; i < frames; i++)
                {
                    g += step;
                    data[i] = 0.5f * (left[i] + right[i]) * g;
                }
            }
            currentGain = g1;

            float ms = (float)stopwatch.Elapsed.TotalMilliseconds;
            avgRenderMs = avgRenderMs * 0.95f + ms * 0.05f;
            if (ms > maxRenderMs) maxRenderMs = ms;
            bufferMs = frames * 1000f / e.outputRate;
            activeVoices = e.synth.ActiveVoiceCount;
            System.Threading.Interlocked.Exchange(ref positionTicks, e.sequencer.Position.Ticks);
            if (playing && e.sequencer.EndOfSequence)
                playing = false;
        }

        static void EnsureCapacity(Engine e, int n)
        {
            if (n > e.left.Length)
            {
                // Solo pasa si Unity cambia el tamaño de buffer; no es parte del camino normal.
                e.left = new float[n];
                e.right = new float[n];
            }
        }

        // Escratch para las muestras a media frecuencia.
        float[] halfL = new float[2048];
        float[] halfR = new float[2048];

        /// <summary>
        /// Renderiza a media frecuencia y deja en e.left/e.right 'frames' muestras a la frecuencia de
        /// salida, interpolando. La posición de salida i corresponde a t = phase + i/2 en la escala de
        /// la fuente, donde t = 0 es la última muestra del bloque anterior (prev) y t = k es half[k-1].
        /// </summary>
        void RenderHalfRate(Engine e, int frames)
        {
            EnsureCapacity(e, frames);
            float tMax = e.phase + 0.5f * (frames - 1);
            int m = Mathf.CeilToInt(tMax); // muestras nuevas necesarias
            if (m > halfL.Length)
            {
                halfL = new float[m];
                halfR = new float[m];
            }
            if (m > 0)
                e.sequencer.Render(halfL.AsSpan(0, m), halfR.AsSpan(0, m));

            float[] outL = e.left, outR = e.right;
            float pL = e.prevL, pR = e.prevR;
            float t = e.phase;
            for (int i = 0; i < frames; i++, t += 0.5f)
            {
                int j = (int)t;
                float aL = j == 0 ? pL : halfL[j - 1];
                float aR = j == 0 ? pR : halfR[j - 1];
                if (t - j == 0f)
                {
                    outL[i] = aL;
                    outR[i] = aR;
                }
                else
                {
                    outL[i] = 0.5f * (aL + halfL[j]);
                    outR[i] = 0.5f * (aR + halfR[j]);
                }
            }

            if (m > 0)
            {
                e.prevL = halfL[m - 1];
                e.prevR = halfR[m - 1];
            }
            e.phase = tMax + 0.5f - m; // 0 o 0.5
        }
    }
}
