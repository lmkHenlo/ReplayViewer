using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// What a double holds. An item is made when it is first held, and kept for the rest of the hole. They come from where
    /// the game takes them for real players, but never go back there: the next match would get what a replay has changed.
    /// </summary>
    internal sealed class HeldItems
    {
        private sealed class Hand
        {
            internal EquipmentSwitcher Switcher;
            internal bool Right;
            /// <summary>By the game's number. Null for one that can't be shown.</summary>
            internal readonly Dictionary<int, GameObject> Items = new Dictionary<int, GameObject>();
            internal int Shown;
            internal GameObject Item;
        }

        private readonly Hand _right, _left;
        private readonly Team _team;
        private readonly Gaps _gaps;

        private HeldItems(EquipmentSwitcher right, EquipmentSwitcher left, Team team, Gaps gaps)
        {
            _gaps = gaps;
            _right = new Hand { Switcher = right, Right = true };
            _left = new Hand { Switcher = left };
            _team = team;
        }

        /// <summary>Null when the body has no hands to put anything in.</summary>
        internal static HeldItems For(GameObject body, PlayerRecord player, CastKit kit) =>
            body.TryGetComponent(out PlayerCosmeticsSwitcher switcher) && switcher.rightHand != null && switcher.leftHand != null
                ? new HeldItems(switcher.rightHand, switcher.leftHand, kit.TeamOf(player), kit.Gaps)
                : null;

        /// <summary>Puts items in the hands, by the game's numbers. Whether one of them is new on the body.</summary>
        internal bool Show(int right, int left) => Show(_right, right) | Show(_left, left);

        /// <summary>The items hang on the body and go with it, except for what the hands keep for themselves.</summary>
        internal void LetGo()
        {
            try
            {
                LetGo(_right);
            }
            finally
            {
                LetGo(_left);
            }
        }

        private bool Show(Hand hand, int type)
        {
            if (type == hand.Shown)
                return false;
            hand.Shown = type;
            if (hand.Item != null)
                hand.Item.SetActive(false);
            bool added = !hand.Items.TryGetValue(type, out hand.Item);
            if (added)
                hand.Items.Add(type, hand.Item = type == (int)EquipmentType.None ? null : Make(hand, type));
            if (hand.Item == null)
                return false;
            hand.Item.SetActive(true);
            return added;
        }

        private GameObject Make(Hand hand, int type)
        {
            GameObject item = null;
            string problem = "it has no such item";
            try
            {
                if (Enum.IsDefined(typeof(EquipmentType), type))
                    item = Take(hand, (EquipmentType)type);
            }
            catch (Exception e)
            {
                problem = MessageTally.Causes(e);
            }
            if (item == null)
                _gaps.Add($"Item {type} can't be shown in a hand in this version of the game ({problem}).");
            return item;
        }

        /// <summary>As the game's EquipmentSwitcher does it.</summary>
        private GameObject Take(Hand hand, EquipmentType type)
        {
            // That club is part of the outfit and has its skin. The hand made it and lets go of it.
            bool outfits = hand.Right && type == EquipmentType.GolfClub;
            Equipment equipment = outfits ? hand.Switcher.GetEquipment(type) : EquipmentManager.GetUnusedEquipment(type);
            if (equipment == null)
                return null;
            GameObject item = equipment.gameObject;
            try
            {
                item.transform.SetParent(hand.Switcher.transform);
                item.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                item.transform.localScale = Vector3.one;
                item.SetLayerRecursively(GameManager.LayerSettings.ItemsLayer);
                foreach (Collider collider in item.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                Colour(item, type);
                return item;
            }
            catch
            {
                if (outfits)
                    item.SetActive(false);
                else
                    Object.Destroy(item);
                throw;
            }
        }

        private void Colour(GameObject item, EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.Landmine:
                    if (item.TryGetComponent(out MineVfx mine))
                        mine.SetTeam(_team);
                    break;
                case EquipmentType.GolfCartWhole:
                case EquipmentType.GolfCartBase:
                case EquipmentType.GolfCartLid:
                    if (item.TryGetComponent(out GolfCartEquipment cart))
                        cart.SetTeam(_team);
                    break;
                case EquipmentType.Railgun:
                    if (item.TryGetComponent(out RailgunEquipmentVfx railgun))
                        railgun.SetTeam(_team);
                    break;
            }
        }

        /// <summary>A hand listens for a change of game mode until it is told that it goes. It destroys the outfit's club, too.</summary>
        private static void LetGo(Hand hand)
        {
            if (hand.Switcher != null)
                hand.Switcher.OnWillBeDestroyed();
        }
    }
}
