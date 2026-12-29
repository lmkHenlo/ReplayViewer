using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The players along the top: which of them are seen when they don't all fit, and where. Only whole ones are shown, with an
    /// arrow at each side that has more.
    /// </summary>
    internal sealed class CardRow
    {
        /// <summary>What a place on the screen hits when it isn't the number of a player.</summary>
        internal const int Nothing = -1, Between = -2, Before = -3, After = -4;

        private const float ArrowRoom = ViewerLook.ArrowWidth + ViewerLook.CardGap;

        private float[] _widths = Array.Empty<float>();
        private float _room;

        /// <summary>The first that is seen, and the one after the last.</summary>
        internal int First { get; private set; }
        internal int End { get; private set; }

        internal Place? ArrowBefore => First > 0 ? Arrow(ViewerLook.RowLeft) : (Place?)null;
        internal Place? ArrowAfter => End < _widths.Length ? Arrow(PlaceOf(End - 1).Right + ViewerLook.CardGap) : (Place?)null;

        private static Place Arrow(float x) => new Place(x, ViewerLook.RowTop, ViewerLook.ArrowWidth, ViewerLook.CardHeight);

        /// <summary>It stays where it is as far as that goes.</summary>
        /// <param name="widths">Of all the cards. It is kept.</param>
        /// <param name="room">Where the row has to end.</param>
        internal void Lay(float[] widths, float room)
        {
            _widths = widths;
            _room = room;
            Begin(First);
        }

        /// <summary>One that is seen.</summary>
        internal Place PlaceOf(int card)
        {
            float x = Left(First);
            for (int i = First; i < card; i++)
                x += _widths[i] + ViewerLook.CardGap;
            return new Place(x, ViewerLook.RowTop, _widths[card], ViewerLook.CardHeight);
        }

        /// <summary>The next ones, or those before.</summary>
        internal void Page(bool on)
        {
            if (on)
                Begin(End);
            else if (First > 0)
            {
                int first = First - 1;
                while (first > 0 && EndFrom(first - 1) >= First)
                    first--;
                Begin(first);
            }
        }

        internal void Scroll(int cards) => Begin((int)Math.Min(Math.Max((long)First + cards, 0), _widths.Length));

        /// <summary>Goes no further than it takes to see a player.</summary>
        internal void Reveal(int card)
        {
            if (card < 0 || card >= _widths.Length)
                return;
            int first = Math.Min(First, card);
            while (EndFrom(first) <= card)
                first++;
            Begin(first);
        }

        /// <summary>The number of the player whose card is at a place, or one of the constants.</summary>
        internal int At(Vector2 at)
        {
            if (End == 0 || at.y < ViewerLook.RowTop || at.y >= ViewerLook.RowTop + ViewerLook.CardHeight || at.x < ViewerLook.RowLeft)
                return Nothing;
            if (ArrowBefore?.Contains(at) == true)
                return Before;
            float x = Left(First);
            for (int i = First; i < End; i++)
            {
                if (at.x < x)
                    return Between;
                x += _widths[i];
                if (at.x < x)
                    return i;
                x += ViewerLook.CardGap;
            }
            if (End == _widths.Length)
                return Nothing;
            return at.x < x ? Between : at.x < x + ViewerLook.ArrowWidth ? After : Nothing;
        }

        private static float Left(int first) => ViewerLook.RowLeft + (first > 0 ? ArrowRoom : 0);

        /// <summary>The one after the last that fits when a player is the first. One always does.</summary>
        private int EndFrom(int first)
        {
            float x = Left(first);
            for (int i = first; i < _widths.Length; i++)
            {
                if (x + _widths[i] > _room - (i < _widths.Length - 1 ? ArrowRoom : 0))
                    return Math.Max(i, first + 1);
                x += _widths[i] + ViewerLook.CardGap;
            }
            return _widths.Length;
        }

        private void Begin(int first)
        {
            // No later than it takes to see the last one, so that no room is left free.
            int last = Math.Max(_widths.Length - 1, 0);
            while (last > 0 && EndFrom(last - 1) == _widths.Length)
                last--;
            First = Math.Min(Math.Max(first, 0), last);
            End = EndFrom(First);
        }
    }
}
