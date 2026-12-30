using System;

namespace ReplayViewer
{
    /// <summary>
    /// Keeps count of a looping buffer that is written a little ahead of where it is played: how much to write now, when what is
    /// written will be heard, and how often the writing came too late.
    /// </summary>
    internal sealed class SoundFeed
    {
        /// <summary>The engine plays on in blocks. When it seems to be this much behind, in seconds, it stood still.</summary>
        private const double Stood = .04;
        /// <summary>How far the engine's clock and the computer's can go apart: more than they ever do.</summary>
        private const double Apart = .0005;

        private readonly int _length, _hop, _ahead;
        private int _position;
        /// <summary>When its first sample was played, in seconds, had it played on evenly ever since.</summary>
        private double _began = double.NaN, _last;

        /// <param name="length">Of the buffer in samples, a multiple of the hop.</param>
        /// <param name="ahead">How many samples to keep ready.</param>
        internal SoundFeed(int length, int hop, int ahead)
        {
            if (length % hop != 0 || ahead + hop >= length)
                throw new ArgumentException("The buffer doesn't fit.");
            _length = length;
            _hop = hop;
            _ahead = ahead;
        }

        internal long Written { get; private set; }
        internal long Played { get; private set; }
        /// <summary>How often it played on past what was written.</summary>
        internal int Gaps { get; private set; }
        /// <summary>The fewest samples that were still ready.</summary>
        internal long Least { get; private set; } = long.MaxValue;
        /// <summary>Where the next hop goes.</summary>
        internal int WriteAt => (int)(Written % _length);
        internal bool IsDue => Written - Played < _ahead;

        /// <summary>When the next hop will be played, in seconds.</summary>
        internal double NextAt => _began + Written / (double)SoundClip.Rate;

        /// <param name="position">Where it plays now, in samples within the buffer.</param>
        /// <param name="now">In seconds, by any clock.</param>
        internal void Look(int position, double now)
        {
            double since = double.IsNaN(_began) ? 0 : now - _last;
            int moved = (position - _position + _length) % _length;
            _position = position;
            // It can have gone all the way around while nobody looked.
            Played += moved + _length * (long)Math.Max(0, Math.Round((since * SoundClip.Rate - moved) / _length));
            _last = now;
            // The place moves on in steps, and right after one it is true. So the earliest beginning is the right one.
            double began = now - Played / (double)SoundClip.Rate;
            _began = double.IsNaN(_began) || began - _began > Stood ? began : Math.Min(began, _began + since * Apart);
            if (Written > 0)
                Least = Math.Min(Least, Math.Max(0, Written - Played));
            if (Played > Written)
            {
                Gaps++;
                // On from the next hop that hasn't been reached.
                Written = (Played / _hop + 1) * _hop;
            }
        }

        internal void Wrote() => Written += _hop;

        /// <summary>What was written and isn't about to be played is written again. Says how many hops that are.</summary>
        /// <param name="guard">How many samples after the place that plays are left alone.</param>
        internal int TakeBack(int guard)
        {
            long from = (Played + guard + _hop - 1) / _hop * _hop;
            if (from >= Written)
                return 0;
            int back = (int)((Written - from) / _hop);
            Written = from;
            return back;
        }
    }
}
