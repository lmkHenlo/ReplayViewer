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
    /// are as far from each other as all others, and their widths follow the game's curve.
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

        /// <summary>The same column with another number of buttons. It never gets longer, and no button higher than it was.</summary>
        internal MenuColumn With(int count)
        {
            int had = _slots.Length;
            float pitch = Height + Gap;
            var slots = new Slot[count];
            if (count <= had)
            {
                Array.Copy(_slots, slots, count);
                return new MenuColumn(slots, Height, Gap);
            }
            // One alone has no curve and nothing to be squeezed into, so the others go below it.
            if (had < 2)
            {
                for (int i = 0; i < count; i++)
                    slots[i] = new Slot((had == 0 ? 0 : _slots[0].Y) + i * pitch, had == 0 ? 0 : _slots[0].Width);
                return new MenuColumn(slots, Height, Gap);
            }
            for (int i = 0; i < count; i++)
            {
                float at = i * (had - 1f) / (count - 1);
                int before = Math.Min((int)at, had - 2);
                Slot a = _slots[before], b = _slots[before + 1];
                float part = at - before;
                slots[i] = new Slot(a.Y + (b.Y - a.Y) * part, a.Width + (b.Width - a.Width) * part);
            }
            float size = (had - 1f) / (count - 1);
            return new MenuColumn(slots, Height * size, Gap * size);
        }

        /// <summary>How big it all is next to the game's, from 0 to 1. The texts shrink with the buttons.</summary>
        internal float SizeNextTo(MenuColumn game) => Height / game.Height;

        /// <summary>
        /// How much more has to be free above the first button, so that its middle stays where the game has it.
        /// </summary>
        /// <param name="gaps">How many gaps there are above it that shrink as well.</param>
        internal float MoreAbove(MenuColumn game, int gaps) => (game.Height - Height) / 2 + gaps * (game.Gap - Gap);

        /// <summary>The same for what is free below the last one.</summary>
        internal float MoreBelow(MenuColumn game) => (game.Height - Height) / 2;
    }
}
