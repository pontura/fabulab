using System;
using System.Collections.Generic;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>
    /// Música de algo armado por cuadros (una historia): cada cuadro puede cambiar la música de fondo
    /// (o silenciarla) y disparar un efecto al empezar. La música elegida en un cuadro sigue sonando en
    /// los siguientes hasta que otro la cambie. Elegir otra vez la misma pieza no la reinicia: sigue.
    ///
    /// Los índices de cuadro empiezan en 0. Los tiempos son segundos desde el inicio.
    /// </summary>
    public sealed class KeyframeMusicTimeline
    {
        /// <summary>Valor de música de un cuadro que no cambia nada (sigue lo que venía sonando).</summary>
        public const string Keep = "";
        /// <summary>Valor de música de un cuadro que corta la música.</summary>
        public const string Silence = "-";

        public struct Keyframe
        {
            public float duration;
            /// <summary>Keep (vacío o null), Silence o el ID de una pieza del catálogo.</summary>
            public string music;
            /// <summary>ID de un efecto que suena al empezar el cuadro, o vacío.</summary>
            public string fx;

            public Keyframe(float duration, string music = Keep, string fx = "")
            {
                this.duration = duration;
                this.music = music;
                this.fx = fx;
            }
        }

        /// <summary>Lo que suena en un momento: la pieza y en qué segundo de ella.</summary>
        public struct MusicState
        {
            /// <summary>ID de la pieza, o null si no suena música.</summary>
            public string cueId;
            /// <summary>Cuadro donde empezó a sonar esta pieza (-1 si no suena música).</summary>
            public int startKeyframe;
            /// <summary>Segundos desde que empezó a sonar.</summary>
            public float offset;

            public bool HasMusic => cueId != null;
        }

        readonly float[] starts;
        readonly string[] music;   // pieza efectiva en cada cuadro (null = silencio)
        readonly int[] musicStart; // cuadro donde empezó la pieza efectiva (-1 = silencio)
        readonly string[] fx;

        public KeyframeMusicTimeline(IReadOnlyList<Keyframe> keyframes)
        {
            if (keyframes == null) throw new ArgumentNullException(nameof(keyframes));
            int n = keyframes.Count;
            starts = new float[n + 1];
            music = new string[n];
            musicStart = new int[n];
            fx = new string[n];

            string current = null;
            int currentStart = -1;
            for (int i = 0; i < n; i++)
            {
                var k = keyframes[i];
                starts[i + 1] = starts[i] + Math.Max(0f, k.duration);
                if (k.music == Silence)
                {
                    current = null;
                    currentStart = -1;
                }
                else if (!string.IsNullOrEmpty(k.music) && k.music != current)
                {
                    current = k.music;
                    currentStart = i;
                }
                music[i] = current;
                musicStart[i] = currentStart;
                fx[i] = string.IsNullOrEmpty(k.fx) ? null : k.fx;
            }
        }

        public int Count => music.Length;
        public float TotalDuration => starts[Count];

        /// <summary>Segundo en que empieza un cuadro. Con index == Count, el final.</summary>
        public float StartTime(int index) => starts[Clamp(index, 0, Count)];

        /// <summary>Cuadro que se ve en un momento (el último si time pasa del final).</summary>
        public int KeyframeAt(float time)
        {
            if (Count == 0) return -1;
            for (int i = 0; i < Count; i++)
                if (time < starts[i + 1]) return i;
            return Count - 1;
        }

        /// <summary>Pieza que suena en un cuadro, o null.</summary>
        public string MusicOf(int index) => Valid(index) ? music[index] : null;

        /// <summary>Cuadro donde empezó la pieza que suena en este cuadro, o -1.</summary>
        public int MusicStartOf(int index) => Valid(index) ? musicStart[index] : -1;

        /// <summary>Efecto que suena al empezar un cuadro, o null.</summary>
        public string FxOf(int index) => Valid(index) ? fx[index] : null;

        /// <summary>Lo que suena en un momento de la historia.</summary>
        public MusicState StateAt(float time)
        {
            int k = KeyframeAt(time);
            if (k < 0 || music[k] == null)
                return new MusicState { cueId = null, startKeyframe = -1, offset = 0 };
            int start = musicStart[k];
            return new MusicState { cueId = music[k], startKeyframe = start, offset = Math.Max(0f, time - starts[start]) };
        }

        /// <summary>Todas las piezas que usa (música y efectos), sin repetir, en orden de aparición.</summary>
        public List<string> CueIds()
        {
            var ids = new List<string>();
            for (int i = 0; i < Count; i++)
            {
                if (music[i] != null && !ids.Contains(music[i])) ids.Add(music[i]);
                if (fx[i] != null && !ids.Contains(fx[i])) ids.Add(fx[i]);
            }
            return ids;
        }

        bool Valid(int index) => index >= 0 && index < Count;
        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
