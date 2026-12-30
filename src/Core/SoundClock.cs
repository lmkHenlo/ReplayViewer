using System;
using System.Diagnostics;

namespace ReplayViewer
{
    /// <summary>
    /// The replay's time for every 10 ms of sound that is made. The game's thread says once a frame what the time is, and in
    /// between it goes on by itself, as the picture will. Sound is made a little ahead, so what it asks for is what the picture
    /// shows then. For now it only runs forward at normal speed. For two threads.
    /// </summary>
    internal sealed class SoundClock
    {
        /// <summary>The ticks in 10 ms.</summary>
        internal const int Step = Ticks.PerSecond * Stretcher.Hop / SoundClip.Rate;
        /// <summary>The picture stands still when nobody says the time for this long, and so does the sound. In seconds, with what it is ahead.</summary>
        private const double Longest = .3;
        // In ticks. More than the first is a jump. Less is made up for by running faster or slower by a hundredth, which nobody
        // hears, from the second on and until the third.
        private const double Jump = .06 * Ticks.PerSecond, Off = .005 * Ticks.PerSecond, Right = .001 * Ticks.PerSecond;
        private const double Haste = Step / 100.0;

        private readonly object _lock = new object();
        private long _stamp;
        private double _time;
        private bool _plays;

        // Only for the thread that makes the sound.
        private double _next, _drift;
        private int _haste;

        /// <summary>It gives out times.</summary>
        internal bool Runs { get; private set; }
        /// <summary>How often it had to begin anew.</summary>
        internal int Starts { get; private set; }

        /// <summary>From the game's thread, every frame.</summary>
        /// <param name="now">By the <see cref="Stopwatch"/>.</param>
        /// <param name="time">The replay's, in ticks.</param>
        internal void Post(long now, double time, bool plays)
        {
            lock (_lock)
                (_stamp, _time, _plays) = (now, time, plays);
        }

        /// <summary>Whether what was made for a moment isn't what the picture shows then, as somebody has paused, gone on or jumped.</summary>
        internal bool IsOff(long heardAt) => TryFind(heardAt, out double time) ? !Runs || Math.Abs(time - _next) > Jump : Runs;

        /// <summary>What comes next doesn't go on from what was made last.</summary>
        internal void Stop() => Runs = false;

        /// <summary>The replay's time for the next 10 ms. False for silence.</summary>
        /// <param name="heardAt">When they are played, by the <see cref="Stopwatch"/>.</param>
        /// <param name="isNew">It doesn't go on from the last ones.</param>
        internal bool Next(long heardAt, out double time, out bool isNew)
        {
            isNew = false;
            if (!TryFind(heardAt, out time))
                return Runs = false;
            double off = time - _next;
            if (!Runs || Math.Abs(off) > Jump)
            {
                isNew = Runs = true;
                Starts++;
                _drift = _haste = 0;
                _next = time;
            }
            else
            {
                // Frames don't come on the dot, so only what stays counts.
                _drift += (off - _drift) / 20;
                if (Math.Abs(_drift) > Off)
                    _haste = Math.Sign(_drift);
                else if (Math.Abs(_drift) < Right)
                    _haste = 0;
            }
            time = _next;
            _next += Step + _haste * Haste;
            _drift -= _haste * Haste;
            return true;
        }

        private bool TryFind(long heardAt, out double time)
        {
            lock (_lock)
            {
                double since = (heardAt - _stamp) / (double)Stopwatch.Frequency;
                time = _time + since * Ticks.PerSecond;
                return _plays && since < Longest;
            }
        }
    }
}
