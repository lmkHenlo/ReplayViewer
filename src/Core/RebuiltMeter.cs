using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Somebody's swing meter, from their aim and their animator. The flag and the marks of the ground beside it are worked out
    /// on each player's own computer and never sent, so those aren't here: <see cref="GroundAhead"/> works them out.
    /// </summary>
    internal static class RebuiltMeter
    {
        /// <summary>The body can begin to swing this much before or after the arms let go, as both come over the network.</summary>
        private const int Apart = Ticks.PerSecond / 7;
        /// <summary>Halfway to a giant's size, which it grows to and shrinks from.</summary>
        private const float GiantSize = 2;
        /// <summary>The rocket driver's number says nothing any more once it is higher than this.</summary>
        private const float LastEased = .9f;

        internal static void Add(RebuiltScreen to, EntityTrack player, in ChargeRules rules)
        {
            StepTrack looks = player.Step(StepKind.Look, 0);
            for (int i = 0; i < looks?.Count; i++)
                to.Set(ScreenSlots.MeterOpen, looks.Times[i], ((Look)looks.Values[i].Value & Look.AimingSwing) != 0 ? 1 : 0);
            if (!(player.Anim(0, SwingStates.Arms) is AnimTrack arms) || !(player.Number(SwingStates.Charge) is NumberTrack charge))
                return;
            to.Set(ScreenSlots.MeterPhase, arms.Times[0], MeterState.Idle);
            int swung = 1;
            for (int i = 0; i < arms.Count; i++)
            {
                if (!SwingStates.IsCharging(arms.Values[i]))
                    continue;
                int from = i;
                while (i < arms.Count && SwingStates.IsCharging(arms.Values[i]))
                    i++;
                bool ends = i < arms.Count;
                AddSwing(to, player, charge, arms.Times[from], ends ? arms.Times[i] : int.MaxValue, rules);
                if (ends)
                    to.Set(ScreenSlots.MeterPhase, arms.Times[i], IsLetGo(player, arms.Times[from], arms.Times[i], ref swung) ? MeterState.Released : MeterState.Cancelled);
            }
        }

        /// <param name="from">When it begins to be drawn back, and <paramref name="to"/> when that ends.</param>
        private static void AddSwing(RebuiltScreen screen, EntityTrack player, NumberTrack charge, int from, int to, in ChargeRules rules)
        {
            // By the end what they have in hand has long arrived.
            int then = Math.Max(from, Math.Min(to, player.Pose == null ? from : player.Pose.Times[player.Pose.Count - 1]) - 1);
            SwingKind kind = KindOf(player, then);
            Add(screen, from, 0, kind, rules);
            if (kind == SwingKind.RocketDriver)
                AddByTime(screen, charge, from, to, rules);
            else
                AddByNumber(screen, charge, from, to, kind, rules);
        }

        internal static SwingKind KindOf(EntityTrack player, int time)
        {
            if (player.Node(PlayerNodes.Bones) is NodeTrack bones)
            {
                bones.At(time, out NodePose size);
                if (size.S.y > GiantSize)
                    return SwingKind.Giant;
            }
            return player.Step(StepKind.RightHand, 0)?.At(time) == (int)EquipmentType.RocketDriver ? SwingKind.RocketDriver : SwingKind.Regular;
        }

        /// <summary>The number is how far it is drawn back. What it says at the very beginning is still about the swing before.</summary>
        private static void AddByNumber(RebuiltScreen to, NumberTrack charge, int from, int end, SwingKind kind, in ChargeRules rules)
        {
            for (int i = Math.Max(charge.Find(from), 0) + 1; i < charge.Count && charge.Times[i] <= end; i++)
            {
                // The meter is shown as finely as your own, which is saved more often than players are.
                int time = charge.Times[i], moves = Math.Max(time - Stretch.Moving(charge.Times[i - 1], time, Stretch.Interval), from);
                // It counts in more than a time has room for: the last one can be near the end of that, and it would go round.
                for (long at = (long)moves + Stretch.CameraInterval; at < time && moves > from; at += Stretch.CameraInterval)
                    Add(to, (int)at, charge.At((int)at), kind, rules);
                Add(to, time, charge.Values[i], kind, rules);
            }
        }

        /// <summary>
        /// The game eases the rocket driver's number three times and has it full long before the swing is. The time goes on: from
        /// the last number that says how far it was, or else from the beginning.
        /// </summary>
        private static void AddByTime(RebuiltScreen to, NumberTrack charge, int from, int end, in ChargeRules rules)
        {
            float began = Eased.Seconds(from);
            for (int i = Math.Max(charge.Find(from), 0) + 1; i < charge.Count && charge.Times[i] <= end && charge.Values[i] < LastEased; i++)
                if (charge.Values[i] > 0)
                    began = Eased.Seconds(charge.Times[i]) - rules.SecondsFor(1 - Mathf.Pow(1 - charge.Values[i], 1 / 8f));
            // What comes before it began is nothing, however long that is.
            float last = 0;
            for (long at = Math.Max(from, Ticks.From(began)); at <= end && last <= rules.SwingSeconds + rules.SwingRest; at += Stretch.CameraInterval)
            {
                last = Eased.Seconds((int)at) - began;
                Add(to, (int)at, rules.ChargeAfter(Mathf.Max(last, 0)), SwingKind.RocketDriver, rules);
            }
        }

        private static void Add(RebuiltScreen to, int time, float charge, SwingKind kind, in ChargeRules rules)
        {
            to.Set(ScreenSlots.MeterPhase, time, charge > 1 ? MeterState.Over : MeterState.Charging);
            to.Set(ScreenSlots.MeterPower, time, charge);
            to.Set(ScreenSlots.MeterPercent, time, rules.Percent(kind, charge));
        }

        /// <summary>Whether a swing follows, or it was given up.</summary>
        /// <param name="next">How far the body was looked through for the swings before. It only goes on, so each sample is looked at once.</param>
        private static bool IsLetGo(EntityTrack player, int from, int to, ref int next)
        {
            if (!(player.Anim(0, SwingStates.Body) is AnimTrack body))
                return false;
            int first = Math.Max(from, to - Apart);
            for (; next < body.Count && body.Times[next] <= to + Apart; next++)
                if (body.Times[next] > first && SwingStates.IsSwinging(body.Values[next]) && !SwingStates.IsSwinging(body.Values[next - 1]))
                    return true;
            return false;
        }
    }
}
