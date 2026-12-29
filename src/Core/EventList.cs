using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What a list of events can be cut down to.</summary>
    internal enum EventGroup { All, Hits, Knockouts, Scores, Chat }

    /// <summary>A place in time to go to: where the clock lands, and what is about to be seen from there.</summary>
    internal sealed class EventPlace
    {
        /// <summary>The one that is seen first, playing on from there.</summary>
        internal readonly MatchEvent First;
        /// <summary>In ticks.</summary>
        internal readonly int Landing;
        /// <summary>How many more events come at nearly the same moment.</summary>
        internal int Others;

        internal EventPlace(MatchEvent first, int landing)
        {
            First = first;
            Landing = landing;
        }
    }

    /// <summary>
    /// What happened in a hole, and the places in time to go to for it. An event is reached a little early, so that it can be
    /// seen coming: before it, or after it for a clock that runs backward. Everything goes by the clock that it is asked with.
    /// </summary>
    internal sealed class EventList
    {
        /// <summary>How long before it is seen an event is reached.</summary>
        internal const int Early = 5 * Ticks.PerSecond;
        /// <summary>
        /// Playing goes on after a jump. So a place that the clock has run away from for only so long, as the player counts it,
        /// is the one where you are.
        /// </summary>
        private const int JustNow = Ticks.PerSecond;
        /// <summary>Places are at least this far apart.</summary>
        private const int Apart = Ticks.PerSecond / 2;

        /// <summary>The places for one direction, where the clock lands for an event in it, and nothing of the other.</summary>
        private sealed class Way
        {
            /// <summary>In order of time.</summary>
            internal readonly List<EventPlace> Places = new List<EventPlace>();
            private readonly bool _reverse;
            private readonly int _length;

            internal Way(List<MatchEvent> events, int length, bool reverse)
            {
                _reverse = reverse;
                _length = length;
                // In the order they are seen, so that the first of a place is the one that comes first.
                for (int i = 0; i < events.Count; i++)
                    Add(events[reverse ? events.Count - 1 - i : i]);
                if (reverse)
                    Places.Reverse();
            }

            private void Add(MatchEvent e)
            {
                // There can be a lot of these, and nobody looks for one.
                if (e.Kind == EventKind.QuickChat || e.Kind == EventKind.Popup)
                    return;
                EventPlace last = Places.Count == 0 ? null : Places[Places.Count - 1];
                int landing = Landing(e);
                // From the first of a place on, or a row of events would be one place without end.
                if (last != null && Math.Abs(landing - last.Landing) < Apart)
                    last.Others++;
                else
                    Places.Add(new EventPlace(e, landing));
            }

            internal int Landing(MatchEvent e) => (int)Math.Min(Math.Max((long)e.Time + (_reverse ? Early : -Early), 0), _length);
        }

        private readonly List<MatchEvent> _all = new List<MatchEvent>();
        private readonly Way _forward, _backward;

        /// <param name="events">
        /// In order of time. Those of a kind that only a newer version knows are left out, and so is what a file has from
        /// before or after the hole.
        /// </param>
        /// <param name="length">The hole's, in ticks.</param>
        internal EventList(IReadOnlyList<MatchEvent> events, int length)
        {
            for (int i = 0; i < events.Count; i++)
                if (events[i].Kind >= EventKind.ItemHit && events[i].Kind <= EventKind.Left && events[i].Time >= 0 && events[i].Time <= length)
                    _all.Add(events[i]);
            _forward = new Way(_all, length, false);
            _backward = new Way(_all, length, true);
        }

        /// <summary>In order of time.</summary>
        internal IReadOnlyList<MatchEvent> All => _all;

        /// <summary>Nothing happened that can be told of: at most there are texts over heads, which only show up there.</summary>
        internal bool IsBare => _all.TrueForAll(e => e.Kind == EventKind.Popup);

        /// <param name="player">Only the events that this one did or that happened to them. 0 or less for everyone's.</param>
        internal IEnumerable<MatchEvent> Where(int player, EventGroup group)
        {
            foreach (MatchEvent e in _all)
                if ((player <= 0 || e.Actor == player || e.Target == player) && (group == EventGroup.All || group == GroupOf(e.Kind)))
                    yield return e;
        }

        /// <summary>The group that a kind is in beside <see cref="EventGroup.All"/>, or that when it is in no other.</summary>
        internal static EventGroup GroupOf(EventKind kind)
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

        /// <summary>The next place later in the hole, or null. For a clock that runs backward that is where it comes from.</summary>
        internal EventPlace Next(Transport clock)
        {
            long after = (int)clock.Time + (clock.Reverse ? Grace(clock) : 0);
            foreach (EventPlace place in WayOf(clock).Places)
                if (place.Landing > after)
                    return place;
            return null;
        }

        /// <summary>The next place earlier in the hole, or null.</summary>
        internal EventPlace Previous(Transport clock)
        {
            long before = (int)clock.Time - (clock.Reverse ? 0 : Grace(clock));
            List<EventPlace> places = WayOf(clock).Places;
            for (int i = places.Count - 1; i >= 0; i--)
                if (places[i].Landing < before)
                    return places[i];
            return null;
        }

        /// <summary>The time that a clock goes to for one event, in ticks.</summary>
        internal int Landing(MatchEvent e, Transport clock) => WayOf(clock).Landing(e);

        private Way WayOf(Transport clock) => clock.Reverse ? _backward : _forward;

        /// <summary>How far the clock has gone in the time that it takes to press a key again. While it is paused it goes nowhere.</summary>
        private static long Grace(Transport clock) => clock.Playing ? (long)(JustNow * Math.Max(1, clock.Speed)) : 0;
    }
}
