using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The angles that somebody else swings at. The game never sends them, but the way of a ball says how steeply it was hit, and
    /// the animation whether it was a putt. They are worked out once for the whole hole, so they depend on the time alone.
    /// </summary>
    internal sealed class SwingAngles
    {
        /// <summary>What nearly everyone swings at, in degrees, for when nothing says anything else.</summary>
        internal const float Usual = 45;
        /// <summary>The keys change the angle by this much. Nothing but a putt is flatter than the second.</summary>
        private const float Step = 5, Flattest = 10;
        /// <summary>How far from one of those steps what is measured can be.</summary>
        private const float Exact = 1;
        /// <summary>
        /// What goes further down or up is no swing, but a ball that met something at once or was hit by something else. So is what
        /// goes another way than the player looks.
        /// </summary>
        private const float Down = -5, Up = 75, Aside = 15;
        /// <summary>The ball leaves at most so long after the swing is let go, from so near the player in metres, and so fast at least.</summary>
        private const int Leaves = Ticks.PerSecond * 8 / 10, Look = Ticks.PerSecond / 200;
        private const float Near = 6, Slowest = 3;

        /// <summary>From when a swing is drawn back until the ball has left.</summary>
        private struct Swing
        {
            internal int From, To;
            /// <summary>Below 0 when it isn't known.</summary>
            internal float Degrees;
        }

        private static readonly int[] Putts = SwingStates.Of("Upper body.Swing.", "Charge swing.Charge putt", "Fully charged swing cycle.Fully charged putt");

        private readonly List<Swing> _swings = new List<Swing>();
        private readonly NumberTrack _aims;

        /// <param name="screen">Their display, as it was worked out (<see cref="RebuiltMeter"/>).</param>
        /// <param name="ballAt">The ball of theirs that there is at a time, or null.</param>
        internal SwingAngles(HoleTimeline hole, EntityTrack player, ScreenTrack screen, Func<int, EntityTrack> ballAt)
        {
            _aims = screen.Slot(ScreenSlots.MeterOpen);
            NumberTrack phases = screen.Slot(ScreenSlots.MeterPhase);
            AnimTrack arms = player.Anim(0, SwingStates.Arms);
            float last = Usual;
            for (int i = 0, from = -1; i < phases?.Count; i++)
            {
                float phase = phases.Values[i];
                if (phase == MeterState.Charging || phase == MeterState.Over)
                {
                    from = from < 0 ? phases.Times[i] : from;
                    continue;
                }
                if (from < 0)
                    continue;
                int end = phases.Times[i], next = i;
                while (next < phases.Count && phases.Values[next] != MeterState.Charging && phases.Values[next] != MeterState.Over)
                    next++;
                // What happens to the ball after the next swing has begun isn't of this one.
                int until = (int)Math.Min((long)end + Leaves, next < phases.Count ? phases.Times[next] - 1 : hole.Length);
                var swing = new Swing { From = from, To = end, Degrees = IsPutt(arms, end - 1) ? 0 : -1 };
                if (phase == MeterState.Released && Launch(hole, player, ballAt(end), end, until, out float degrees, out int left))
                {
                    swing.To = left;
                    if (swing.Degrees < 0)
                        last = swing.Degrees = degrees;
                }
                else if (phase == MeterState.Released)
                    swing.To = until;
                if (swing.Degrees < 0)
                    swing.Degrees = last;
                _swings.Add(swing);
                from = -1;
            }
        }

        /// <summary>In degrees. 0 is a putt.</summary>
        internal float At(int time)
        {
            int low = 0, high = _swings.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_swings[middle].To < time)
                    low = middle + 1;
                else
                    high = middle;
            }
            // While they aim it is that of the swing that comes of it. Else it is still as it was for the last.
            if (low < _swings.Count && (_swings[low].From <= time || _aims?.Find(time) == _aims?.Find(_swings[low].From)))
                return _swings[low].Degrees;
            return low > 0 ? _swings[low - 1].Degrees : Usual;
        }

        private static bool IsPutt(AnimTrack arms, int time)
        {
            if (arms == null)
                return false;
            arms.At(time, out AnimPose pose);
            // By then it can have begun to change to what comes after it.
            return Array.IndexOf(Putts, pose.State) >= 0 || Array.IndexOf(Putts, pose.Next) >= 0;
        }

        /// <summary>How steeply the ball goes up in the first tenth of a second, without what gravity took of it.</summary>
        /// <param name="until">It has to leave before that.</param>
        /// <param name="left">When it leaves.</param>
        private static bool Launch(HoleTimeline hole, EntityTrack player, EntityTrack ball, int from, int until, out float degrees, out int left)
        {
            const int first = Ticks.PerSecond / 30, second = Ticks.PerSecond / 10;
            const float gravity = 9.81f;
            degrees = 0;
            left = from;
            if (ball == null || !ball.Here(from) || !hole.PlaceOf(ball, from, out Vector3 rests, out _) || !hole.PlaceOf(player, from, out Vector3 stands, out Quaternion turn)
                || (rests - stands).sqrMagnitude > Near * Near)
                return false;
            for (; left < until && left + second < hole.Length; left += Look)
            {
                if (!hole.PlaceOf(ball, left, out Vector3 a, out _) || !hole.PlaceOf(ball, left + first, out Vector3 b, out _) || (b - a).magnitude < Slowest * Eased.Seconds(first))
                    continue;
                if (!hole.PlaceOf(ball, left + second, out Vector3 c, out _))
                    return false;
                float seconds = Eased.Seconds(second - first);
                Vector3 speed = (c - b) / seconds;
                speed.y += gravity * (Eased.Seconds(first) + seconds / 2);
                Vector3 ahead = turn * Vector3.forward;
                float aside = Mathf.DeltaAngle(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Mathf.Atan2(speed.x, speed.z) * Mathf.Rad2Deg);
                degrees = Mathf.Atan2(speed.y, Mathf.Sqrt(speed.x * speed.x + speed.z * speed.z)) * Mathf.Rad2Deg;
                if (!(Mathf.Abs(aside) <= Aside) || degrees < Down || degrees > Up)
                    return false;
                float even = Mathf.Round(degrees / Step) * Step;
                degrees = Mathf.Max(Mathf.Abs(degrees - even) <= Exact ? even : Mathf.Round(degrees), Flattest);
                return true;
            }
            return false;
        }
    }

    /// <summary>What a club can hit, by where the player stands.</summary>
    internal struct SwingReach
    {
        /// <summary>In metres, as the player is turned. A giant has a place of their own.</summary>
        internal Vector3 Center, Size, GiantCenter, GiantSize;
        internal float BallRadius;

        /// <summary>Whether the ball is where a swing would hit it, as PlayerGolfer.UpdateSwingTrajectoryPreview asks it.</summary>
        internal readonly bool Has(Vector3 ball, Vector3 player, Quaternion turn, bool isGiant)
        {
            Vector3 away = Rotation.Conjugate(turn) * (ball - player) - (isGiant ? GiantCenter : Center), half = (isGiant ? GiantSize : Size) / 2;
            var over = new Vector3(Mathf.Max(Mathf.Abs(away.x) - half.x, 0), Mathf.Max(Mathf.Abs(away.y) - half.y, 0), Mathf.Max(Mathf.Abs(away.z) - half.z, 0));
            return over.sqrMagnitude <= BallRadius * BallRadius;
        }
    }
}
