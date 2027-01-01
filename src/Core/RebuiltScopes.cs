using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the game's own settings say about the view through a railgun's scope.</summary>
    internal struct ScopeRules
    {
        /// <summary>How high over the feet it is, in metres, however big somebody is.</summary>
        internal float Height;
        /// <summary>How much it shows when it comes up, in degrees from top to bottom, how much after that, and in how many seconds it gets there.</summary>
        internal float FirstFov, LastFov, Seconds;
    }

    /// <summary>Once that somebody looks through a scope.</summary>
    internal sealed class ScopeStay
    {
        internal int From, To;
        /// <summary>Where the beam went if it ended with a shot, and when that was. Null when it didn't.</summary>
        internal Vector3? Hit;
        /// <summary>Where the beam went through other players on its way. Null when it didn't.</summary>
        internal List<Vector3> Passed;
        internal int Fired;
    }

    /// <summary>
    /// When other players look through the scope of a railgun, and what they see there. The game doesn't say so, but by its rules
    /// (PlayerInventory.UpdateIsInFirstPersonAim) whoever aims one looks through its scope until they begin to charge it. From then
    /// on they could let go of the scope without anybody else knowing. Here they don't.
    /// </summary>
    internal sealed class RebuiltScopes
    {
        private const string Shot = "RailgunShoot", ShotEnd = "RailgunShootEnd";
        /// <summary>So long after the start of an aim it isn't known yet where they look, as the turn of their body comes late over the network, and so
        /// long before its end not any more, as what is worked out goes back to looking level then. In ticks.</summary>
        private const int Turning = 3 * AimTrack.Interval, Leveling = 2 * AimTrack.Interval;
        /// <summary>The look is the middle of what it is so many ticks before and after, and so many steps are looked at each way.</summary>
        private const int Around = 2 * AimTrack.Interval, Steps = 4;
        /// <summary>In the last so many ticks before a shot the look goes over to where that went.</summary>
        private const int Settling = Ticks.PerSecond / 2;
        /// <summary>A shot is seen at most so many ticks from the end of an aim. It begins about so far in front of the one whose it is, and at most so far from there. In metres.</summary>
        private const int Apart = Ticks.PerSecond / 5;
        private const float Barrel = 1, Reach = 2;
        /// <summary>A beam goes through somebody when it is at most so far beside the middle of their body, and so far over or under that, in metres. That is a
        /// little more than they are big, since they were seen elsewhere by the one who shot.</summary>
        private const float Beside = 1, Over = 1.3f, Middle = .9f;
        /// <summary>What is further beside where they seemed to look isn't what they aimed at, in degrees.</summary>
        private const float Believable = 10;
        /// <summary>How far a beam goes that nothing stopped, in metres.</summary>
        private const float Far = 500;
        /// <summary>A file can say any number. More aims of one player and more shots in a hole than that aren't looked at.</summary>
        private const int Most = 1000;

        private readonly HoleTimeline _hole;
        private readonly ScopeRules _rules;
        private readonly Dictionary<int, List<ScopeStay>> _all = new Dictionary<int, List<ScopeStay>>();
        /// <summary>Where the shots of the hole began and went, and whose they were. Null until somebody has aimed.</summary>
        private List<(int Time, int By, Vector3 From, Vector3 To)> _shots;

        internal RebuiltScopes(HoleTimeline hole, in ScopeRules rules)
        {
            _hole = hole;
            _rules = rules;
        }

        /// <summary>The time that a player looks through a scope now. Null when they don't, or when it can't be told where they look.</summary>
        internal ScopeStay At(EntityTrack player, int time)
        {
            List<ScopeStay> all = Of(player);
            int low = 0, high = all.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (all[middle].From <= time)
                    low = middle;
                else
                    high = middle - 1;
            }
            if (all.Count == 0 || time < all[low].From || time >= all[low].To || !LastSeen.Shows(player, time))
                return null;
            player.Pose.At(time, out _, out _, out int carrier, out _);
            return carrier == 0 && ((Look)(player.Step(StepKind.Look, 0)?.At(time) ?? 0) & Look.KnockedOut) == 0 ? all[low] : null;
        }

        /// <summary>All of them in a hole, in order of time.</summary>
        internal List<ScopeStay> Of(EntityTrack player)
        {
            if (_all.TryGetValue(player.Id, out List<ScopeStay> all))
                return all;
            _all.Add(player.Id, all = new List<ScopeStay>());
            if (!player.HasPlace)
                return all;
            var screen = new RebuiltScreen(new MemoryBudget());
            RebuiltCrosshair.Add(screen, player);
            NumberTrack aimed = screen.Track.Slot(ScreenSlots.Crosshair);
            for (int i = 0; i < aimed?.Count && all.Count < Most; i++)
            {
                if ((int)aimed.Values[i] != CrosshairState.Railgun)
                    continue;
                var stay = new ScopeStay { From = aimed.Times[i], To = i + 1 < aimed.Count ? aimed.Times[i + 1] : int.MaxValue };
                FindShot(player, stay);
                all.Add(stay);
            }
            return all;
        }

        private void FindShot(EntityTrack player, ScopeStay stay)
        {
            _shots ??= Shots();
            int nearest = Apart + 1;
            Vector3 start = default;
            foreach ((int time, int by, Vector3 from, Vector3 to) in _shots)
            {
                int apart = Math.Abs(time - stay.To);
                if (by != player.Id || time < stay.From || apart >= nearest)
                    continue;
                nearest = apart;
                stay.Hit = to;
                stay.Fired = time;
                start = from;
            }
            // Only for the one it was: this goes through all players, and a file can hold shots that each come closer.
            if (stay.Hit is Vector3 hit)
                stay.Passed = Passed(player, stay.Fired, start, hit);
        }

        /// <summary>
        /// The beam begins beside the scope, and only what stopped it is at its end. So whoever aimed at somebody close by didn't look
        /// at the end of it, but at where it went through them.
        /// </summary>
        private List<Vector3> Passed(EntityTrack player, int time, Vector3 from, Vector3 to)
        {
            List<Vector3> passed = null;
            float length = (to - from).magnitude;
            Vector3 way = (to - from) / length;
            foreach (EntityTrack other in _hole.Entities)
            {
                if (other.Kind != EntityKind.Player || other == player || !other.HasPlace || !LastSeen.Shows(other, time) || !_hole.PlaceOf(other, time, out Vector3 place, out _))
                    continue;
                float size = Followed.SizeOf(other, time);
                Vector3 middle = place + Vector3.up * Middle * size;
                float ahead = Vector3.Dot(middle - from, way);
                Vector3 there = from + way * ahead, off = there - middle;
                if (ahead > 0 && ahead < length && off.x * off.x + off.z * off.z <= Beside * Beside * size * size && Mathf.Abs(off.y) <= Over * size)
                    (passed ??= new List<Vector3>()).Add(there);
            }
            return passed;
        }

        /// <summary>Whose shot it is: of all who had a railgun in their hands, the one who stood closest behind it. 0 when nobody did.</summary>
        private int ShotBy(int time, Vector3 from, Vector3 way)
        {
            int by = 0;
            float closest = Reach;
            foreach (EntityTrack player in _hole.Entities)
            {
                if (player.Kind != EntityKind.Player || !player.HasPlace || !(player.Step(StepKind.RightHand, 0) is StepTrack hand))
                    continue;
                if (hand.At(time) != (int)EquipmentType.Railgun && hand.At(time - Apart) != (int)EquipmentType.Railgun || !_hole.PlaceOf(player, time, out Vector3 place, out _))
                    continue;
                float apart = (from - way * Barrel - place - Vector3.up * _rules.Height).magnitude;
                if (!(apart < closest))
                    continue;
                closest = apart;
                by = player.Id;
            }
            return by;
        }

        private List<(int, int, Vector3, Vector3)> Shots()
        {
            var ends = new List<(int Time, Vector3 At)>();
            var shots = new List<(int, int, Vector3, Vector3)>();
            foreach (EntityTrack effect in _hole.Entities)
                if (effect.Kind == EntityKind.Effect && effect.Key == ShotEnd && ends.Count < Most && effect.HasPlace && _hole.PlaceOf(effect, effect.Presence.Times[0], out Vector3 at, out _))
                    ends.Add((effect.Presence.Times[0], at));
            foreach (EntityTrack effect in _hole.Entities)
            {
                if (effect.Kind != EntityKind.Effect || effect.Key != Shot || shots.Count == Most || !effect.HasPlace)
                    continue;
                int time = effect.Presence.Times[0];
                if (!_hole.PlaceOf(effect, time, out Vector3 from, out Quaternion turn))
                    continue;
                Vector3 way = turn * Vector3.forward, to = from + way * Far;
                // One that was stopped has an effect there as well, which is on its line.
                float closest = 1;
                foreach ((int ended, Vector3 at) in ends)
                {
                    float ahead = Vector3.Dot(at - from, way), beside = (at - from - way * ahead).magnitude;
                    if (Math.Abs(ended - time) > Apart || !(ahead > 0) || !(beside < closest))
                        continue;
                    closest = beside;
                    to = at;
                }
                shots.Add((time, ShotBy(time, from, way), from, to));
            }
            return shots;
        }

        /// <summary>The view through the scope.</summary>
        /// <param name="aim">Where their camera pointed.</param>
        /// <param name="place">Where their feet are.</param>
        internal CameraPose View(EntityTrack player, ScopeStay stay, AimTrack aim, Vector3 place, int time)
        {
            // Until it is known where they look they look there already, and in the end they still look where they did.
            int first = stay.From + Math.Min(Turning, (stay.To - stay.From) / 2), last = Math.Max(stay.To - Leveling, first);
            Steady(aim, first, last, time, out float yaw, out float pitch);
            if (stay.Hit is Vector3 hit && _hole.PlaceOf(player, stay.Fired, out Vector3 then, out _))
            {
                then += Vector3.up * _rules.Height;
                Steady(aim, first, last, last, out float yawThen, out float pitchThen);
                float beside = 0, below = 0, off = Believable * Believable;
                bool isBelieved = false;
                // They looked at some place on the beam. Of those where something was it is taken to be the one closest to where they seemed to look.
                for (int i = -1; i < (stay.Passed?.Count ?? 0); i++)
                {
                    Vector3 way = (i < 0 ? hit : stay.Passed[i]) - then;
                    float yawOff = Rotation.Between(yawThen, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
                    float pitchOff = -Mathf.Atan2(way.y, Mathf.Sqrt(way.x * way.x + way.z * way.z)) * Mathf.Rad2Deg - pitchThen;
                    // Written so that a number that is none is no shot of theirs.
                    if (!(yawOff * yawOff + pitchOff * pitchOff <= off))
                        continue;
                    off = yawOff * yawOff + pitchOff * pitchOff;
                    (beside, below) = (yawOff, pitchOff);
                    isBelieved = true;
                }
                if (isBelieved)
                {
                    float share = EyeLook.Smooth(Mathf.Clamp01(1 - (last - (float)time) / Settling));
                    yaw += beside * share;
                    pitch += below * share;
                }
            }
            return new CameraPose
            {
                P = place + Vector3.up * _rules.Height, R = Rotation.FromAngles(Rotation.Between(0, yaw), Mathf.Clamp(pitch, -FreeFly.Steepest, FreeFly.Steepest)),
                Fov = Mathf.Clamp(Mathf.Lerp(_rules.FirstFov, _rules.LastFov, new Ease(_rules.Seconds, EaseKind.Out).After(time - stay.From)), Zoom.Least, Zoom.Most),
            };
        }

        /// <summary>Close up every little step shows, so it is the middle of what they looked at around that time, but of nothing from before the first or after the last.</summary>
        private static void Steady(AimTrack aim, int first, int last, int time, out float yaw, out float pitch)
        {
            time = Mathf.Clamp(time, first, last);
            aim.At(time, out yaw, out pitch);
            int around = Math.Min(Around, Math.Min(time - first, last - time));
            float beside = 0, below = 0, all = Steps + 1;
            for (int i = 1; i <= Steps; i++)
            {
                float counts = Steps + 1 - i;
                aim.At(time - around * i / Steps, out float yawBefore, out float pitchBefore);
                aim.At(time + around * i / Steps, out float yawAfter, out float pitchAfter);
                beside += counts * (Rotation.Between(yaw, yawBefore) + Rotation.Between(yaw, yawAfter));
                below += counts * (pitchBefore - pitch + pitchAfter - pitch);
                all += 2 * counts;
            }
            yaw += beside / all;
            pitch += below / all;
        }
    }
}
