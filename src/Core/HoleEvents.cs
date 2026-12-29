using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// What the list of events needs of a hole: what happened, and who the players were. It is small, and holds on to nothing
    /// else of the hole. When that can't be read, it says why.
    /// </summary>
    internal sealed class HoleEvents
    {
        internal readonly EventList List;
        /// <summary>In the order of the recording, each once and without blank ones.</summary>
        internal readonly List<string> Names = new List<string>();
        /// <summary>Parts of the hole were damaged, so events can be missing.</summary>
        internal readonly bool IsPartial;
        /// <summary>Why nothing is known of it. Null when something is.</summary>
        internal readonly string Problem;
        private readonly Dictionary<int, string> _nameOf = new Dictionary<int, string>();

        internal HoleEvents(EventList list, IReadOnlyList<PlayerRecord> players, bool isPartial)
        {
            List = list;
            IsPartial = isPartial;
            for (int i = 0; i < players.Count; i++)
            {
                string name = players[i].Name ?? "";
                if (_nameOf.TryAdd(players[i].Id, name) && !string.IsNullOrWhiteSpace(name) && !Names.Contains(name))
                    Names.Add(name);
            }
        }

        internal HoleEvents(string problem) => Problem = problem;

        /// <summary>Null for somebody who isn't known.</summary>
        internal string NameOf(int player) => _nameOf.TryGetValue(player, out string name) ? name : null;
    }

    /// <summary>
    /// Reads the events of a hole that isn't shown, one segment at a time, so that it can stop at any moment for something
    /// more urgent and go on later. A file is checked as for playing it.
    /// </summary>
    internal sealed class EventReading
    {
        /// <summary>What one event takes, and one player. They are kept for as long as the replay is open.</summary>
        private const int EventBytes = 200, PlayerBytes = 400;

        private readonly ReplayReader _reader;
        private readonly HoleIndex _index;
        private readonly MemoryBudget _kept;
        private readonly List<MatchEvent> _events = new List<MatchEvent>();
        private readonly List<PlayerRecord> _players = new List<PlayerRecord>();
        private readonly Dictionary<TrackKey, int> _at = new Dictionary<TrackKey, int>();
        private HoleParts _parts;

        /// <param name="kept">Counts what is kept of all holes together.</param>
        internal EventReading(ReplayReader reader, HoleIndex index, MemoryBudget kept)
        {
            _reader = reader;
            _index = index;
            _kept = kept;
        }

        /// <summary>Reads on for one step. The result, or null while there is more to read.</summary>
        internal HoleEvents Step()
        {
            try
            {
                if (_parts == null)
                {
                    _parts = new HoleParts(_reader, _index, new MemoryBudget());
                    HoleInfo info = _parts.Start(out SegmentData first);
                    Add(info.Players);
                    Add(first);
                    return null;
                }
                if (_parts.Next())
                {
                    if (_parts.Part != null)
                        Add(_parts.Part);
                    return null;
                }
                // As the hole itself has them, so that the same number is the same event.
                HoleTimeline.PutInOrder(_events);
                return new HoleEvents(new EventList(_events, _parts.Length), _players, _parts.LostBlocks > 0);
            }
            catch (ReplayFormatException e)
            {
                return new HoleEvents(e.Message);
            }
        }

        private void Add(SegmentData part)
        {
            Add(part.Players);
            _kept.Take((long)EventBytes * part.Events.Count);
            _events.AddRange(part.Events);
        }

        private void Add(List<PlayerRecord> players)
        {
            foreach (PlayerRecord player in players)
            {
                var key = new TrackKey(player.Id);
                if (_at.TryGetValue(key, out int at))
                    _players[at] = player;
                else if (_players.Count < ReplayLimits.MaxPlayers)
                {
                    _kept.Take(PlayerBytes);
                    _at.Add(key, _players.Count);
                    _players.Add(player);
                }
            }
        }
    }

    /// <summary>
    /// The events of all holes of an open replay. Those of a hole that isn't shown are read once somebody wants to see them,
    /// and kept. All calls are for the game's thread, and none waits.
    /// </summary>
    internal sealed class EventBook
    {
        private readonly HoleEvents[] _known;
        private readonly OpenReplay _replay;
        private readonly MemoryBudget _budget = new MemoryBudget();
        private EventReading _reading;
        private int _hole;
        private System.Threading.Tasks.Task<HoleEvents> _turn;

        internal EventBook(int holes, OpenReplay replay)
        {
            _known = new HoleEvents[holes];
            _replay = replay;
        }

        /// <summary>Null while it isn't read.</summary>
        internal HoleEvents this[int hole] => _known[hole];

        /// <summary>A hole is unpacked as a whole, so nothing has to be read for this one.</summary>
        internal void Keep(int hole, HoleEvents events) => _known[hole] = events;

        /// <summary>To be called every frame while nothing else is to be read.</summary>
        /// <param name="isWanted">Whether somebody wants to see a hole's events.</param>
        /// <returns>Whether another hole is known now.</returns>
        internal bool Step(Func<int, bool> isWanted)
        {
            if (_turn != null)
            {
                if (!_turn.IsCompleted)
                    return false;
                HoleEvents read = _turn.IsFaulted ? new HoleEvents(ReplayFormatException.HoleDamaged) : _turn.Result;
                _turn = null;
                if (read != null)
                {
                    _reading = null;
                    _known[_hole] ??= read;
                    return true;
                }
            }
            if (_reading == null || _known[_hole] != null)
            {
                _hole = Array.FindIndex(_known, one => one == null);
                while (_hole >= 0 && !isWanted(_hole))
                    _hole = Array.FindIndex(_known, _hole + 1, one => one == null);
                _reading = _hole < 0 ? null : _replay.EventsOf(_hole, _budget);
            }
            if (_reading != null)
                _turn = _replay.ReadOn(_reading);
            return false;
        }
    }
}
