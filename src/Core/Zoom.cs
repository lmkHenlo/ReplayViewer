using System;

namespace ReplayViewer
{
    /// <summary>How much of the hole a camera sees, when it isn't as much as the view has by itself. In degrees from top to bottom.</summary>
    internal sealed class Zoom
    {
        private const float Closest = 10;
        /// <summary>How far the wheel goes out, unless it is told otherwise.</summary>
        internal const float Widest = 100;
        /// <summary>What a camera can see at all. The game's own goes over 100, depending on the player's settings.</summary>
        internal const float Least = 1, Most = 179;
        /// <summary>What one notch of the wheel leaves of it.</summary>
        private const float Notch = .9f;
        /// <summary>A smooth zoom has hardly anything left to go after the time that it is said to take: about so many parts of it.</summary>
        private const float Parts = 4;
        /// <summary>What is left of its way then isn't seen any more.</summary>
        private const double Unseen = 1e-4;
        /// <summary>Two taps of the key within so many seconds are a double tap.</summary>
        private const double DoubleTap = .3;

        /// <summary>Where it goes, or 0 for the view's own.</summary>
        private float _fov;
        /// <summary>How far it still has to go there: what is seen is so many times as wide, as a logarithm.</summary>
        private double _left;
        private double _lastTap = double.NegativeInfinity;

        internal bool IsOn => _fov != 0;

        /// <param name="own">What the view has by itself.</param>
        internal float Of(float own)
        {
            float to = IsOn ? _fov : own;
            return _left == 0 ? to : (float)Math.Min(Math.Max(to * Math.Exp(_left), Least), Most);
        }

        /// <param name="notches">Of the wheel. Up goes closer.</param>
        /// <param name="shown">What is seen now.</param>
        /// <param name="widest">How far out it goes at most. From further out it only goes closer.</param>
        internal void Scroll(float notches, float shown, float widest = Widest)
        {
            float from = IsOn ? _fov : shown;
            double to = from * Math.Pow(Notch, notches);
            if (!double.IsNaN(to))
                GoTo((float)Math.Min(Math.Max(to, Closest), Math.Max(widest, from)), IsOn ? Of(_fov) : shown);
        }

        /// <summary>What is further out than this comes in as far.</summary>
        /// <param name="own">What the view has by itself.</param>
        internal void Limit(float own, float widest)
        {
            if ((IsOn ? _fov : own) > widest)
                GoTo(widest, Of(own));
        }

        private void GoTo(float fov, float shown)
        {
            _left = Math.Log(shown / fov);
            _fov = fov;
        }

        /// <summary>To be called every frame, before it is asked for what is seen.</summary>
        /// <param name="smoothness">In about so many seconds it is where it goes to. 0 for at once.</param>
        internal void Pass(float realSeconds, float smoothness)
        {
            if (_left == 0)
                return;
            _left *= smoothness > 0 ? Math.Exp(-realSeconds * Parts / smoothness) : 0;
            // Written so that a number that is none ends it.
            if (!(Math.Abs(_left) > Unseen))
                _left = 0;
        }

        /// <summary>The key goes down. The second time soon after the first, it goes back to the view's own, and this is true.</summary>
        /// <param name="own">What the view has by itself.</param>
        /// <param name="widest">Where it goes instead when that is further out.</param>
        internal bool Tap(double now, float own, float widest = Most)
        {
            bool twice = now - _lastTap <= DoubleTap;
            _lastTap = twice ? double.NegativeInfinity : now;
            if (!twice || !IsOn)
                return twice;
            GoTo(Math.Min(own, widest), Of(own));
            if (own <= widest)
                _fov = 0;
            return true;
        }

        /// <summary>Stays at this, whatever the view has.</summary>
        internal void Keep(float fov)
        {
            _fov = Math.Min(Math.Max(fov, Least), Most);
            _left = 0;
        }

        /// <summary>The view has its own at once.</summary>
        internal void Reset()
        {
            _fov = 0;
            _left = 0;
        }
    }
}
