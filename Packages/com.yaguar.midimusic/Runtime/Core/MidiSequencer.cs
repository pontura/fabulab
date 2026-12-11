using System;
using MeltySynth;
using Unity.IL2CPP.CompilerServices;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>
    /// Secuenciador propio sobre un Synthesizer de MeltySynth.
    ///
    /// No es thread-safe: todos los métodos se llaman desde el mismo hilo (el de audio, a través
    /// de la cola de comandos de la voz). No reserva memoria en Render.
    ///
    /// Agrega, respecto del MidiFileSequencer de MeltySynth: seek con recuperación de controladores,
    /// loop por marcadores sin deriva, pausa sin clicks, fades, transposición, pistas silenciadas,
    /// cambios de instrumento y aviso de fin.
    /// </summary>
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public sealed class MidiSequencer
    {
        const int PercussionChannel = 9;
        const float PauseFadeSeconds = 0.02f;

        readonly Synthesizer synth;
        readonly int blockSize;
        readonly double blockSeconds;
        readonly float sampleRate;

        MidiSequence sequence;
        MidiEvent[] events = Array.Empty<MidiEvent>();
        int index;
        double time;
        int blockWrote;

        bool loop;
        float speed = 1f;
        bool playing;
        bool paused;          // pedido de pausa (el sonido se congela al terminar el fade corto)
        bool frozen;          // pausa efectiva: no se renderiza ni avanza el tiempo
        bool stopAfterFade;
        int loopCount;

        // Ganancia: gain = volumen * fade (* pausa). Rampas lineales por muestra.
        float volume = 1f, volumeTarget = 1f, volumeStep;
        float fade = 1f, fadeTarget = 1f, fadeStep;
        float pauseGain = 1f, pauseStep;

        int transpose;
        ulong mutedTracks;                 // bit por pista (hasta 64)
        readonly int[] programOverride = new int[16];
        // Tecla realmente enviada al sintetizador por (canal, tecla original): para apagar la nota
        // correcta aunque cambie la transposición mientras suena.
        readonly sbyte[] sentKey = new sbyte[16 * 128];

        public MidiSequencer(Synthesizer synthesizer)
        {
            synth = synthesizer;
            blockSize = synth.BlockSize;
            sampleRate = synth.SampleRate;
            blockSeconds = (double)blockSize / synth.SampleRate;
            blockWrote = blockSize;
            for (int i = 0; i < 16; i++) programOverride[i] = -1;
            for (int i = 0; i < sentKey.Length; i++) sentKey[i] = -1;
        }

        public Synthesizer Synthesizer => synth;
        public MidiSequence Sequence => sequence;
        public bool IsPlaying => playing;
        public bool IsPaused => paused;
        public double Position => time;
        public int LoopCount => loopCount;

        /// <summary>Se pone en true cuando una reproducción sin loop termina (o termina su fade de salida). Lo limpia quien lo lee.</summary>
        public bool EndedFlag { get; set; }

        // ---------------------------------------------------------------- control

        public void Play(MidiSequence seq, bool loop, double startTime = 0, float fadeInSeconds = 0)
        {
            sequence = seq;
            events = seq.Events;
            this.loop = loop;
            loopCount = 0;
            playing = true;
            paused = false;
            frozen = false;
            pauseGain = 1f;
            pauseStep = 0f;
            stopAfterFade = false;
            EndedFlag = false;
            SeekInternal(startTime);
            if (fadeInSeconds > 0)
            {
                fade = 0f;
                FadeTo(1f, fadeInSeconds);
            }
            else
            {
                fade = fadeTarget = 1f;
                fadeStep = 0f;
            }
        }

        /// <summary>Detiene. Con fadeOutSeconds &gt; 0 baja el volumen y después corta.</summary>
        public void Stop(float fadeOutSeconds = 0)
        {
            if (!playing) return;
            if (fadeOutSeconds > 0 && !frozen)
            {
                stopAfterFade = true;
                FadeTo(0f, fadeOutSeconds);
            }
            else
            {
                StopNow();
            }
        }

        void StopNow()
        {
            playing = false;
            paused = false;
            frozen = false;
            stopAfterFade = false;
            sequence = null;
            events = Array.Empty<MidiEvent>();
            synth.Reset();
            ClearSentKeys();
        }

        public void Pause()
        {
            if (!playing || paused) return;
            paused = true;
            pauseStep = -1f / (PauseFadeSeconds * sampleRate);
        }

        public void Resume()
        {
            if (!playing || !paused) return;
            paused = false;
            frozen = false;
            pauseStep = 1f / (PauseFadeSeconds * sampleRate);
        }

        public void Seek(double seconds)
        {
            if (sequence == null) return;
            SeekInternal(seconds);
        }

        public float Speed
        {
            get => speed;
            set => speed = Math.Max(0.05f, Math.Min(4f, value));
        }

        public float Volume
        {
            get => volume;
            set { volume = volumeTarget = Math.Max(0f, Math.Min(1f, value)); volumeStep = 0f; }
        }

        /// <summary>Cambia el volumen con una rampa de seconds (0 = inmediato).</summary>
        public void VolumeTo(float target, float seconds)
        {
            volumeTarget = Math.Max(0f, Math.Min(1f, target));
            if (seconds <= 0) { volume = volumeTarget; volumeStep = 0f; }
            else volumeStep = (volumeTarget - volume) / (seconds * sampleRate);
        }

        /// <summary>Lleva el fade al valor indicado en 'seconds' (0 = inmediato).</summary>
        public void FadeTo(float target, float seconds)
        {
            fadeTarget = Math.Max(0f, Math.Min(1f, target));
            if (seconds <= 0)
            {
                fade = fadeTarget;
                fadeStep = 0f;
            }
            else
            {
                fadeStep = (fadeTarget - fade) / (seconds * sampleRate);
            }
        }

        public int Transpose
        {
            get => transpose;
            set => transpose = Math.Max(-24, Math.Min(24, value)); // las notas que ya suenan se apagan con su tecla original
        }

        public void SetTrackMuted(int track, bool muted)
        {
            if (track < 0 || track >= 64) return;
            ulong bit = 1UL << track;
            if (muted)
            {
                mutedTracks |= bit;
                // Apagar las notas de esa pista que estén sonando: se hace en el próximo note-off;
                // para cortar ya, se apagan los canales que usa la pista.
                ReleaseTrackChannels(track);
            }
            else
            {
                mutedTracks &= ~bit;
            }
        }

        public void ClearMutedTracks() => mutedTracks = 0;

        /// <summary>Fuerza un programa (instrumento GM) en un canal; -1 quita el reemplazo.</summary>
        public void SetProgramOverride(int channel, int program)
        {
            if (channel < 0 || channel >= 16) return;
            programOverride[channel] = program < 0 ? -1 : Math.Min(127, program);
            if (programOverride[channel] >= 0)
                synth.ProcessMidiMessage(channel, 0xC0, programOverride[channel], 0);
        }

        public void ClearProgramOverrides()
        {
            for (int i = 0; i < 16; i++) programOverride[i] = -1;
        }

        // ---------------------------------------------------------------- render

        public void Render(Span<float> left, Span<float> right)
        {
            int wrote = 0;
            int length = left.Length;
            while (wrote < length)
            {
                if (frozen)
                {
                    left.Slice(wrote).Clear();
                    right.Slice(wrote).Clear();
                    return;
                }

                if (blockWrote == blockSize)
                {
                    if (playing && !paused)
                    {
                        ProcessEvents();
                        time += blockSeconds * speed;
                    }
                    blockWrote = 0;
                }

                int rem = Math.Min(blockSize - blockWrote, length - wrote);
                var l = left.Slice(wrote, rem);
                var r = right.Slice(wrote, rem);
                synth.Render(l, r);
                ApplyGain(l, r);

                blockWrote += rem;
                wrote += rem;
            }
        }

        void ApplyGain(Span<float> l, Span<float> r)
        {
            int n = l.Length;
            if (fadeStep == 0f && pauseStep == 0f && volumeStep == 0f)
            {
                float g = volume * fade * pauseGain;
                if (g == 1f) return;
                for (int i = 0; i < n; i++) { l[i] *= g; r[i] *= g; }
                return;
            }

            for (int i = 0; i < n; i++)
            {
                if (volumeStep != 0f)
                {
                    volume += volumeStep;
                    if ((volumeStep > 0f && volume >= volumeTarget) || (volumeStep < 0f && volume <= volumeTarget))
                    {
                        volume = volumeTarget;
                        volumeStep = 0f;
                    }
                }
                if (fadeStep != 0f)
                {
                    fade += fadeStep;
                    if ((fadeStep > 0f && fade >= fadeTarget) || (fadeStep < 0f && fade <= fadeTarget))
                    {
                        fade = fadeTarget;
                        fadeStep = 0f;
                    }
                }
                if (pauseStep != 0f)
                {
                    pauseGain += pauseStep;
                    if (pauseGain >= 1f) { pauseGain = 1f; pauseStep = 0f; }
                    else if (pauseGain <= 0f) { pauseGain = 0f; pauseStep = 0f; }
                }
                float g = volume * fade * pauseGain;
                l[i] *= g;
                r[i] *= g;
            }

            if (stopAfterFade && fadeStep == 0f && fade <= 0f)
            {
                StopNow();
                EndedFlag = true;
            }
            else if (paused && pauseStep == 0f && pauseGain <= 0f)
            {
                frozen = true; // el sonido queda congelado tal cual; Resume lo retoma sin perder notas
            }
        }

        void ProcessEvents()
        {
            if (loop && time >= sequence.LoopEnd)
            {
                // Solo los eventos anteriores al fin del loop; lo que está desde loopEnd en adelante no suena.
                double loopEnd = sequence.LoopEnd;
                while (index < events.Length && events[index].time < loopEnd)
                {
                    Dispatch(ref events[index]);
                    index++;
                }
                double loopLength = loopEnd - sequence.LoopStart;
                // Se conserva el excedente para que el loop no acumule deriva.
                time = loopLength > 0 ? sequence.LoopStart + (time - loopEnd) % loopLength : sequence.LoopStart;
                index = sequence.LoopStartIndex;
                loopCount++;
                // Notas que se extienden más allá del fin del loop: se sueltan (con release).
                synth.NoteOffAll(false);
                ClearSentKeys();
            }

            while (index < events.Length && events[index].time <= time)
            {
                Dispatch(ref events[index]);
                index++;
            }

            if (!loop && index >= events.Length && time >= sequence.Length)
            {
                // Fin: se deja sonar el release de las notas y se marca terminado.
                playing = false;
                sequence = null;
                events = Array.Empty<MidiEvent>();
                EndedFlag = true;
            }
        }

        void Dispatch(ref MidiEvent e)
        {
            int ch = e.Channel;
            int cmd = e.Command;
            switch (cmd)
            {
                case 0x90 when e.data2 > 0:
                {
                    if (e.track < 64 && (mutedTracks & (1UL << e.track)) != 0) return;
                    int key = e.data1;
                    int sent = ch == PercussionChannel ? key : key + transpose;
                    if (sent < 0 || sent > 127) return;
                    // Si la misma tecla original ya sonaba con otra transposición, se apaga primero.
                    int slot = ch * 128 + key;
                    if (sentKey[slot] >= 0 && sentKey[slot] != sent)
                        synth.NoteOff(ch, sentKey[slot]);
                    sentKey[slot] = (sbyte)sent;
                    synth.NoteOn(ch, sent, e.data2);
                    return;
                }
                case 0x80:
                case 0x90:
                {
                    int slot = ch * 128 + e.data1;
                    int sent = sentKey[slot];
                    if (sent < 0) return;
                    sentKey[slot] = -1;
                    synth.NoteOff(ch, sent);
                    return;
                }
                case 0xC0:
                {
                    int program = programOverride[ch] >= 0 ? programOverride[ch] : e.data1;
                    synth.ProcessMidiMessage(ch, 0xC0, program, 0);
                    return;
                }
                default:
                    synth.ProcessMidiMessage(ch, cmd, e.data1, e.data2);
                    return;
            }
        }

        /// <summary>
        /// Reinicia el sintetizador y re-aplica todos los mensajes que no son notas hasta 't'
        /// (programas, controladores, pitch bend), para que el sonido en 't' sea el correcto.
        /// Las notas que empezaron antes de 't' no se re-disparan.
        /// </summary>
        void SeekInternal(double t)
        {
            if (loop && t >= sequence.LoopEnd)
            {
                double loopLength = sequence.LoopEnd - sequence.LoopStart;
                t = loopLength > 0 ? sequence.LoopStart + (t - sequence.LoopStart) % loopLength : sequence.LoopStart;
            }
            t = Math.Max(0, Math.Min(t, sequence.Length));

            synth.Reset();
            ClearSentKeys();
            int target = sequence.FindIndex(t);
            for (int i = 0; i < target; i++)
            {
                ref var e = ref events[i];
                if (!e.IsNote)
                    Dispatch(ref e);
            }
            for (int ch = 0; ch < 16; ch++)
            {
                if (programOverride[ch] >= 0)
                    synth.ProcessMidiMessage(ch, 0xC0, programOverride[ch], 0);
            }
            index = target;
            time = t;
            blockWrote = blockSize;
        }

        void ReleaseTrackChannels(int track)
        {
            // Las notas guardadas por canal no conocen su pista; se sueltan los canales que la pista usa.
            if (sequence == null) return;
            Span<bool> used = stackalloc bool[16];
            foreach (var e in events)
            {
                if (e.track == track && e.IsNote) used[e.Channel] = true;
            }
            for (int ch = 0; ch < 16; ch++)
            {
                if (!used[ch]) continue;
                synth.NoteOffAll(ch, false);
                for (int k = 0; k < 128; k++) sentKey[ch * 128 + k] = -1;
            }
        }

        void ClearSentKeys()
        {
            for (int i = 0; i < sentKey.Length; i++) sentKey[i] = -1;
        }
    }
}
