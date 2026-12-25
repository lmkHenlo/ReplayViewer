using System;

namespace ReplayViewer
{
    internal enum EaseKind { In, Out }

    /// <summary>How long something takes to come or go on the screen, and whether it speeds up or slows down.</summary>
    internal readonly struct Ease
    {
        internal readonly int Length;
        private readonly EaseKind _kind;

        internal Ease(float seconds, EaseKind kind)
        {
            Length = Ticks.From(Math.Min(Math.Max(seconds, 0), 60));
            _kind = kind;
        }

        /// <summary>How much of it is done after so many ticks, from 0 to 1.</summary>
        internal float After(int ticks)
        {
            if (ticks >= Length)
                return 1;
            if (ticks <= 0)
                return 0;
            float done = ticks / (float)Length;
            return _kind == EaseKind.In ? done * done : 1 - (1 - done) * (1 - done);
        }
    }

    /// <summary>
    /// The little animations of the game's display as plain functions of what was saved and a time: how far each is depends
    /// only on how long ago something changed, so they are the same forward, in reverse and after a jump.
    /// </summary>
    internal static class Eased
    {
        /// <summary>For a switch: any number but 0.</summary>
        internal const int On = int.MinValue;
        /// <summary>
        /// A change can come before the last one is done. So many are looked at, one after the other; a file can hold more, and
        /// what came before them doesn't show.
        /// </summary>
        private const int MostChanges = 8;
        /// <summary>The most samples that a sum goes through. A charge has a few hundred.</summary>
        private const int MostSamples = 2000;

        /// <summary>Seconds since a value last changed. Endless when it has been so from the start.</summary>
        internal static float Since(NumberTrack track, int time)
        {
            int at = track == null ? -1 : track.Find(time);
            return at <= 0 ? float.PositiveInfinity : Seconds(time - track.Times[at]);
        }

        internal static float Seconds(int ticks) => ticks / (float)Ticks.PerSecond;

        /// <summary>
        /// How much of something is there, from 0 to 1, that comes when a value turns to <paramref name="on"/> and goes when it
        /// turns to another.
        /// </summary>
        internal static float Switch(NumberTrack track, int time, int on, in Ease up, in Ease down)
        {
            int at = track == null ? -1 : track.Find(time);
            return at < 0 ? 0 : Switch(track, at, time, on, up, down, MostChanges);
        }

        private static float Switch(NumberTrack track, int at, int time, int on, in Ease up, in Ease down, int changes)
        {
            bool isOn = Is(track.Values[at], on);
            Ease ease = isOn ? up : down;
            // Back to where it turned, or to where that no longer matters.
            while (at > 0 && Is(track.Values[at - 1], on) == isOn && time - track.Times[at] < ease.Length)
                at--;
            int goal = isOn ? 1 : 0, passed = time - track.Times[at];
            if (at == 0 || changes == 0 || passed >= ease.Length)
                return goal;
            float from = Switch(track, at - 1, track.Times[at], on, up, down, changes - 1);
            return from + (goal - from) * ease.After(passed);
        }

        private static bool Is(float value, int on) => on == On ? value != 0 : value == on;

        /// <summary>Where a pointer is that goes after a value, faster the further it is away: by so much of the rest a second.</summary>
        internal static float Follow(NumberTrack track, int time, float rate)
        {
            int last = track == null ? -1 : track.Find(time);
            if (last < 0)
                return 0;
            // What is longer ago than this shows no more.
            int first = last, enough = Ticks.From(8 / rate);
            while (first > 0 && last - first < MostSamples && time - track.Times[first] < enough)
                first--;
            float at = track.Values[first];
            for (int i = first; i <= last; i++)
            {
                int until = i == last ? time : track.Times[i + 1];
                at = track.Values[i] + (at - track.Values[i]) * (float)Math.Exp(-rate * Seconds(until - track.Times[i]));
            }
            return at;
        }

        /// <summary>
        /// The seconds from one time to another, each counting for the square of a value from 0 to 1. For what turns faster the
        /// higher the value is: that way its angle depends on the time alone.
        /// </summary>
        internal static float AreaOfSquares(NumberTrack track, int from, int to)
        {
            int at = track == null ? -1 : track.Find(to);
            float area = 0;
            for (int left = MostSamples; at >= 0 && to > from && left > 0; at--, left--)
            {
                int start = Math.Max(track.Times[at], from);
                float value = Square(track.Values[at]);
                if (at + 1 < track.Count)
                {
                    // It moves on to the next sample just before that one.
                    int next = track.Times[at + 1], moves = next - Stretch.Moving(track.Times[at], next, Stretch.CameraInterval);
                    int since = Math.Max(moves, start);
                    if (to > since)
                    {
                        float a = Square(track.At(since, Stretch.CameraInterval)), b = Square(track.At(to, Stretch.CameraInterval));
                        area += (a + b) / 2 * Seconds(to - since);
                        to = since;
                    }
                }
                area += value * Seconds(to - start);
                to = start;
            }
            return area;
        }

        private static float Square(float value)
        {
            value = Math.Min(Math.Max(value, 0), 1);
            return value * value;
        }

        /// <summary>The same for something that goes up in so many seconds while a switch is on, and down again while it is off.</summary>
        internal static float AreaOfRamp(NumberTrack track, int from, int to, float seconds)
        {
            int last = track == null ? -1 : track.Find(to), at = last;
            if (last < 0 || seconds <= 0)
                return 0;
            while (at > 0 && last - at < MostSamples && track.Times[at] > from)
                at--;
            float height = Is(track.Values[at], On) ? 1 : 0, area = 0;
            for (; at <= last; at++)
            {
                int until = at == last ? to : track.Times[at + 1];
                float time = Seconds(until - Math.Max(track.Times[at], from));
                int goal = Is(track.Values[at], On) ? 1 : 0;
                float moves = Math.Min(Math.Abs(goal - height) * seconds, Math.Max(time, 0)), end = height + Math.Sign(goal - height) * moves / seconds;
                area += (height + end) / 2 * moves + end * (Math.Max(time, 0) - moves);
                height = end;
            }
            return area;
        }
    }
}
