using System;
using System.Diagnostics;

namespace ReplayViewer
{
    /// <summary>
    /// The replay's time for every 10 ms of sound that is made. The game's thread says once a frame what the time is, and in
    /// between it goes on by itself, as the picture will. Sound is made a little ahead, so what it asks for is what the picture
    /// shows then. Another speed or direction is a new start. For two threads.
    /// </summary>
    internal sealed class SoundClock
    {
        /// <summary>The ticks in 10 ms.</summary>
        internal const int Step = Ticks.PerSecond * Stretcher.Hop / SoundClip.Rate;
        /// <summary>The picture stands still when nobody says the time for this long, and so does the sound. In seconds, with what it is ahead.</summary>
        private const double Longest = .3;
        // In ticks of real time. More than the first is a jump. Less is made up for by running faster or slower by a hundredth,
        // which nobody hears, from the second on and until the third.
        private const double Jump = .06 * Ticks.PerSecond, Off = .005 * Ticks.PerSecond, Right = .001 * Ticks.PerSecond;
        private const double Haste = Step / 100.0;

        private readonly object _lock = new object();
        private long _stamp;
        private double _time, _newRate;

        // Only for the thread that makes the sound.
        private double _next, _drift;
        private int _haste;

        /// <summary>How fast the replay's time goes by: 1 at normal speed, and below 0 in reverse.</summary>
        internal double Rate { get; private set; }
        /// <summary>It gives out times.</summary>
        internal bool Runs { get; private set; }
        /// <summary>How often it had to begin anew.</summary>
        internal int Starts { get; private set; }

        /// <summary>From the game's thread, every frame.</summary>
        /// <param name="now">By the <see cref="Stopwatch"/>.</param>
        /// <param name="time">The replay's, in ticks.</param>
        /// <param name="rate">How fast it goes on from there, below 0 in reverse, and 0 when it stands still.</param>
        internal void Post(long now, double time, double rate)
        {
            lock (_lock)
                (_stamp, _time, _newRate) = (now, time, rate);
        }

        /// <summary>Whether what was made for a moment isn't what the picture shows then, as somebody has paused, gone on, jumped, or changed the speed or the direction.</summary>
        internal bool IsOff(long heardAt) => TryFind(heardAt, out double time, out double rate) ? !Runs || rate != Rate || Math.Abs(time - _next) > Jump * Math.Abs(rate) : Runs;

        /// <summary>What comes next doesn't go on from what was made last.</summary>
        internal void Stop() => Runs = false;

        /// <summary>The replay's time for the next 10 ms. False for silence.</summary>
        /// <param name="heardAt">When they are played, by the <see cref="Stopwatch"/>.</param>
        /// <param name="isNew">It doesn't go on from the last ones.</param>
        internal bool Next(long heardAt, out double time, out bool isNew)
        {
            isNew = false;
            if (!TryFind(heardAt, out time, out double rate))
                return Runs = false;
            // How far the picture is ahead.
            double off = (time - _next) / rate;
            if (!Runs || rate != Rate || Math.Abs(off) > Jump)
            {
                isNew = Runs = true;
                Rate = rate;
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
            _next += (Step + _haste * Haste) * rate;
            _drift -= _haste * Haste;
            return true;
        }

        private bool TryFind(long heardAt, out double time, out double rate)
        {
            lock (_lock)
            {
                double since = (heardAt - _stamp) / (double)Stopwatch.Frequency;
                rate = _newRate;
                time = _time + since * rate * Ticks.PerSecond;
                return rate != 0 && since < Longest;
            }
        }
    }
}
