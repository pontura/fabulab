using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using MeltySynth;
using Unity.IL2CPP.CompilerServices;
using UnityEngine;
using Yaguar.MidiMusic.Core;

namespace Yaguar.MidiMusic.Native
{
    /// <summary>
    /// Un slot nativo: MidiSequencer (sobre un Synthesizer de MeltySynth) que genera el audio en
    /// OnAudioFilterRead. El hilo principal solo encola comandos; el hilo de audio los aplica al
    /// comienzo de cada callback. Cambiar de paquete de sonidos = cambiar el motor entero.
    ///
    /// Con sampleRateDivisor = 2 el sintetizador trabaja a la mitad de la frecuencia de salida
    /// y se interpola linealmente: cerca de la mitad de CPU, con algo menos de brillo.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("")]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public class MeltySynthVoice : MonoBehaviour
    {
        enum CommandType { SetEngine, Play, Stop, Pause, Resume, Seek, Volume, Speed, Transpose, MuteTrack }

        sealed class Command
        {
            public CommandType type;
            public Engine engine;
            public MidiSequence sequence;
            public PlayParams play;
            public float value, seconds;
            public int intValue;
            public bool flag;
        }

        /// <summary>Motor de síntesis: se reemplaza entero al cambiar de paquete o de configuración.</summary>
        public sealed class Engine
        {
            public readonly MidiSequencer sequencer;
            public readonly int outputRate;
            public readonly int divisor;
            public float[] left = new float[4096];
            public float[] right = new float[4096];
            public float[] halfL = new float[2048];
            public float[] halfR = new float[2048];
            public float prevL, prevR, phase;

            public Engine(SoundFont soundFont, int outputRate, MidiMusicSettings settings)
            {
                this.outputRate = outputRate;
                divisor = settings.sampleRateDivisor == 2 ? 2 : 1;
                var synth = new Synthesizer(soundFont, new SynthesizerSettings(outputRate / divisor)
                {
                    MaximumPolyphony = settings.maxPolyphony,
                    EnableReverbAndChorus = settings.enableReverbAndChorus
                });
                sequencer = new MidiSequencer(synth);
            }
        }

        readonly ConcurrentQueue<Command> commands = new ConcurrentQueue<Command>();
        Engine engine;              // solo lo usa el hilo de audio
        AudioSource source;
        volatile float masterGain = 1f;
        float appliedMaster = 1f;

        readonly Stopwatch stopwatch = new Stopwatch();

        // Estado publicado por el hilo de audio para el hilo principal.
        volatile float avgRenderMs, maxRenderMs, bufferMs;
        volatile int activeVoices, synthRate;
        volatile bool playing, paused, endedPending;
        volatile bool pendingPlay;
        long positionTicks;

        public string BankId { get; private set; }

        public float MasterGain { set => masterGain = value; }

        /// <summary>Prepara el AudioSource. Se llama una vez al crear el slot y tras un cambio de configuración de audio.</summary>
        public void SetupOutput(int outputSampleRate, UnityEngine.Audio.AudioMixerGroup group)
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.outputAudioMixerGroup = group;
            // Clip silencioso: mantiene el AudioSource "sonando" para que Unity llame a OnAudioFilterRead.
            source.clip = AudioClip.Create("MidiMusicSilence", outputSampleRate, 1, outputSampleRate, false);
            source.Play();
        }

        /// <summary>Cambia el motor (paquete o configuración). Lo que esté sonando se corta.</summary>
        public void SetEngine(Engine newEngine, string bankId)
        {
            BankId = bankId;
            pendingPlay = false;
            Enqueue(new Command { type = CommandType.SetEngine, engine = newEngine });
        }

        public void Play(MidiSequence sequence, PlayParams p)
        {
            // Copias propias: el hilo de audio las recorre y el llamador podría modificar las originales.
            p.mutedTracks = p.mutedTracks != null ? new System.Collections.Generic.List<int>(p.mutedTracks) : null;
            p.programOverrides = p.programOverrides != null ? new System.Collections.Generic.List<ProgramOverride>(p.programOverrides) : null;
            pendingPlay = true;
            endedPending = false;
            Enqueue(new Command { type = CommandType.Play, sequence = sequence, play = p });
        }

        public void Stop(float fadeOutSeconds)
        {
            pendingPlay = false;
            Enqueue(new Command { type = CommandType.Stop, seconds = fadeOutSeconds });
        }

        public void Pause() => Enqueue(new Command { type = CommandType.Pause });
        public void Resume() => Enqueue(new Command { type = CommandType.Resume });
        public void Seek(double seconds) => Enqueue(new Command { type = CommandType.Seek, seconds = (float)seconds });
        public void SetVolume(float volume, float fadeSeconds) => Enqueue(new Command { type = CommandType.Volume, value = volume, seconds = fadeSeconds });
        public void SetSpeed(float speed) => Enqueue(new Command { type = CommandType.Speed, value = speed });
        public void SetTranspose(int semitones) => Enqueue(new Command { type = CommandType.Transpose, intValue = semitones });
        public void SetTrackMuted(int track, bool muted) => Enqueue(new Command { type = CommandType.MuteTrack, intValue = track, flag = muted });

        void Enqueue(Command c) => commands.Enqueue(c);

        public bool IsPlaying => pendingPlay || playing;
        public bool IsPaused => paused;
        public double PositionSeconds => TimeSpan.FromTicks(System.Threading.Interlocked.Read(ref positionTicks)).TotalSeconds;
        public float AvgRenderMs => avgRenderMs;
        public float MaxRenderMs => maxRenderMs;
        public float BufferMs => bufferMs;
        public int ActiveVoices => activeVoices;
        public int SynthSampleRate => synthRate;
        public void ResetMax() => maxRenderMs = 0f;

        /// <summary>True una vez por cada fin de pieza (lo consume el backend en Tick).</summary>
        public bool ConsumeEnded()
        {
            if (!endedPending) return false;
            endedPending = false;
            return true;
        }

        // ------------------------------------------------------------ hilo de audio

        void ApplyCommands()
        {
            while (commands.TryDequeue(out var c))
            {
                if (c.type == CommandType.SetEngine)
                {
                    engine = c.engine;
                    playing = false;
                    paused = false;
                    continue;
                }
                var e = engine;
                if (e == null) continue;
                var s = e.sequencer;
                switch (c.type)
                {
                    case CommandType.Play:
                        var p = c.play;
                        s.ClearMutedTracks();
                        if (p.mutedTracks != null) foreach (int t in p.mutedTracks) s.SetTrackMuted(t, true);
                        s.ClearProgramOverrides();
                        if (p.programOverrides != null) foreach (var o in p.programOverrides) s.SetProgramOverride(o.channel, o.program);
                        s.Volume = p.volume;
                        s.Speed = p.speed;
                        s.Transpose = p.transpose;
                        s.EndedFlag = false;
                        s.Play(c.sequence, p.loop, p.startTime, p.fadeIn);
                        pendingPlay = false;
                        break;
                    case CommandType.Stop: s.Stop(c.seconds); break;
                    case CommandType.Pause: s.Pause(); break;
                    case CommandType.Resume: s.Resume(); break;
                    case CommandType.Seek: s.Seek(c.seconds); break;
                    case CommandType.Volume: s.VolumeTo(c.value, c.seconds); break;
                    case CommandType.Speed: s.Speed = c.value; break;
                    case CommandType.Transpose: s.Transpose = c.intValue; break;
                    case CommandType.MuteTrack: s.SetTrackMuted(c.intValue, c.flag); break;
                }
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            ApplyCommands();
            var e = engine;
            int frames = data.Length / channels;
            if (e == null)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }

            stopwatch.Restart();
            EnsureCapacity(e, frames);
            if (e.divisor == 1)
                e.sequencer.Render(e.left.AsSpan(0, frames), e.right.AsSpan(0, frames));
            else
                RenderHalfRate(e, frames);
            stopwatch.Stop();

            // Volumen general con rampa por bloque (el volumen por pieza lo maneja el secuenciador).
            float g0 = appliedMaster, g1 = masterGain;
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
                    for (int c = 2; c < channels; c++) data[idx + c] = 0f;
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
            appliedMaster = g1;

            var s = e.sequencer;
            float ms = (float)stopwatch.Elapsed.TotalMilliseconds;
            avgRenderMs = avgRenderMs * 0.95f + ms * 0.05f;
            if (ms > maxRenderMs) maxRenderMs = ms;
            bufferMs = frames * 1000f / e.outputRate;
            activeVoices = s.Synthesizer.ActiveVoiceCount;
            synthRate = s.Synthesizer.SampleRate;
            playing = s.IsPlaying;
            paused = s.IsPaused;
            System.Threading.Interlocked.Exchange(ref positionTicks, TimeSpan.FromSeconds(s.Position).Ticks);
            if (s.EndedFlag)
            {
                s.EndedFlag = false;
                endedPending = true;
            }
        }

        static void EnsureCapacity(Engine e, int n)
        {
            if (n > e.left.Length)
            {
                // Solo si Unity cambia el tamaño de buffer; no es parte del camino normal.
                e.left = new float[n];
                e.right = new float[n];
            }
        }

        /// <summary>
        /// Renderiza a media frecuencia y deja en e.left/e.right 'frames' muestras a la frecuencia de
        /// salida. La salida i corresponde a t = phase + i/2 en la escala de la fuente, donde t = 0 es
        /// la última muestra del bloque anterior (prev) y t = k es half[k-1].
        /// </summary>
        static void RenderHalfRate(Engine e, int frames)
        {
            float tMax = e.phase + 0.5f * (frames - 1);
            int m = Mathf.CeilToInt(tMax);
            if (m > e.halfL.Length)
            {
                e.halfL = new float[m];
                e.halfR = new float[m];
            }
            float[] halfL = e.halfL, halfR = e.halfR;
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
