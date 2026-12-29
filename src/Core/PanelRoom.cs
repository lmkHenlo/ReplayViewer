using System;

namespace ReplayViewer
{
    /// <summary>
    /// What the viewer's panels take up of the screen, for the display beside them: some of it goes out of their way, and names
    /// and texts over heads aren't drawn behind them, or their letters would be seen through what is written there.
    /// </summary>
    internal sealed class PanelRoom
    {
        private readonly Place[] _places = new Place[12];
        private float _scale;

        /// <summary>They are on the screen.</summary>
        internal bool IsTaken { get; private set; }

        /// <summary>Something is there that can be before a name, if only what shows while the panels are hidden.</summary>
        internal bool CanCover { get; private set; }

        /// <summary>Where the wind is, from the top, in the panels' units.</summary>
        internal float WindTop;

        /// <summary>They show now.</summary>
        /// <param name="scale">The pixels to one of their units.</param>
        /// <param name="isAll">False for what stands by itself while the others are hidden. The display doesn't make room for that.</param>
        internal void Take(float scale, bool isAll = true)
        {
            CanCover = true;
            IsTaken = isAll;
            _scale = scale;
        }

        /// <summary>None of them shows any more.</summary>
        internal void Leave()
        {
            CanCover = IsTaken = false;
            Array.Clear(_places, 0, _places.Length);
        }

        /// <param name="number">Which panel it is.</param>
        /// <param name="place">What it covers now. One without any width covers nothing.</param>
        internal void Set(int number, Place place)
        {
            if (number < _places.Length)
                _places[number] = place;
        }

        /// <summary>Whether something would be behind one of them, or touch it.</summary>
        /// <param name="place">In pixels, from the top left of the screen.</param>
        internal bool Covers(Place place)
        {
            if (!CanCover)
                return false;
            foreach (Place one in _places)
                if (one.Width > 0 && place.X <= one.Right * _scale && place.Right >= one.X * _scale && place.Y <= one.Bottom * _scale && place.Bottom >= one.Y * _scale)
                    return true;
            return false;
        }
    }
}
