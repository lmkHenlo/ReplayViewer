using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>The end of a hole that playing has reached.</summary>
    internal enum Edge { None, End, Start }

    /// <summary>
    /// The clock of the hole that is shown: where it is, and how it plays. It stops at both ends and leaves what happens
    /// then to the viewer. An input that isn't a number, or is infinite, changes nothing.
    /// </summary>
    internal sealed class Transport
    {
        private static readonly float[] Usual = { .25f, .5f, .75f, 1, 1.5f, 2, 4 }, Finer = { .25f, .5f, .75f, 1, 1.25f, 1.5f, 1.75f, 2, 4 };

        /// <summary>From the slowest to the fastest.</summary>
        internal float[] Speeds { get; private set; } = Usual;

        internal bool Playing = true;
        internal bool Reverse;
        private int _speed = Array.IndexOf(Usual, 1);
        private int _length;

        /// <summary>In ticks, from 0 to <see cref="Length"/>.</summary>
        internal double Time { get; private set; }

        /// <summary>In ticks.</summary>
        internal int Length
        {
            get => _length;
            set
            {
                _length = Math.Max(value, 0);
                Move(Time);
            }
        }

        /// <summary>One of <see cref="Speeds"/>. Setting another picks the nearest.</summary>
        internal float Speed
        {
            get => Speeds[_speed];
            set
            {
                if (!float.IsFinite(value))
                    return;
                // Far outside the list, all of it would look equally near.
                value = Math.Min(Math.Max(value, Speeds[0]), Speeds[Speeds.Length - 1]);
                for (int i = 0; i < Speeds.Length; i++)
                    if (Math.Abs(Speeds[i] - value) < Math.Abs(Speed - value))
                        _speed = i;
            }
        }

        /// <summary>
        /// There are two more <see cref="Speeds"/>, between 1x and 2x. The one it plays at stays when this is switched, or else
        /// goes to the nearest, and to the slower of two that are as near.
        /// </summary>
        internal bool HasFinerSpeeds
        {
            get => Speeds == Finer;
            set
            {
                if (value == HasFinerSpeeds)
                    return;
                float now = Speed;
                Speeds = value ? Finer : Usual;
                _speed = 0;
                Speed = now;
            }
        }

        /// <summary>
        /// Plays for this long, and says which end it is at when it was going there: each time, for as long as it stays.
        /// </summary>
        internal Edge Advance(double realSeconds)
        {
            if (!Playing)
                return Edge.None;
            if (double.IsFinite(realSeconds))
                Move(Time + realSeconds * (Reverse ? -Speed : Speed) * Ticks.PerSecond);
            if (Reverse)
                return Time <= 0 ? Edge.Start : Edge.None;
            return Time >= Length ? Edge.End : Edge.None;
        }

        internal void Faster() => _speed = Math.Min(_speed + 1, Speeds.Length - 1);

        internal void Slower() => _speed = Math.Max(_speed - 1, 0);

        internal void ToggleReverse() => Reverse = !Reverse;

        internal void TogglePlay() => Playing = !Playing;

        /// <summary>Goes this many of the replay's seconds ahead, or back when negative.</summary>
        internal void Skip(double seconds)
        {
            if (double.IsFinite(seconds))
                Move(Time + seconds * Ticks.PerSecond);
        }

        /// <summary>Goes to a time, in ticks.</summary>
        internal void Seek(double time)
        {
            if (double.IsFinite(time))
                Move(time);
        }

        private void Move(double time) => Time = Math.Min(Math.Max(time, 0), Length);
    }

    /// <summary>Which hole follows which.</summary>
    internal static class HoleOrder
    {
        /// <summary>The next hole that can be played, or the one before in reverse; null when there is none.</summary>
        internal static int? Next(int hole, bool reverse, IReadOnlyList<bool> playable)
        {
            int step = reverse ? -1 : 1;
            for (int i = hole + step; i >= 0 && i < playable.Count; i += step)
                if (playable[i])
                    return i;
            return null;
        }
    }
}
