using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The crosshair of what somebody aims, by the rule of PlayerInventory.LocalPlayerUpdateAimingReticle. Whether a storm or a
    /// wall can go where they point isn't known, so it always seems so. That they look through a scope isn't said here, see
    /// <see cref="RebuiltScopes"/>.
    /// </summary>
    internal static class RebuiltCrosshair
    {
        /// <summary>The effects that are on a player while they charge, by the game's names.</summary>
        internal const string Railgun = "RailgunChargeUp", Fireball = "FireballActivation";

        internal static void Add(RebuiltScreen to, EntityTrack player)
        {
            StepTrack looks = player.Step(StepKind.Look, 0), right = player.Step(StepKind.RightHand, 0), left = player.Step(StepKind.LeftHand, 0);
            to.Set(ScreenSlots.Crosshair, 0, (int)ReticleType.None);
            for (int i = 0; i < looks?.Count; i++)
            {
                if (((Look)looks.Values[i].Value & Look.AimingItem) == 0)
                {
                    to.Set(ScreenSlots.Crosshair, looks.Times[i], (int)ReticleType.None);
                    continue;
                }
                int from = looks.Times[i], end = i + 1 < looks.Count ? looks.Times[i + 1] : int.MaxValue;
                bool goesOn = i > 0 && ((Look)looks.Values[i - 1].Value & Look.AimingItem) != 0;
                // What is thrown can leave the hands in the moment that they begin to aim.
                int now = Held(right, left, from);
                if (now == 0 && !goesOn)
                    now = Held(right, left, from - Stretch.Interval);
                if (now != 0 || !goesOn)
                    to.Set(ScreenSlots.Crosshair, from, TypeOf(now));
                // It also leaves them before they stop. The crosshair stays until then.
                for (int time = Next(right, left, from); time < end; time = Next(right, left, time))
                    if (Held(right, left, time) is int held && held != 0)
                        to.Set(ScreenSlots.Crosshair, time, TypeOf(held));
            }
        }

        /// <summary>What is in a hand, by the game's number. The right one counts first. 0 for nothing.</summary>
        private static int Held(StepTrack right, StepTrack left, int time)
        {
            int held = right?.At(time) ?? 0;
            return held != 0 ? held : left?.At(time) ?? 0;
        }

        /// <summary>When something changes in a hand after a time.</summary>
        private static int Next(StepTrack right, StepTrack left, int time) => Mathf.Min(Next(right, time), Next(left, time));

        private static int Next(StepTrack hand, int time)
        {
            int next = hand == null ? 0 : hand.Find(time) + 1;
            return next < hand?.Count ? hand.Times[next] : int.MaxValue;
        }

        private static int TypeOf(int held)
        {
            switch ((EquipmentType)held)
            {
                case EquipmentType.DuelingPistol:
                    return (int)ReticleType.DuelingPistol;
                case EquipmentType.ElephantGun:
                    return (int)ReticleType.ElephantGun;
                case EquipmentType.RocketLauncher:
                    return (int)ReticleType.RocketLauncher;
                case EquipmentType.FreezeBomb:
                    return (int)ReticleType.FreezeBomb;
                case EquipmentType.FlashCamera:
                    return (int)ReticleType.FlashCamera;
                case EquipmentType.ThunderstormBottle:
                case EquipmentType.ThunderstormCap:
                case EquipmentType.ThunderstormWhole:
                    return (int)ReticleType.Thunderstorm;
                case EquipmentType.Railgun:
                    return CrosshairState.Railgun;
                case EquipmentType.FireballLeft:
                case EquipmentType.FireballRight:
                    return (int)ReticleType.Fireball;
                case EquipmentType.SwitcherooWand:
                case EquipmentType.SwitcherooGrimoire:
                    return (int)ReticleType.Switcheroo;
                case EquipmentType.Wall:
                    return (int)ReticleType.Wall;
                default:
                    return (int)ReticleType.None;
            }
        }

        /// <summary>The effects of all that charged in a hole, in order of time, by the player they were on.</summary>
        internal static Dictionary<TrackKey, List<EntityTrack>> Charges(HoleTimeline hole)
        {
            var all = new Dictionary<TrackKey, List<EntityTrack>>();
            foreach (EntityTrack thing in hole.Entities)
            {
                if (thing.Kind != EntityKind.Effect || thing.Key != Railgun && thing.Key != Fireball || !thing.HasPlace)
                    continue;
                thing.Pose.At(thing.Presence.Times[0], out _, out _, out int player, out _);
                var key = new TrackKey(player);
                if (!all.TryGetValue(key, out List<EntityTrack> theirs))
                    all.Add(key, theirs = new List<EntityTrack>());
                theirs.Add(thing);
            }
            foreach (List<EntityTrack> theirs in all.Values)
                theirs.Sort((a, b) => a.Presence.Times[0].CompareTo(b.Presence.Times[0]));
            return all;
        }

        /// <summary>How far a railgun is charged, and whether a fireball charges: the effects of both begin with it.</summary>
        /// <param name="charges">Those of one player, from <see cref="Charges"/>.</param>
        internal static void AddCharges(RebuiltScreen to, List<EntityTrack> charges, in ChargeRules rules)
        {
            to.Set(ScreenSlots.RailgunCharge, 0, 0);
            to.Set(ScreenSlots.FireballCharging, 0, 0);
            foreach (EntityTrack charge in charges)
            {
                int from = charge.Presence.Times[0], gone = charge.Presence.Count > 1 ? charge.Presence.Times[1] : int.MaxValue;
                if (charge.Key == Fireball)
                {
                    to.Set(ScreenSlots.FireballCharging, from, 1);
                    to.Set(ScreenSlots.FireballCharging, Mathf.Min(gone, from + Ticks.From(rules.FireballSeconds)), 0);
                    continue;
                }
                int full = Mathf.Max(Ticks.From(rules.RailgunSeconds), 1);
                for (int passed = 0; passed < full && from + passed < gone; passed += Stretch.CameraInterval)
                    to.Set(ScreenSlots.RailgunCharge, from + passed, passed / (float)full);
                if (from + full < gone)
                    to.Set(ScreenSlots.RailgunCharge, from + full, 1);
                if (gone != int.MaxValue)
                    to.Set(ScreenSlots.RailgunCharge, gone, 0);
            }
        }
    }
}
