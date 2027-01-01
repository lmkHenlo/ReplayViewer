using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Somebody whose view can be shown.</summary>
    internal sealed class Watchable
    {
        internal readonly int Id;
        internal readonly string Name;
        /// <summary>Null for you when you only watched: there is no body, but what you saw was saved.</summary>
        internal readonly EntityTrack Track;
        /// <summary>One of their balls shows at some time in the hole.</summary>
        internal readonly bool HasBall;
        private readonly List<EntityTrack> _balls;

        /// <param name="balls">Theirs, as far as they have a place.</param>
        /// <param name="length">The hole's.</param>
        internal Watchable(int id, string name, EntityTrack track, List<EntityTrack> balls, int length)
        {
            Id = id;
            Name = name;
            Track = track;
            _balls = balls;
            HasBall = BallAt(0) != null || BallAt(length) != null;
        }

        /// <summary>What the player is told when they can't be shown.</summary>
        internal string Gone => Called("aren't", "isn't") + " on the hole now.";

        internal string NoBall => Called("have", "has") + " no ball in this hole.";

        private string Called(string you, string they) =>
            Name == Watchables.Nobody ? $"{Name} {you}" : $"{(string.IsNullOrWhiteSpace(Name) ? "That player" : Name)} {they}";

        /// <summary>The one of their balls that shows at a time, or that showed last. Null when they never have one.</summary>
        internal EntityTrack BallAt(int time)
        {
            EntityTrack best = null;
            int bestSeen = 0;
            foreach (EntityTrack ball in _balls)
            {
                if (!LastSeen.Of(ball, time, out int seen))
                    continue;
                // One that is still to come is only better than one that comes later.
                if (best == null || (seen <= time ? bestSeen > time || seen >= bestSeen : seen < bestSeen))
                {
                    best = ball;
                    bestSeen = seen;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// The players of a hole in the order that keys go through them: the one who recorded it first, then the others as the
    /// recording has them, without those who only watched or never had a body.
    /// </summary>
    internal sealed class Watchables
    {
        /// <summary>The place of the one who recorded the replay.</summary>
        internal const int Me = 0;
        /// <summary>What they are called when the replay doesn't say who they were.</summary>
        internal const string Nobody = "You";

        internal readonly List<Watchable> All = new List<Watchable>();
        /// <summary>Everybody's balls, gone through once for all of them.</summary>
        private readonly Dictionary<TrackKey, List<EntityTrack>> _balls = new Dictionary<TrackKey, List<EntityTrack>>();

        internal Watchables(HoleTimeline hole)
        {
            foreach (EntityTrack thing in hole.Entities)
                if (thing.Kind == EntityKind.Ball && thing.HasPlace)
                {
                    List<EntityTrack> theirs = BallsOf(thing.Owner);
                    theirs.Add(thing);
                    _balls[new TrackKey(thing.Owner)] = theirs;
                }
            PlayerRecord me = hole.Info.Players.Find(player => player.Me);
            All.Add(me == null ? new Watchable(0, Nobody, null, BallsOf(0), hole.Length) : Make(me, hole));
            foreach (PlayerRecord player in hole.Info.Players)
                if (!ReferenceEquals(player, me) && !player.Spectator && hole.Entity(player.Id)?.HasPlace == true)
                    All.Add(Make(player, hole));
        }

        private List<EntityTrack> BallsOf(int player) => _balls.TryGetValue(new TrackKey(player), out List<EntityTrack> theirs) ? theirs : new List<EntityTrack>();

        private Watchable Make(PlayerRecord player, HoleTimeline hole)
        {
            EntityTrack track = hole.Entity(player.Id);
            return new Watchable(player.Id, player.Name, track?.HasPlace == true ? track : null, BallsOf(player.Id), hole.Length);
        }

        /// <summary>
        /// The place of somebody from another hole, where everyone has other ids. It is yours when nobody has that name, or more
        /// than one.
        /// </summary>
        internal int Find(string name)
        {
            int found = All.FindIndex(one => one.Name == name);
            return found < 0 || All.FindLastIndex(one => one.Name == name) != found ? Me : found;
        }
    }

    /// <summary>
    /// When a player or a ball was last seen. A camera that is with somebody who is hidden waits there. It depends on the time
    /// alone, so it is the same after a jump and in reverse.
    /// </summary>
    internal static class LastSeen
    {
        /// <summary>A file can say that somebody is hidden over and over. More than this isn't looked through.</summary>
        private const int MostSteps = 1000;

        /// <param name="seen">
        /// That time itself while it shows, else the last moment it did. Before it has ever shown, the first.
        /// </param>
        /// <returns>False for what never shows.</returns>
        internal static bool Of(EntityTrack thing, int time, out int seen)
        {
            seen = time;
            if (Shows(thing, time))
                return true;
            StepTrack steps = thing.Step(StepOf(thing), 0);
            if (steps == null || !thing.HasPlace)
                return false;
            int at = steps.Find(time);
            for (int i = at; i >= 0 && at - i < MostSteps; i--)
                if (IsSeen(thing, steps.Values[i].Value))
                {
                    int end = i == at ? time : steps.Times[i + 1] - 1;
                    int here = thing.Presence.Find(end);
                    if (here >= 0 && !thing.Presence.Values[here])
                        end = thing.Presence.Times[here] - 1;
                    if (end < steps.Times[i])
                        continue;
                    seen = end;
                    return true;
                }
            for (int i = at + 1; i < steps.Count && i - at <= MostSteps; i++)
                if (IsSeen(thing, steps.Values[i].Value))
                {
                    seen = steps.Times[i];
                    return true;
                }
            return false;
        }

        internal static bool Shows(EntityTrack thing, int time)
        {
            if (!thing.HasPlace || !thing.Here(time))
                return false;
            StepTrack steps = thing.Step(StepOf(thing), 0);
            return steps != null && steps.Find(time) >= 0 && IsSeen(thing, steps.At(time));
        }

        private static StepKind StepOf(EntityTrack thing) => thing.Kind == EntityKind.Ball ? StepKind.Shown : StepKind.Look;

        private static bool IsSeen(EntityTrack thing, int step) => thing.Kind == EntityKind.Ball ? step == 1 : ((Look)step & (Look.Visible | Look.SmokeHidden)) != 0;
    }
}
