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
            /// <summary>What a recording calls it.</summary>
            internal string Key;
            /// <summary>Null for one that always looks the same, or whose looks have failed.</summary>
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
            Finish(_right.Item);
            Finish(_left.Item);
        }

        /// <summary>For the check report.</summary>
        internal void Check(WatchReport report)
        {
            Check(_right.Item, report);
            Check(_left.Item, report);
        }

        /// <summary>To be called when the body is about to go off, and when it is let go of.</summary>
        internal void Forget()
        {
            Forget(_right.Item);
            Forget(_left.Item);
        }

        /// <summary>
        /// An item goes off: its animators lose all they were told, and its particles are nobody's any more. All of it is told
        /// anew when it is back.
        /// </summary>
        private void Forget(Item item)
        {
            if (item == null)
                return;
            item.Now = null;
            try
            {
                item.Looks?.LeaveParticles();
            }
            catch (Exception e)
            {
                Fail(item, e);
            }
        }

        private void Move(Item item, int time)
        {
            if (item?.Looks == null)
                return;
            try
            {
                RigTracks now = item.At(time);
                if (now != null && now != item.Now)
                    item.Looks.Follow(now, time, (uint)now.Thing.Id, _kit.Hole.Entity(_player));
                item.Now = now;
                if (now != null)
                    item.Looks.Move(time);
            }
            catch (Exception e)
            {
                Fail(item, e);
            }
        }

        private void Finish(Item item)
        {
            if (item?.Now == null)
                return;
            try
            {
                item.Looks.Finish();
            }
            catch (Exception e)
            {
                Fail(item, e);
            }
        }

        private void Check(Item item, WatchReport report)
        {
            if (item?.Now == null)
                return;
            try
            {
                item.Looks.Check(report);
            }
            catch (Exception e)
            {
                Fail(item, e);
            }
        }

        /// <summary>Its looks aren't followed any more. It stays in the hand as it is, and its player goes on.</summary>
        private void Fail(Item item, Exception e)
        {
            RigPlayer looks = item.Looks;
            item.Looks = null;
            item.Now = null;
            _kit.Gaps.Failed(item.Key, e);
            // They would play on without end. They may be what failed, and that was told of.
            if (looks != null)
                new GuardedStep("letting go of an item's particles", looks.LeaveParticles).Try();
        }

        private bool Put(Hand hand, int type)
        {
            if (type == hand.Shown)
                return false;
            hand.Shown = type;
            if (hand.Item != null)
            {
                Forget(hand.Item);
                hand.Item.Body.SetActive(false);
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
            var item = new Item { Body = made, Key = ThingKey.Held(hand.Right, ((EquipmentType)type).ToString()) };
            try
            {
                FindLooks(item);
            }
            catch (Exception e)
            {
                Fail(item, e);
            }
            return item;
        }

        private void FindLooks(Item item)
        {
            List<EntityTrack> times = _kit.Held(_player, item.Key);
            if (times == null)
                return;
            RigShape shape = RigShape.Of(item.Body.transform);
            Dictionary<uint, int> places = RigTracks.PlacesOf(shape.Parts);
            // Its scripts play none of them unless its player tells them to, and the body has nothing that does.
            var systems = new RigSystems(item.Key, shape, ParticleReader.SystemsOf(shape));
            item.Times = times.ConvertAll(thing => new RigTracks(thing, shape.Parts, places, systems.Nodes)).ToArray();
            foreach (RigTracks one in item.Times)
            {
                _kit.Watched?.Things.LostParts(item.Key, one.NotFound, one.NotFoundWithParticles);
                if (one.HasTooMany)
                    Notices.SayTooMany();
            }
            // Its materials are its team's.
            item.Looks = new RigPlayer(shape, null, null, Vector3.one, _kit.Gaps, _kit.Effects, systems);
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
                case EquipmentType.Electromagnet:
                    if (item.TryGetComponent(out ElectromagnetEquipment magnet))
                        magnet.SetTeam(_team);
                    break;
                case EquipmentType.FireballLeft:
                case EquipmentType.FireballRight:
                    if (item.TryGetComponent(out FireballEquipment fire))
                        fire.SetTeam(_team);
                    break;
            }
        }
    }
}
