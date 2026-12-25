using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Whose screen a replay shows: yours, or that of the player you watched.</summary>
    internal sealed class Viewer
    {
        internal readonly HoleTimeline Hole;
        /// <summary>Null when the replay doesn't say who recorded it.</summary>
        private readonly EntityTrack _me;
        private readonly bool _hasTeam, _hasTeams;

        internal Viewer(HoleTimeline hole)
        {
            Hole = hole;
            PlayerRecord me = hole.Info.Players.Find(player => player.Me);
            _me = me == null ? null : hole.Entity(me.Id);
            _hasTeams = hole.Info.Mode == HoleInfo.Teams;
            _hasTeam = me != null && !me.Spectator && _hasTeams;
        }

        /// <summary>The team whose colours your display has, by the game's number. 0 for none.</summary>
        internal int TeamAt(int time) => _hasTeam ? TeamOf(_me, time) : 0;

        /// <summary>The same for the display of any player.</summary>
        internal int TeamOf(EntityTrack player, int time) => _hasTeams ? ScreenTints.TeamOf(player?.Step(StepKind.Team, 0)?.At(time) ?? 0) : 0;

        /// <summary>You were out of the hole and watched somebody, so your screen was about them.</summary>
        internal bool Watches(int time) => Watched(time) != 0;

        private int Watched(int time) => Hole.Screen.Has(time, ScreenSlots.Watched) ? Hole.Screen.Whole(time, ScreenSlots.Watched, 0, SegmentCodec.MaxNumber) : 0;

        /// <summary>The player that distances are measured from and whose items the slots show. Null when nobody is.</summary>
        internal EntityTrack PlayerAt(int time)
        {
            int watched = Watched(time);
            EntityTrack player = watched == 0 ? null : Hole.Entity(watched);
            return player != null && player.Kind == EntityKind.Player ? player : _me;
        }
    }

    /// <summary>What you locked on to in a hole, and when.</summary>
    internal sealed class LockOns
    {
        /// <summary>Several times what a hole has. A file can hold more.</summary>
        private const int Most = 200;
        /// <summary>The place can't be further from the thing than this, in metres.</summary>
        private const float Furthest = 100;

        /// <summary>A thing that was locked on at least once.</summary>
        internal sealed class Target
        {
            internal readonly EntityTrack Thing;
            private readonly CallTrack _times;
            /// <summary>For each of them, when it was locked on. Another place on it isn't another target.</summary>
            private readonly int[] _since;

            internal Target(EntityTrack thing, CallTrack times)
            {
                Thing = thing;
                _times = times;
                _since = new int[times.Count];
                for (int i = 0; i < _since.Length; i++)
                    _since[i] = i > 0 && times.Values[i - 1].X > 0 ? _since[i - 1] : times.Times[i];
            }

            /// <summary>Whether it is locked on, and where.</summary>
            /// <param name="chest">The game puts it on the chest of a player, wherever that is. The place is the player's own then.</param>
            /// <param name="since">For how many seconds.</param>
            internal bool At(int time, HoleTimeline hole, out bool chest, out Vector3 at, out float since)
            {
                chest = false;
                at = default;
                since = 0;
                if (!Thing.Here(time) || !_times.At(time, out CallSample now) || now.X <= 0 || !hole.PlaceOf(Thing, time, out Vector3 place, out Quaternion turn))
                    return false;
                since = Eased.Seconds(time - _since[_times.Find(time)]);
                chest = now.Y > 0;
                at = chest ? place : place + turn * Vector3.ClampMagnitude(new Vector3(Near(now.A.x), Near(now.A.y), Near(now.A.z)), Furthest);
                return true;
            }

            private static float Near(float way) => Mathf.Clamp(way, -Furthest, Furthest);
        }

        internal readonly List<Target> All = new List<Target>();

        internal static bool Any(HoleTimeline hole)
        {
            foreach (EntityTrack thing in hole.Entities)
                if (thing.Call(RigTables.LockedOn) != null)
                    return true;
            return false;
        }

        internal LockOns(HoleTimeline hole)
        {
            foreach (EntityTrack thing in hole.Entities)
            {
                CallTrack times = thing.Call(RigTables.LockedOn);
                if (times == null || times.Count == 0)
                    continue;
                if (All.Count == Most)
                {
                    Notices.SayTooMany();
                    break;
                }
                All.Add(new Target(thing, times));
            }
        }
    }
}
