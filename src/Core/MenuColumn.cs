using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>One button of the main menu's column: how far down its middle is, and how wide it is.</summary>
    internal readonly struct Slot
    {
        internal readonly float Y, Width;

        internal Slot(float y, float width)
        {
            Y = y;
            Width = width;
        }
    }

    /// <summary>
    /// Fits more buttons into the main menu's column. Its first and its last stay where the game has them, those in between
    /// are as far from each other as all others, and their widths follow the game's curve. When there is more room above the
    /// first, it goes up into it.
    /// </summary>
    internal sealed class MenuColumn
    {
        /// <summary>How high each button is, and what is free between two.</summary>
        internal readonly float Height, Gap;
        private readonly Slot[] _slots;

        internal IReadOnlyList<Slot> Slots => _slots;

        /// <param name="slots">Of the same height, one below the other.</param>
        internal MenuColumn(Slot[] slots, float height, float gap)
        {
            _slots = slots;
            Height = height;
            Gap = gap;
        }

        /// <summary>
        /// The same column with another number of buttons. The last one stays where it is, and no button is higher than it was.
        /// </summary>
        /// <param name="room">How much more there is above the first button now. Less than nothing when there is less.</param>
        internal MenuColumn With(int count, float room = 0)
        {
            int had = _slots.Length;
            float pitch = Height + Gap;
            var slots = new Slot[count];
            // One alone has no curve and nothing to be squeezed into, so the others go below it.
            if (had < 2)
            {
                for (int i = 0; i < count; i++)
                    slots[i] = new Slot((had == 0 ? 0 : _slots[0].Y) + i * pitch, had == 0 ? 0 : _slots[0].Width);
                return new MenuColumn(slots, Height, Gap);
            }
            float first = _slots[0].Y, last = _slots[had - 1].Y, top = first - room;
            if (count <= had && top <= first)
            {
                Array.Copy(_slots, slots, count);
                return new MenuColumn(slots, Height, Gap);
            }
            float size = count < 2 ? 1 : Math.Min((last - top) / (count - 1) / pitch, 1);
            if (count <= had)
                last = top + (count - 1) * pitch * size;
            for (int i = 0; i < count; i++)
            {
                float y = size < 1 ? top + (last - top) * i / (count - 1) : last - (count - 1 - i) * pitch;
                slots[i] = new Slot(y, WidthAt(y));
            }
            return new MenuColumn(slots, Height * size, Gap * size);
        }

        /// <summary>On the curve, which goes on straight beyond its ends.</summary>
        private float WidthAt(float y)
        {
            int before = 0;
            while (before < _slots.Length - 2 && y >= _slots[before + 1].Y)
                before++;
            Slot a = _slots[before], b = _slots[before + 1];
            return a.Width + (b.Width - a.Width) * (y - a.Y) / (b.Y - a.Y);
        }

        /// <summary>How big it all is next to the game's, from 0 to 1. The texts shrink with the buttons.</summary>
        internal float SizeNextTo(MenuColumn game) => Height / game.Height;

        /// <summary>
        /// How much more has to be free right above the first button, so that all of them are where they should be. That goes for
        /// a layout that puts everything below each other, in the middle of what its padding leaves.
        /// </summary>
        /// <param name="gaps">How many gaps there are above it that shrink as well.</param>
        /// <param name="room">The same as in <see cref="With"/>.</param>
        internal float MoreAbove(MenuColumn game, int gaps, float room) =>
            _slots[0].Y - Height / 2 - (game._slots[0].Y - game.Height / 2) + room + gaps * (game.Gap - Gap);

        /// <summary>How much more has to be free below the last one, so that what is above the buttons stays where it is.</summary>
        internal float MoreBelow(MenuColumn game) =>
            game._slots[game._slots.Length - 1].Y + game.Height / 2 - (_slots[_slots.Length - 1].Y + Height / 2);
    }
}
