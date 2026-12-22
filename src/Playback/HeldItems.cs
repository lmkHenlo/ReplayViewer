using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// What a double holds. An item is made when it is first held, and kept for the rest of the hole. They come from where
    /// the game takes them for real players, but never go back there: the next match would get what a replay has changed.
    /// Those that can change, such as a railgun that heats up, are made to look as they were recorded.
    /// </summary>
    internal sealed class HeldItems
    {
        private sealed class Item
        {
            internal GameObject Body;
            /// <summary>Null for one that always looks the same.</summary>
            internal RigPlayer Looks;
            /// <summary>What was recorded of it, each time it was in the hand.</summary>
            internal RigTracks[] Times;
            /// <summary>The one it shows now. Null when nothing was recorded then: it stays as it is.</summary>
            internal RigTracks Now;

            /// <summary>The recording that covers a time, or null.</summary>
            internal RigTracks At(int time)
            {
                if (Now != null && Now.Thing.Here(time))
                    return Now;
                foreach (RigTracks one in Times)
                    if (one.Thing.Here(time))
                        return one;
                return null;
            }
        }

        private sealed class Hand
        {
            internal EquipmentSwitcher Switcher;
            internal bool Right;
            /// <summary>By the game's number. Null for one that can't be shown.</summary>
            internal readonly Dictionary<int, Item> Items = new Dictionary<int, Item>();
            internal int Shown;
            internal Item Item;
        }

        private readonly Hand _right, _left;
        private readonly int _player;
        private readonly Team _team;
        private readonly CastKit _kit;

        private HeldItems(EquipmentSwitcher right, EquipmentSwitcher left, PlayerRecord player, CastKit kit)
        {
            _kit = kit;
            _right = new Hand { Switcher = right, Right = true };
            _left = new Hand { Switcher = left };
            _player = player.Id;
            _team = kit.TeamOf(player);
        }

        /// <summary>Null when the body has no hands to put anything in.</summary>
        internal static HeldItems For(GameObject body, PlayerRecord player, CastKit kit) =>
            body.TryGetComponent(out PlayerCosmeticsSwitcher switcher) && switcher.rightHand != null && switcher.leftHand != null
                ? new HeldItems(switcher.rightHand, switcher.leftHand, player, kit)
                : null;

        /// <summary>
        /// Puts items in the hands, by the game's numbers, and makes them look as they did. Whether one of them is new on the
        /// body. To be called before the animations run.
        /// </summary>
        internal bool Show(int time, int right, int left)
        {
            bool added = Put(_right, right) | Put(_left, left);
            Move(_right.Item, time);
            Move(_left.Item, time);
            return added;
        }

        /// <summary>To be called every frame once the animations have run.</summary>
        internal void Finish()
        {
            if (_right.Item?.Now != null)
                _right.Item.Looks.Finish();
            if (_left.Item?.Now != null)
                _left.Item.Looks.Finish();
        }

        /// <summary>For the check report.</summary>
        internal void Check(WatchReport report)
        {
            if (_right.Item?.Now != null)
                _right.Item.Looks.Check(report);
            if (_left.Item?.Now != null)
                _left.Item.Looks.Check(report);
        }

        /// <summary>To be called when the body was switched off: the items' animators have lost all they were told.</summary>
        internal void Forget()
        {
            if (_right.Item != null)
                _right.Item.Now = null;
            if (_left.Item != null)
                _left.Item.Now = null;
        }

        private static void Move(Item item, int time)
        {
            if (item?.Looks == null)
                return;
            RigTracks now = item.At(time);
            if (now != null && now != item.Now)
                item.Looks.Follow(now);
            item.Now = now;
            if (now != null)
                item.Looks.Move(time);
        }

        private bool Put(Hand hand, int type)
        {
            if (type == hand.Shown)
                return false;
            hand.Shown = type;
            if (hand.Item != null)
            {
                hand.Item.Body.SetActive(false);
                hand.Item.Now = null;
            }
            bool added = !hand.Items.TryGetValue(type, out hand.Item);
            if (added)
                hand.Items.Add(type, hand.Item = type == (int)EquipmentType.None ? null : Make(hand, type));
            if (hand.Item == null)
                return false;
            hand.Item.Body.SetActive(true);
            return added;
        }

        private Item Make(Hand hand, int type)
        {
            GameObject made = null;
            string problem = "it has no such item";
            try
            {
                if (Enum.IsDefined(typeof(EquipmentType), type))
                    made = Take(hand, (EquipmentType)type);
            }
            catch (Exception e)
            {
                problem = MessageTally.Causes(e);
            }
            if (made == null)
            {
                _kit.Gaps.Add($"Item {type} can't be shown in a hand in this version of the game ({problem}).");
                return null;
            }
            var item = new Item { Body = made };
            _kit.Gaps.Try("how items in hand look", () => FindLooks(item, ThingKey.Held(hand.Right, ((EquipmentType)type).ToString())));
            return item;
        }

        private void FindLooks(Item item, string key)
        {
            List<EntityTrack> times = _kit.Held(_player, key);
            if (times == null)
                return;
            RigShape shape = RigShape.Of(item.Body.transform);
            Dictionary<uint, int> places = RigTracks.PlacesOf(shape.Parts);
            item.Times = times.ConvertAll(thing => new RigTracks(thing, shape.Parts, places)).ToArray();
            // Its materials are its team's.
            item.Looks = new RigPlayer(shape, null, null, Vector3.one, _kit.Gaps);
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
    }
}
