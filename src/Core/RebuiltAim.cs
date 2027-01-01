using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Where a player's camera pointed over a whole hole, 30 times a second.</summary>
    internal sealed class AimTrack
    {
        internal const int Interval = Stretch.Interval;

        /// <summary>In degrees. The yaw goes on over 360, so that two that follow each other can be mixed.</summary>
        internal readonly float[] Yaw, Pitch;
        /// <summary>Whether there is no way from the one before to this one, as the camera was put there.</summary>
        internal readonly bool[] Cut;

        internal AimTrack(int count)
        {
            Yaw = new float[count];
            Pitch = new float[count];
            Cut = new bool[count];
        }

        /// <param name="yaw">Around, from north clockwise, within 180 of it.</param>
        /// <param name="pitch">Down.</param>
        internal void At(int time, out float yaw, out float pitch)
        {
            float place = Mathf.Clamp(time / (float)Interval, 0, Yaw.Length - 1);
            int i = (int)place, next = Math.Min(i + 1, Yaw.Length - 1);
            // The camera was put there somewhere between the two, and nothing was seen from where it was before.
            if (Cut[next] && place > i)
                i = next;
            float fraction = place - i;
            yaw = Rotation.Between(0, Stretch.Blend(Yaw[i], Yaw[next], fraction));
            pitch = Stretch.Blend(Pitch[i], Pitch[next], fraction);
        }
    }

    /// <summary>
    /// Works out where the camera of another player pointed, from how they moved: the game never sends it. While they aim
    /// they turn to where it looks, so it is known. When they run they face where they run, which mostly is straight ahead.
    /// Between those it is a guess, which goes smoothly from one to the other. It is worked out for the whole hole at once,
    /// so it knows what comes and is the same forward, in reverse and after a jump.
    /// </summary>
    internal static class RebuiltAim
    {
        /// <summary>The body turns after the camera, and an aiming arm after that: by so many ticks.</summary>
        private const int TurnsLater = 4 * AimTrack.Interval, AimsLater = 2 * AimTrack.Interval;
        /// <summary>How long the guess takes to follow, in seconds: for a turn about three times that.</summary>
        private const float Softness = .3f;
        /// <summary>
        /// Someone who dodges to the side for less than half of the time around a moment hasn't turned the camera for it. That is
        /// so many samples, each so far from the next: all of them would take long and say the same.
        /// </summary>
        private const int Around = 15, Apart = 3;
        /// <summary>How much each counts: where someone drives, and where they looked last when nothing else says anything.</summary>
        private const float Driving = .3f, Resting = .1f;
        /// <summary>The camera that is thrown is held this much further up than it looks, in degrees.</summary>
        private const float FlashCameraUp = 10;
        /// <summary>How much of a push on the keys or the stick counts as running somewhere.</summary>
        private const float Push = .5f;
        /// <summary>Two hours. A file can claim any length.</summary>
        private const int Most = 2 * 60 * 60 * 30;

        private const Look Aiming = Look.AimingSwing | Look.AimingItem;

        // The player animator's numbers, see PlayerNumbers.Slots.
        private const int AimPitch = 0, InputForward = 4, InputRight = 5, Grounded = 15;

        /// <param name="player">Somebody who has a place in the hole.</param>
        /// <param name="restingPitch">How far down the game's camera looks when nobody has turned it.</param>
        internal static AimTrack Build(HoleTimeline hole, EntityTrack player, float restingPitch)
        {
            var aim = new AimTrack(CountFor(hole, player));
            int count = aim.Yaw.Length;
            float[] turns = new float[count], tilts = new float[count], turnCounts = new float[count], tiltCounts = new float[count];
            bool[] turnKnown = new bool[count], tiltKnown = new bool[count];
            Read(hole, player, aim, turns, turnCounts, turnKnown, tilts, tiltCounts, tiltKnown, restingPitch);
            LeaveOutDodges(turns, turnKnown, aim.Cut);
            Smooth(turns, turnCounts, turnKnown, aim.Cut, aim.Yaw);
            Smooth(tilts, tiltCounts, tiltKnown, aim.Cut, aim.Pitch);
            return aim;
        }

        /// <summary>How many moments there are to work out for somebody who has a place.</summary>
        internal static int CountFor(HoleTimeline hole, EntityTrack player)
        {
            int end = Math.Min(hole.Length, player.Pose.Times[player.Pose.Count - 1]);
            return Math.Min(Math.Max(end, 0) / AimTrack.Interval + 2, Most);
        }

        /// <summary>What each moment says about the camera, and how much that counts.</summary>
        private static void Read(HoleTimeline hole, EntityTrack player, AimTrack aim, float[] turns, float[] turnCounts, bool[] turnKnown,
            float[] tilts, float[] tiltCounts, bool[] tiltKnown, float restingPitch)
        {
            StepTrack looks = player.Step(StepKind.Look, 0);
            NumberTrack pitch = player.Number(AimPitch), forward = player.Number(InputForward), right = player.Number(InputRight), grounded = player.Number(Grounded);
            bool showed = false;
            float last = 0;
            for (int i = 0; i < turns.Length; i++)
            {
                int time = i * AimTrack.Interval;
                var look = (Look)(looks?.At(time) ?? 0);
                bool shows = LastSeen.Shows(player, time), knockedOut = (look & Look.KnockedOut) != 0;
                player.Pose.At(time, out _, out _, out int carrier, out _);
                bool aims = (look & Aiming) != 0 && !knockedOut && carrier == 0;
                float x = right?.At(time) ?? 0, z = forward?.At(time) ?? 0, turn = last;
                // The game points the camera where a player faces when it puts them somewhere.
                bool placed = shows && !showed;
                aim.Cut[i] = placed;
                if (placed)
                    turn = Facing(hole, player, time);
                else if (aims)
                    turn = Facing(hole, player, After(looks, time, TurnsLater, Aiming));
                else if (carrier != 0)
                    turn = Facing(hole, hole.Entity(carrier) ?? player, time);
                else if (!knockedOut && x * x + z * z > Push * Push)
                {
                    turnCounts[i] = 1;
                    // Nobody turns in the air, but where they push is relative to where they face.
                    turn = grounded == null || grounded.At(time) > .5f
                        ? Facing(hole, player, After(looks, time, TurnsLater, Look.KnockedOut))
                        : Facing(hole, player, time) + Mathf.Atan2(x, z) * Mathf.Rad2Deg;
                }
                if (carrier != 0)
                    turnCounts[i] = Driving;
                else if (turnCounts[i] == 0)
                    turnCounts[i] = Resting;
                turnKnown[i] = placed || aims;
                turns[i] = last = i == 0 ? turn : last + Rotation.Between(last, turn);
                showed = shows;

                tiltCounts[i] = 1;
                tilts[i] = restingPitch;
                if (!aims || (look & Look.AimingItem) == 0 || pitch == null || !TellsPitch(player, time, out float higher))
                    continue;
                tiltKnown[i] = true;
                tilts[i] = Mathf.Clamp(pitch.At(After(looks, time, AimsLater, Aiming)) + higher, -90, 90);
            }
        }

        /// <summary>A little later, but not after this has changed about them: then they turn for something else.</summary>
        private static int After(StepTrack looks, int time, int later, Look things)
        {
            bool now = Is((Look)(looks?.At(time) ?? 0), things);
            for (int i = (looks?.Find(time) ?? 0) + 1; i < looks?.Count && looks.Times[i] <= time + later; i++)
                if (Is((Look)looks.Values[i].Value, things) != now)
                    return looks.Times[i];
            return time + later;
        }

        private static bool Is(Look look, Look things) => (look & things) != 0;

        private static float Facing(HoleTimeline hole, EntityTrack thing, int time)
        {
            hole.PlaceOf(thing, time, out _, out Quaternion turn);
            Rotation.Angles(turn, out float yaw, out _);
            return yaw;
        }

        /// <summary>
        /// Whether the arms point where the camera looks. With some items the game leaves them as they were, and those would say
        /// where it looked the last time.
        /// </summary>
        /// <param name="higher">How much further down the camera looks than the arms point.</param>
        private static bool TellsPitch(EntityTrack player, int time, out float higher)
        {
            int right = player.Step(StepKind.RightHand, 0)?.At(time) ?? 0, left = player.Step(StepKind.LeftHand, 0)?.At(time) ?? 0;
            higher = right == (int)EquipmentType.FlashCamera ? FlashCameraUp : 0;
            return IsPointed(right) && IsPointed(left);
        }

        private static bool IsPointed(int item)
        {
            switch ((EquipmentType)item)
            {
                case EquipmentType.None:
                case EquipmentType.DuelingPistol:
                case EquipmentType.ElephantGun:
                case EquipmentType.RocketLauncher:
                case EquipmentType.FreezeBomb:
                case EquipmentType.FlashCamera:
                case EquipmentType.Railgun:
                case EquipmentType.FireballLeft:
                case EquipmentType.FireballRight:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Each becomes the middle one of those around it, by size. That takes out what doesn't last, and unlike an average it
        /// leaves a turn that lasts as quick as it was.
        /// </summary>
        private static void LeaveOutDodges(float[] turns, bool[] known, bool[] cut)
        {
            var from = (float[])turns.Clone();
            var around = new float[Around];
            for (int i = 0; i < turns.Length; i++)
            {
                if (known[i])
                    continue;
                int used = 0;
                around[used++] = from[i];
                for (int k = i - 1; used <= Around / 2 && k >= 0 && !cut[k + 1]; k--)
                    if ((i - k) % Apart == 0)
                        around[used++] = from[k];
                int before = used;
                for (int k = i + 1; used < before + Around / 2 && k < turns.Length && !cut[k]; k++)
                    if ((k - i) % Apart == 0)
                        around[used++] = from[k];
                Array.Sort(around, 0, used);
                turns[i] = around[used / 2];
            }
        }

        /// <summary>
        /// The smoothest way that is close to what was said: exact where it is known, and close by how much it counts elsewhere.
        /// That is one equation for each moment with the ones before and after it, solved down and up again.
        /// </summary>
        private static void Smooth(float[] said, float[] counts, bool[] known, bool[] cut, float[] result)
        {
            const double Steps = Softness * Ticks.PerSecond / AimTrack.Interval, Pull = Steps * Steps;
            int count = said.Length;
            var after = new double[count];
            var value = new double[count];
            for (int i = 0; i < count; i++)
            {
                double back = i > 0 && !known[i] && !cut[i] ? Pull : 0, ahead = i + 1 < count && !known[i] && !cut[i + 1] ? Pull : 0;
                double own = known[i] ? 1 : counts[i], all = own + back + ahead;
                double left = i > 0 ? all - back * after[i - 1] : all;
                after[i] = ahead / left;
                value[i] = (own * said[i] + (i > 0 ? back * value[i - 1] : 0)) / left;
            }
            for (int i = count - 1; i >= 0; i--)
            {
                if (i + 1 < count)
                    value[i] += after[i] * value[i + 1];
                result[i] = (float)value[i];
            }
        }
    }
}
