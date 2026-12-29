using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>An open menu: which of its rows are seen when they don't all fit, and where.</summary>
    internal sealed class MenuRows
    {
        /// <summary>What a place on the screen hits when it isn't the number of a row.</summary>
        internal const int Edge = -1, Outside = -2;

        private readonly int _count;
        /// <summary>How many rows there is room for. When that isn't all of them there is half a one in it, which shows that the menu goes on.</summary>
        private readonly float _room;
        /// <summary>How many rows it is scrolled by.</summary>
        private int _by;

        /// <summary>All of the menu.</summary>
        internal readonly Place Box;
        /// <summary>The first of which something is seen, and the one after the last.</summary>
        internal int First => (int)Before;
        internal int End => Math.Min((int)Math.Ceiling(Before + _room), _count);

        /// <summary>How many rows are above what is seen. At the end of the menu the last row is there as a whole, and the first is cut instead.</summary>
        private float Before => Math.Min(_by, _count - _room);

        /// <param name="chosen">The one that is in use, which is in view at first. Below 0 for none.</param>
        /// <param name="limit">Where it has to end at the latest.</param>
        internal MenuRows(int count, int chosen, float x, float top, float width, float limit)
        {
            _count = count;
            // A little more, for what rounding takes away.
            float fit = (limit - top - 2 * ViewerLook.MenuEdge) / ViewerLook.MenuRow + .01f;
            _room = fit >= count ? count : Math.Min(Math.Max((int)(fit - .5f), 1) + .5f, count);
            Box = new Place(x, top, width, _room * ViewerLook.MenuRow + 2 * ViewerLook.MenuEdge);
            Scroll(chosen - (int)_room / 2);
        }

        /// <summary>One that opens upward, with room for all of its rows.</summary>
        internal static MenuRows Above(int count, int chosen, float x, float bottom, float width)
        {
            float high = count * ViewerLook.MenuRow + 2 * ViewerLook.MenuEdge;
            return new MenuRows(count, chosen, x, bottom - high, width, bottom);
        }

        internal void Scroll(int rows) => _by = Math.Min(Math.Max(_by + rows, 0), (int)Math.Ceiling(_count - _room));

        /// <summary>One that is seen. What of it is outside of <see cref="Inside"/> is to be cut off.</summary>
        internal Place PlaceOf(int row) =>
            new Place(Box.X + ViewerLook.MenuEdge, Box.Y + ViewerLook.MenuEdge + (row - Before) * ViewerLook.MenuRow, Box.Width - 2 * ViewerLook.MenuEdge, ViewerLook.MenuRow);

        /// <summary>Where the rows are.</summary>
        internal Place Inside => Box.Inside(ViewerLook.MenuEdge);

        /// <summary>The number of the row at a place, or one of the constants.</summary>
        internal int At(Vector2 at)
        {
            if (!Box.Contains(at))
                return Outside;
            float y = at.y - Inside.Y;
            return y >= 0 && y < Inside.Height ? (int)(Before + y / ViewerLook.MenuRow) : Edge;
        }
    }
}
