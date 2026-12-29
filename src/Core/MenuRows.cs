using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>An open menu: which of its rows are seen when they don't all fit, and where.</summary>
    internal sealed class MenuRows
    {
        /// <summary>What a place on the screen hits when it isn't the number of a row.</summary>
        internal const int Edge = -1, Outside = -2;

        /// <summary>How many there are, and how many are seen at once.</summary>
        private readonly int _count, _seen;

        /// <summary>All of the menu.</summary>
        internal readonly Place Box;
        /// <summary>The first that is seen, and the one after the last.</summary>
        internal int First { get; private set; }
        internal int End => First + _seen;

        /// <param name="chosen">The one that is in use, which is in view at first. Below 0 for none.</param>
        /// <param name="limit">Where it has to end at the latest.</param>
        internal MenuRows(int count, int chosen, float x, float top, float width, float limit)
        {
            _count = count;
            int fit = Math.Min(Math.Max((int)((limit - top - 2 * ViewerLook.MenuEdge) / ViewerLook.MenuRow), 1), count);
            Box = new Place(x, top, width, fit * ViewerLook.MenuRow + 2 * ViewerLook.MenuEdge);
            _seen = fit;
            Scroll(chosen - fit / 2);
        }

        /// <summary>One that opens upward, with room for all of its rows.</summary>
        internal static MenuRows Above(int count, int chosen, float x, float bottom, float width)
        {
            float high = count * ViewerLook.MenuRow + 2 * ViewerLook.MenuEdge;
            return new MenuRows(count, chosen, x, bottom - high, width, bottom);
        }

        internal void Scroll(int rows) => First = Math.Min(Math.Max(First + rows, 0), _count - _seen);

        /// <summary>One that is seen.</summary>
        internal Place PlaceOf(int row) =>
            new Place(Box.X + ViewerLook.MenuEdge, Box.Y + ViewerLook.MenuEdge + (row - First) * ViewerLook.MenuRow, Box.Width - 2 * ViewerLook.MenuEdge, ViewerLook.MenuRow);

        /// <summary>The number of the row at a place, or one of the constants.</summary>
        internal int At(Vector2 at)
        {
            if (!Box.Contains(at))
                return Outside;
            float y = at.y - Box.Y - ViewerLook.MenuEdge;
            int row = First + (int)(y / ViewerLook.MenuRow);
            return y >= 0 && row < First + _seen ? row : Edge;
        }
    }
}
