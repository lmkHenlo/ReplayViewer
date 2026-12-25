using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Somebody's item slots as the game shows those of a player you watch: the club, then their items, with what they have in
    /// hand selected.
    /// </summary>
    internal static class RebuiltSlots
    {
        private static readonly int Club = new ItemSlot { Kind = SlotKind.Club }.Number;

        internal static bool Any(EntityTrack player) => player.Step(StepKind.Slot, 1) != null;

        internal static void Add(RebuiltScreen to, EntityTrack player)
        {
            int first = int.MaxValue;
            for (int place = 1; place < ScreenSlots.MostHotkeys; place++)
            {
                if (!(player.Step(StepKind.Slot, (uint)place) is StepTrack slot))
                    continue;
                first = Math.Min(first, slot.Times[0]);
                for (int i = 0; i < slot.Count; i++)
                    to.Set(ScreenSlots.Hotkeys + place, slot.Times[i], Cleaned(slot.Values[i].Value).Number);
            }
            if (first == int.MaxValue)
                return;
            to.Set(ScreenSlots.HotbarMode, first, HotbarState.Watching);
            to.Set(ScreenSlots.Hotkeys, first, Club);
            StepTrack selected = player.Step(StepKind.Selected, 0);
            for (int i = 0; i < selected?.Count; i++)
                to.Set(ScreenSlots.Selected, selected.Times[i], Mathf.Clamp(selected.Values[i].Value, -1, ScreenSlots.MostHotkeys - 1));
        }

        /// <summary>
        /// A file can say anything. What can't be in a player's slot is nothing. The game greys all that isn't yours to use, but
        /// here it is only there to be read, so nothing is grey.
        /// </summary>
        private static ItemSlot Cleaned(int saved)
        {
            ItemSlot slot = ItemSlot.Of(saved);
            slot.IsGrey = false;
            return slot.Kind == SlotKind.None || slot.Kind == SlotKind.Item && slot.Item > 0 ? slot : new ItemSlot { Kind = SlotKind.Empty };
        }
    }
}
