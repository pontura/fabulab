using System;
using System.Collections.Generic;

namespace Yaguar.MidiMusic.Core
{
    /// <summary>
    /// Lo que se guarda en una historia o un juego para reproducir una pieza del catálogo:
    /// el ID más los parámetros elegidos por el usuario. Nunca audio.
    /// </summary>
    [Serializable]
    public class MidiCue
    {
        public string cueId;
        public bool loop = true;
        public float volume = 1f;
        public float speed = 1f;
        public int transpose;
        public float fadeIn;
        /// <summary>Segundos dentro del MIDI desde donde empezar.</summary>
        public float startTime;
        public List<int> mutedTracks = new List<int>();
        public List<ProgramOverride> programOverrides = new List<ProgramOverride>();

        public MidiCue() { }

        public MidiCue(string cueId, bool loop = true, float volume = 1f)
        {
            this.cueId = cueId;
            this.loop = loop;
            this.volume = volume;
        }

        public MidiCue Clone()
        {
            var c = (MidiCue)MemberwiseClone();
            c.mutedTracks = new List<int>(mutedTracks ?? new List<int>());
            c.programOverrides = new List<ProgramOverride>(programOverrides ?? new List<ProgramOverride>());
            return c;
        }
    }

    [Serializable]
    public struct ProgramOverride
    {
        public int channel;
        public int program;

        public ProgramOverride(int channel, int program)
        {
            this.channel = channel;
            this.program = program;
        }
    }
}
