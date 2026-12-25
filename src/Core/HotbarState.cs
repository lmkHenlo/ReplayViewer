using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What is in a slot. The numbers are in the files.</summary>
    internal enum SlotKind { None, Empty, Club, Seat, Unknown, Item }

    /// <summary>
    /// One of the slots at the bottom of the screen, as it was shown: someone you watch can have an item that you don't know.
    /// In the file it is one number, so that nothing of it can change without the rest.
    /// </summary>
    internal struct ItemSlot : IEquatable<ItemSlot>
    {
        private const int KindBits = 3, GreyBit = 1 << 3, UsesShift = 4, MaxUsesShift = 8, ItemShift = 12, Most = 15;

        internal SlotKind Kind;
        /// <summary>The game's number of the item.</summary>
        internal int Item;
        internal int Uses, MaxUses;
        internal bool IsGrey;

        internal readonly int Number =>
            (int)Kind | (IsGrey ? GreyBit : 0) | Mathf.Clamp(Uses, 0, Most) << UsesShift | Mathf.Clamp(MaxUses, 0, Most) << MaxUsesShift | Mathf.Clamp(Item, 0, 255) << ItemShift;

        internal static ItemSlot Of(float saved)
        {
            var number = (int)Mathf.Clamp(saved, 0, (1 << 20) - 1);
            int kind = number & (1 << KindBits) - 1;
            return new ItemSlot
            {
                Kind = kind > (int)SlotKind.Item ? SlotKind.Empty : (SlotKind)kind,
                IsGrey = (number & GreyBit) != 0,
                Uses = number >> UsesShift & Most,
                MaxUses = number >> MaxUsesShift & Most,
                Item = number >> ItemShift,
            };
        }

        public readonly bool Equals(ItemSlot other) => Number == other.Number;
    }

    /// <summary>How the item slots and the swing's angle look at a moment.</summary>
    internal struct HotbarState
    {
        /// <summary>The game's numbers of what the slots show.</summary>
        internal const int Items = 0, Swing = 1, Cart = 2, Watching = 3;

        private const float CrossRate = 24, FillRate = 16;
        private const float Growing = .1f;
        private const int MostChanges = 8;
        /// <summary>The ring around the angle is filled by three quarters at 60 degrees.</summary>
        private const float FullAngle = 60, FullFill = .75f;

        internal bool IsThere;
        internal int Mode;
        /// <summary>-1 for none.</summary>
        internal int Selected;
        /// <summary>The large display of the angle, which takes the place of the slots while you aim a swing.</summary>
        internal float SwingAlpha;
        /// <summary>The small one beside them.</summary>
        internal float AngleAlpha;
        internal int Angle;
        internal float AngleFill;

        /// <summary>Whether the selected slot has its name over it. Seats have none.</summary>
        internal readonly bool HasNames => Mode != Cart;

        /// <param name="fadeIn">How many seconds the small angle takes to come, and <paramref name="fadeOut"/> to go.</param>
        internal static HotbarState At(ScreenTrack screen, int time, float fadeIn, float fadeOut)
        {
            var now = new HotbarState
            {
                IsThere = screen.Has(time, ScreenSlots.HotbarMode),
                Mode = screen.Whole(time, ScreenSlots.HotbarMode, Items, Watching),
                Selected = screen.Whole(time, ScreenSlots.Selected, -1, ScreenSlots.MostHotkeys - 1),
                Angle = screen.Whole(time, ScreenSlots.Angle, 0, 90),
            };
            now.SwingAlpha = Crossed(screen.Slot(ScreenSlots.HotbarMode), time);
            now.AngleAlpha = Eased.Switch(screen.Slot(ScreenSlots.AngleShown), time, Eased.On, new Ease(fadeIn, EaseKind.Out), new Ease(fadeOut, EaseKind.In));
            now.AngleFill = Mathf.Clamp01(Eased.Follow(screen.Slot(ScreenSlots.Angle), time, FillRate) / FullAngle * FullFill);
            return now;
        }

        private static float Crossed(NumberTrack modes, int time)
        {
            int at = modes == null ? -1 : modes.Find(time);
            if (at < 0)
                return 0;
            // A swing can be aimed for a moment only, and then they go back from where they were. What was before a few of those
            // shows no more.
            int first = Math.Max(at - MostChanges, 0);
            float now = modes.Values[first] == Swing ? 1 : 0;
            for (int i = first + 1; i <= at; i++)
            {
                int goal = modes.Values[i] == Swing ? 1 : 0, until = i == at ? time : modes.Times[i + 1];
                now = goal + (now - goal) * (float)Math.Exp(-CrossRate * Eased.Seconds(until - modes.Times[i]));
            }
            return now;
        }

        /// <summary>How far a slot has grown for being selected, from 0 to 1.</summary>
        internal static float Grown(ScreenTrack screen, int time, int slot)
        {
            NumberTrack selected = screen.Slot(ScreenSlots.Selected), modes = screen.Slot(ScreenSlots.HotbarMode);
            int at = selected == null ? -1 : selected.Find(time);
            if (at < 0)
                return 0;
            // With other slots, the game shows the selected one as it is at once.
            int mode = modes == null ? -1 : modes.Find(time);
            if (mode >= 0 && modes.Times[mode] == selected.Times[at])
                return selected.Values[at] == slot ? 1 : 0;
            var ease = new Ease(Growing, EaseKind.Out);
            return Eased.Switch(selected, time, slot, ease, ease);
        }

        internal static ItemSlot Slot(ScreenTrack screen, int time, int slot) => At(screen, time, ScreenSlots.Hotkeys, slot, ScreenSlots.MostHotkeys);

        /// <summary>One of the small slots, which show your items while the others show the seats of a cart.</summary>
        internal static ItemSlot SmallSlot(ScreenTrack screen, int time, int slot) => At(screen, time, ScreenSlots.SmallHotkeys, slot, ScreenSlots.MostSmallHotkeys);

        private static ItemSlot At(ScreenTrack screen, int time, int first, int slot, int most) =>
            slot >= 0 && slot < most && screen.Has(time, (byte)(first + slot)) ? ItemSlot.Of(screen.At(time, (byte)(first + slot))) : default;
    }
}
