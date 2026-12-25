using System;

namespace ReplayViewer
{
    /// <summary>How much of the hole a camera sees, when it isn't as much as the view has by itself. In degrees from top to bottom.</summary>
    internal sealed class Zoom
    {
        private const float Closest = 10, Widest = 100;
        /// <summary>What a camera can see at all. The game's own goes over 100, depending on the player's settings.</summary>
        internal const float Least = 1, Most = 179;
        /// <summary>What one notch of the wheel leaves of it.</summary>
        private const float Notch = .9f;
        /// <summary>Two taps of the key within so many seconds are a double tap.</summary>
        private const double DoubleTap = .3;

        /// <summary>0 for the view's own.</summary>
        private float _fov;
        private double _lastTap = double.NegativeInfinity;

        internal bool IsOn => _fov != 0;

        /// <param name="own">What the view has by itself.</param>
        internal float Of(float own) => IsOn ? _fov : own;

        /// <param name="notches">Of the wheel. Up goes closer.</param>
        internal void Scroll(float notches, float own)
        {
            double to = Of(own) * Math.Pow(Notch, notches);
            if (!double.IsNaN(to))
                _fov = (float)Math.Min(Math.Max(to, Closest), Widest);
        }

        /// <summary>The key goes down. The second time soon after the first, the view has its own again, and this is true.</summary>
        internal bool Tap(double now)
        {
            bool twice = now - _lastTap <= DoubleTap;
            _lastTap = twice ? double.NegativeInfinity : now;
            if (twice)
                Reset();
            return twice;
        }

        /// <summary>Stays at this, whatever the view has.</summary>
        internal void Keep(float fov) => _fov = Math.Min(Math.Max(fov, Least), Most);

        internal void Reset() => _fov = 0;
    }
}
