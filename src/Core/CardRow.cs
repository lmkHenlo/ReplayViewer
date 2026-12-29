using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The players along the top: which of them are seen when they don't all fit, and where. Only whole ones are shown, and then
    /// there is an arrow at each end.
    /// </summary>
    internal sealed class CardRow
    {
        /// <summary>What a place on the screen hits when it isn't the number of a player.</summary>
        internal const int Nothing = -1, Between = -2, Before = -3, After = -4;

        private const float Step = ViewerLook.CardWidth + ViewerLook.CardGap, ArrowRoom = ViewerLook.ArrowWidth + ViewerLook.CardGap;

        private int _count, _fit;

        /// <summary>The first that is seen, and the one after the last.</summary>
        internal int First { get; private set; }
        internal int End => Math.Min(First + _fit, _count);

        /// <summary>There are more than fit.</summary>
        internal bool HasArrows => _count > _fit;
        internal Place ArrowBefore => Arrow(ViewerLook.RowLeft);
        internal Place ArrowAfter => Arrow(Left + _fit * Step);

        private float Left => ViewerLook.RowLeft + (HasArrows ? ArrowRoom : 0);

        /// <summary>All of it that is on the screen.</summary>
        internal Place All => _count == 0 ? default : new Place(ViewerLook.RowLeft, ViewerLook.RowTop, EndOf(_count, _fit) - ViewerLook.RowLeft, ViewerLook.CardHeight);

        private static Place Arrow(float x) => new Place(x, ViewerLook.RowTop, ViewerLook.ArrowWidth, ViewerLook.CardHeight);

        /// <summary>Where the row ends on a screen so wide.</summary>
        internal static float EndOf(int count, float width) => EndOf(count, Fit(count, width));

        private static float EndOf(int count, int fit) =>
            count > fit ? ViewerLook.RowLeft + 2 * ArrowRoom + fit * Step - ViewerLook.CardGap : ViewerLook.RowLeft + Math.Max(count * Step - ViewerLook.CardGap, 0);

        private static int Fit(int count, float width)
        {
            float room = ViewerLook.RowRight(width) - ViewerLook.RowLeft + ViewerLook.CardGap;
            return count * Step <= room ? count : Math.Max((int)((room - 2 * ArrowRoom) / Step), 1);
        }

        /// <summary>It stays where it is as far as that goes.</summary>
        internal void Lay(int count, float width)
        {
            _count = count;
            _fit = Fit(count, width);
            Scroll(0);
        }

        /// <summary>One that is seen.</summary>
        internal Place PlaceOf(int card) => new Place(Left + (card - First) * Step, ViewerLook.RowTop, ViewerLook.CardWidth, ViewerLook.CardHeight);

        /// <summary>The next ones, or those before.</summary>
        internal void Page(bool on) => Scroll(on ? _fit : -_fit);

        // No later than it takes to see the last one, so that no room is left free.
        internal void Scroll(int cards) => First = (int)Math.Max(Math.Min((long)First + cards, _count - _fit), 0);

        /// <summary>Goes no further than it takes to see a player.</summary>
        internal void Reveal(int card)
        {
            if (card >= 0 && card < _count)
                Scroll(Math.Min(card - First, 0) + Math.Max(card - End + 1, 0));
        }

        /// <summary>The number of the player whose card is at a place, or one of the constants.</summary>
        internal int At(Vector2 at)
        {
            if (!All.Contains(at))
                return Nothing;
            if (HasArrows && ArrowBefore.Contains(at))
                return Before;
            if (HasArrows && ArrowAfter.Contains(at))
                return After;
            float x = at.x - Left;
            return x < 0 || x >= _fit * Step || x % Step >= ViewerLook.CardWidth ? Between : First + (int)(x / Step);
        }
    }
}
