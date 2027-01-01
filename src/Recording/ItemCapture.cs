using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records what everyone has in their item slots and which of it is in their hands. The game sends both for all players, as
    /// it shows them for one you watch.
    /// </summary>
    internal sealed class ItemCapture
    {
        private readonly Recorder _to;
        private readonly PlayerCapture _players;

        internal ItemCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void Save()
        {
            List<SeenPlayer> all = _players.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Player != null && all[i].Player.Inventory != null)
                    Save(all[i], all[i].Player.Inventory);
        }

        /// <param name="inventory">As a component only, here and below: these methods are looked at when the game starts, which ends it if one names a type that is gone.</param>
        private void Save(SeenPlayer seen, Component inventory)
        {
            var items = (PlayerInventory)inventory;
            SyncList<InventorySlot> slots = items.slots;
            // As Hotkeys.SetInventoryHotkeyData has it: only your own are ever yours to choose.
            bool canChoose = seen.Me && !_players.Rides(seen) && items.CanSelectItemAtAll(false);
            for (int i = 0; i < seen.Slots.Length; i++)
            {
                int now = i < slots.Count ? Read(inventory, i, canChoose).Number : 0;
                // A slot that nobody has needs no saying, unless they had it.
                if (now != 0 || seen.Slots[i] != SeenPlayer.Nothing)
                    _to.SaveStep(seen.Id, StepKind.Slot, ref seen.Slots[i], now, (uint)(i + 1));
            }
            // The club is before the items.
            int inHand = items.GetEffectivelyEquippedItem(true) == ItemType.None ? 0 : 1 + (seen.Me ? items.EquippedItemIndex : seen.Player.NetworkedEquippedItemIndex);
            _to.SaveStep(seen.Id, StepKind.Selected, ref seen.Selected, inHand <= seen.Slots.Length ? inHand : -1);
        }

        private static ItemSlot Read(Component inventory, int at, bool canChoose)
        {
            var items = (PlayerInventory)inventory;
            ItemType item = GameAccess.ItemFields.Item(items, at).itemType;
            if (item == ItemType.None)
                return new ItemSlot { Kind = SlotKind.Empty };
            var slot = new ItemSlot { Kind = SlotKind.Item, Item = (int)item };
            items.GetUsesForSlot(at, out slot.Uses, out slot.MaxUses);
            slot.IsGrey = !canChoose || slot.Uses <= 0 && slot.MaxUses > 0;
            return slot;
        }
    }
}
