using System;

namespace ReplayViewer
{
    /// <summary>
    /// What is done to a sound while it is copied, and which part of it is kept. One that goes on by itself has no end of its
    /// own, and may change while it plays. All of its times are in samples from when the sound begins.
    /// </summary>
    internal sealed class SoundScript : IEquatable<SoundScript>
    {
        /// <summary>The first sample that is kept, and how many are, at most.</summary>
        internal readonly int From, Length;
        /// <summary>When the sound is told to end, or below 0 when nobody does.</summary>
        internal readonly int Stop;
        /// <summary>The copy goes round, for as long as anybody wants.</summary>
        internal readonly bool GoesRound;
        /// <summary>The sound whose settings it follows, or null when they stay as they are. Then it's a copy for that sound alone.</summary>
        internal readonly Sound Of;
        /// <summary>When the first sample is, in the hole's time. Only for one that follows a sound.</summary>
        internal readonly int Begin;

        internal SoundScript(int from, int length, int stop = -1, bool goesRound = false, Sound of = null, int begin = 0)
        {
            From = from;
            Length = length;
            Stop = stop;
            GoesRound = goesRound;
            Of = of;
            Begin = begin;
        }

        /// <summary>A setting's value at a sample, for one that follows a sound.</summary>
        internal float ValueAt(in SoundAbout.Setting setting, int sample)
        {
            SoundValueTrack values = Of.Value(setting.Node);
            return setting.Clean(values == null || values.Count == 0 ? setting.First : values.At(TimeOf(sample)));
        }

        /// <summary>The hole's time of a sample, in ticks.</summary>
        internal int TimeOf(int sample) => Begin + (int)((long)sample * Ticks.PerSecond / SoundClip.Rate);

        public bool Equals(SoundScript other) =>
            other != null && From == other.From && Length == other.Length && Stop == other.Stop && GoesRound == other.GoesRound && ReferenceEquals(Of, other.Of) && Begin == other.Begin;

        public override bool Equals(object other) => Equals(other as SoundScript);

        public override int GetHashCode() => unchecked((((From * 31 + Length) * 31 + Stop) * 31 + Begin) * 31 + (Of?.Id ?? 0) + (GoesRound ? 1 : 0));
    }
}
