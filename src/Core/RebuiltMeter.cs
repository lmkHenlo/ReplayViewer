using System;
using System.Collections.Generic;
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
        /// <summary>The numbers that say when a swing began: lower ones are too coarse for it, and a full swing rests.</summary>
        private const float LeastTelling = .02f, MostTelling = .995f;
        /// <summary>So many numbers have to agree on when a swing began, to within so many seconds.</summary>
        private const int FewestTelling = 3;
        private const float Agree = .06f;
        /// <summary>
        /// A swing can't end so many seconds before it could be as strong as it was. An airhorn does that: it makes the swing too
        /// strong all at once, in the end.
        /// </summary>
        private const float MostSudden = .1f;
        /// <summary>More than come after the end of a swing that are still about it. A file that was made up can have any number.</summary>
        private const int MostAfter = 10;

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
            else if (!AddAsCharged(screen, charge, from, to, kind, rules))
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

        /// <summary>
        /// The number comes over the network unevenly, up to 30 ms early or late, and a level that follows it jitters. But the
        /// game draws every swing back alike, so what matters is only when it began, which the numbers tell together, and where
        /// it ended.
        /// </summary>
        /// <returns>False when the numbers are of something else, such as a swing that is too strong from the beginning.</returns>
        private static bool AddAsCharged(RebuiltScreen to, NumberTrack charge, int from, int end, SwingKind kind, in ChargeRules rules)
        {
            int first = Math.Max(charge.Find(from), 0) + 1, after = Math.Max(charge.Find(end) + 1, first);
            if (after == first || !(Began(charge, first, after, rules) is float began))
                return false;
            // With no end, the recording stopped while it was drawn back.
            if (end == int.MaxValue)
                end = charge.Times[after - 1];
            // How strong it was in the end can come after the end itself. A lower number is the next swing's.
            float last = charge.Values[after - 1];
            for (int most = after + MostAfter; after < Math.Min(charge.Count, most) && charge.Times[after] <= (long)end + Apart && charge.Values[after] >= last; after++)
                last = charge.Values[after];
            last = Mathf.Min(last, 1 + rules.SwingOver);
            float lasted = Eased.Seconds(end) - began, needs = rules.SecondsFor(last);
            if (lasted * 2 < needs || needs - lasted > MostSudden)
                return false;
            // It can have waited at the end for the arms to come round, but it can't end before it got there.
            float speed = lasted < needs ? needs / lasted : 1, seconds = 0;
            for (long at = Math.Max(from, Ticks.From(began)); at < end && seconds < needs; at += Stretch.CameraInterval)
            {
                seconds = (Eased.Seconds((int)at) - began) * speed;
                Add(to, (int)at, Mathf.Min(rules.ChargeAfter(Mathf.Max(seconds, 0)), last), kind, rules);
            }
            Add(to, end, last, kind, rules);
            return true;
        }

        /// <summary>When a swing began, in seconds: in the middle of what its numbers say, if most of them agree.</summary>
        private static float? Began(NumberTrack charge, int first, int after, in ChargeRules rules)
        {
            var all = new List<float>();
            for (int i = first; i < after; i++)
                if (charge.Values[i] > LeastTelling && charge.Values[i] < MostTelling)
                    all.Add(Eased.Seconds(charge.Times[i]) - rules.SecondsFor(charge.Values[i]));
            if (all.Count < FewestTelling)
                return null;
            all.Sort();
            float middle = all[all.Count / 2];
            return all[all.Count / 4] > middle - Agree && all[all.Count * 3 / 4] < middle + Agree ? middle : (float?)null;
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
