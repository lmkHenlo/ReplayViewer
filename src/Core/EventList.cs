using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What a list of events can be cut down to.</summary>
    internal enum EventGroup { All, Hits, Knockouts, Scores, Chat }

    /// <summary>
    /// What happened in a hole, and the places in time to go to for it. An event is reached a little early, so that it can be
    /// seen coming. Those that are reached at nearly the same moment, such as the three knockouts of one rocket, are one place.
    /// </summary>
    internal sealed class EventList
    {
        /// <summary>How long before an event it is reached.</summary>
        private const int Early = 5 * Ticks.PerSecond;
        /// <summary>
        /// Playing goes on after a jump. So a place that the clock has only just run away from counts as the one where you are.
        /// </summary>
        private const int JustNow = Ticks.PerSecond;
        /// <summary>Places are at least this far apart.</summary>
        private const int Apart = Ticks.PerSecond / 2;

        /// <summary>In order of time: the first event of each place, and how many more there are.</summary>
        private readonly List<(MatchEvent First, int Others)> _places = new List<(MatchEvent, int)>();
        private readonly List<MatchEvent> _all = new List<MatchEvent>();

        /// <param name="events">In order of time. Those of a kind that only a newer version knows are left out.</param>
        internal EventList(IReadOnlyList<MatchEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                if (e.Kind < EventKind.ItemHit || e.Kind > EventKind.Left)
                    continue;
                _all.Add(e);
                // There can be a lot of these, and nobody looks for one.
                if (e.Kind == EventKind.QuickChat || e.Kind == EventKind.Popup)
                    continue;
                int last = _places.Count - 1;
                // From the first of a place on, or a row of events would be one place without end.
                if (last >= 0 && JumpTime(e) - JumpTime(_places[last].First) < Apart)
                    _places[last] = (_places[last].First, _places[last].Others + 1);
                else
                    _places.Add((e, 0));
            }
        }

        /// <summary>In order of time.</summary>
        internal IReadOnlyList<MatchEvent> All => _all;

        /// <param name="player">Only the events that this one did or that happened to them. 0 or less for everyone's.</param>
        internal IEnumerable<MatchEvent> Where(int player, EventGroup group)
        {
            foreach (MatchEvent e in _all)
                if ((player <= 0 || e.Actor == player || e.Target == player) && (group == EventGroup.All || group == GroupOf(e.Kind)))
                    yield return e;
        }

        /// <summary>The group that a kind is in beside <see cref="EventGroup.All"/>, or that when it is in no other.</summary>
        private static EventGroup GroupOf(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.ItemHit:
                case EventKind.Deflection:
                case EventKind.SelfDeflection:
                    return EventGroup.Hits;
                case EventKind.Knockout:
                case EventKind.SelfKnockout:
                case EventKind.Elimination:
                case EventKind.SelfElimination:
                case EventKind.Domination:
                case EventKind.Revenge:
                    return EventGroup.Knockouts;
                case EventKind.Finished:
                    return EventGroup.Scores;
                case EventKind.QuickChat:
                    return EventGroup.Chat;
                default:
                    return EventGroup.All;
            }
        }

        /// <summary>The first event of the next place to go to. Null when there is none ahead.</summary>
        /// <param name="reverse">The clock runs backward, so what was reached last is a little ahead by now.</param>
        internal MatchEvent? Next(int time, bool reverse = false)
        {
            long after = time + (reverse ? (long)JustNow : 0);
            foreach ((MatchEvent first, _) in _places)
                if (JumpTime(first) > after)
                    return first;
            return null;
        }

        /// <summary>The first event of the place before. Null when there is none.</summary>
        /// <param name="reverse">The clock runs backward, and away from what was reached last.</param>
        internal MatchEvent? Previous(int time, bool reverse = false)
        {
            long before = time - (reverse ? 0 : (long)JustNow);
            for (int i = _places.Count - 1; i >= 0; i--)
                if (JumpTime(_places[i].First) < before)
                    return _places[i].First;
            return null;
        }

        /// <summary>How many more events there are at the place that one is the first of.</summary>
        internal int Others(MatchEvent first)
        {
            foreach ((MatchEvent one, int others) in _places)
                if (JumpTime(one) == JumpTime(first))
                    return others;
            return 0;
        }

        /// <summary>The time to go to for an event, in ticks.</summary>
        internal static int JumpTime(MatchEvent e) => Math.Max(e.Time, Early) - Early;
    }
}
