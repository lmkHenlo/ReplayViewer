using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    internal enum LineKind { Heading, Start, Event, Below, Note }

    /// <summary>A line of the list of events.</summary>
    internal readonly struct EventLine
    {
        internal readonly LineKind Kind;
        /// <summary>The replay's number of its hole, from 0.</summary>
        internal readonly int Hole;
        /// <summary>Its number among all events of the hole.</summary>
        internal readonly int Event;
        /// <summary>How far below the first line it begins.</summary>
        internal readonly int Y;
        /// <summary>What a note says.</summary>
        internal readonly string Words;

        internal EventLine(LineKind kind, int hole, int y, int number = -1, string words = null)
        {
            Kind = kind;
            Hole = hole;
            Y = y;
            Event = number;
            Words = words;
        }
    }

    /// <summary>
    /// The list of holes and their events: which holes are open, which events the filters leave, which one is chosen and what
    /// is seen of it all. It stays the same from hole to hole. There can be thousands of lines, so whoever shows them asks for
    /// the ones that are seen.
    /// </summary>
    internal sealed class EventLines
    {
        private const string Reading = "Reading...", Nothing = "No events", Lost = "Parts of this hole are damaged.";
        /// <summary>So much is seen above an event that comes into view.</summary>
        private const int Above = 4 * ViewerLook.EventStep;
        /// <summary>So much of a hole is in view at least when it comes into view.</summary>
        private const int Comfort = ViewerLook.HeadingStep + 4 * ViewerLook.EventStep;

        private readonly bool[] _isOpen;
        private readonly Func<int, bool> _canOpen;
        private readonly Func<int, HoleEvents> _known;
        private readonly List<EventLine> _lines = new List<EventLine>();
        private int _below;
        private float _room;
        /// <summary>All holes were opened at once. Until the list is moved, the chosen event stays where it is while they are read.</summary>
        private bool _keepsChosen;

        /// <param name="canOpen">Whether a hole can be played.</param>
        /// <param name="known">What is known of a hole's events. Null while they are still to be read.</param>
        internal EventLines(int holes, Func<int, bool> canOpen, Func<int, HoleEvents> known)
        {
            _isOpen = new bool[holes];
            _canOpen = canOpen;
            _known = known;
            Refresh();
        }

        internal IReadOnlyList<EventLine> All => _lines;
        /// <summary>Of all lines together.</summary>
        internal int Height { get; private set; }
        /// <summary>Another number whenever something looks different.</summary>
        internal int Version { get; private set; }

        /// <summary>Only events of players with this name. Null for everyone's.</summary>
        internal string Player { get; private set; }
        internal EventGroup Group { get; private set; }
        /// <summary>Another number whenever they are others.</summary>
        internal int Filtered { get; private set; }

        /// <summary>The event that was clicked last.</summary>
        internal (int Hole, int Event)? Chosen { get; private set; }

        /// <summary>How far the list is scrolled, and how much of it can be seen.</summary>
        internal float Scroll { get; private set; }
        internal float Room
        {
            set
            {
                if (_room == value)
                    return;
                _room = value;
                ScrollTo(Scroll);
                Version++;
            }
        }

        /// <summary>How high what is below the chosen event is: more words about it, and its buttons. 0 for nothing.</summary>
        internal int Below
        {
            get => _below;
            set
            {
                if (_below == value)
                    return;
                _below = value;
                Refresh();
            }
        }

        internal bool IsOpen(int hole) => _isOpen[hole] && _canOpen(hole);

        /// <summary>Somebody wants to see a hole's events, and they have to be read for that.</summary>
        internal bool IsWanted(int hole) => IsOpen(hole) && _known(hole) == null;

        internal bool IsChosen(in EventLine line) => line.Kind == LineKind.Event && Chosen is (int hole, int number) && hole == line.Hole && number == line.Event;

        /// <returns>False for a hole that can't be opened.</returns>
        internal bool Toggle(int hole)
        {
            if (hole < 0 || hole >= _isOpen.Length || !_canOpen(hole))
                return false;
            _isOpen[hole] = !_isOpen[hole];
            _keepsChosen = false;
            Refresh();
            if (_isOpen[hole])
                Reveal(hole);
            return true;
        }

        internal void Open(int hole)
        {
            if (!_isOpen[hole])
                Toggle(hole);
        }

        /// <summary>A hole is closed that could be open.</summary>
        internal bool CanOpenAll => Any(false);

        /// <summary>A hole is open.</summary>
        internal bool CanCloseAll => Any(true);

        private bool Any(bool open)
        {
            for (int hole = 0; hole < _isOpen.Length; hole++)
                if (_isOpen[hole] == open && _canOpen(hole))
                    return true;
            return false;
        }

        /// <summary>
        /// Opens every hole that can be opened, and what is in view stays there: the chosen event, or else the top line. Or closes
        /// all of them, which leads to the top.
        /// </summary>
        internal void OpenAll(bool open)
        {
            if (!Any(!open))
                return;
            for (int hole = 0; hole < _isOpen.Length; hole++)
                _isOpen[hole] = open && _canOpen(hole);
            _keepsChosen = open;
            if (!open)
                Scroll = 0;
            Refresh();
        }

        /// <summary>A hole is shown from now on. An event that was chosen in another is no longer.</summary>
        internal void Comes(int hole)
        {
            // One that is too big ends early, and only then is it known that there is less of it.
            if (Chosen?.Hole != hole || !(Chosen?.Event < _known(hole)?.List?.All.Count))
                Chosen = null;
            Open(hole);
            Refresh();
            int chosen = Chosen == null ? -1 : _lines.FindIndex(line => IsChosen(line));
            if (chosen < 0)
                Reveal(hole);
            else
                Reveal(_lines[chosen].Y, ViewerLook.EventStep, _lines[chosen].Y - Above);
        }

        internal void Choose(int hole, int number)
        {
            Chosen = (hole, number);
            Refresh();
        }

        /// <param name="player">Null for everyone.</param>
        internal void Show(string player, EventGroup group)
        {
            Player = player;
            Group = group;
            Filtered++;
            _keepsChosen = false;
            Refresh();
        }

        /// <summary>To be called when something else is known of a hole. What is seen of the list stays in view as far as it is still there.</summary>
        internal void Refresh()
        {
            EventLine? held = Held();
            _lines.Clear();
            int y = 0;
            for (int hole = 0; hole < _isOpen.Length; hole++)
            {
                Add(LineKind.Heading, hole, ref y, ViewerLook.HeadingStep);
                if (!IsOpen(hole))
                    continue;
                AddLines(hole, _known(hole), ref y);
                y += ViewerLook.AfterLines;
            }
            Height = y;
            Version++;
            if (held is EventLine was)
                foreach (EventLine line in _lines)
                    if (line.Hole == was.Hole && line.Kind == was.Kind && line.Event == was.Event)
                    {
                        Scroll += line.Y - was.Y;
                        break;
                    }
            ScrollTo(Scroll);
        }

        /// <summary>The line that stays where it is seen, whatever comes above it. Null at the top of the list.</summary>
        private EventLine? Held()
        {
            if (_keepsChosen && Chosen != null)
            {
                (int from, int to) = Seen();
                for (int i = from; i < to; i++)
                    if (IsChosen(_lines[i]))
                        return _lines[i];
            }
            return _lines.Count > 0 && Scroll > 0 ? _lines[LineAt(Scroll)] : (EventLine?)null;
        }

        private void Add(LineKind kind, int hole, ref int y, int step, int number = -1, string words = null)
        {
            _lines.Add(new EventLine(kind, hole, y, number, words));
            y += step;
        }

        private void AddLines(int hole, HoleEvents known, ref int y)
        {
            if (known?.Problem != null)
            {
                foreach (string line in known.Problem.Split('\n'))
                    Add(LineKind.Note, hole, ref y, ViewerLook.EventStep, words: line);
                return;
            }
            Add(LineKind.Start, hole, ref y, ViewerLook.EventStep);
            if (known == null)
            {
                Add(LineKind.Note, hole, ref y, ViewerLook.EventStep, words: Reading);
                return;
            }
            bool isEmpty = true;
            IReadOnlyList<MatchEvent> events = known.List.All;
            for (int i = 0; i < events.Count; i++)
            {
                if (!Has(events[i], known))
                    continue;
                isEmpty = false;
                Add(LineKind.Event, hole, ref y, ViewerLook.EventStep, i);
                if (_below > 0 && Chosen == (hole, i))
                    Add(LineKind.Below, hole, ref y, _below, i);
            }
            if (isEmpty)
                Add(LineKind.Note, hole, ref y, ViewerLook.EventStep, words: Nothing);
            if (known.IsPartial)
                Add(LineKind.Note, hole, ref y, ViewerLook.EventStep, words: Lost);
        }

        /// <summary>Whether the filters leave an event.</summary>
        /// <param name="known">What is known of its hole.</param>
        internal bool Has(in MatchEvent e, HoleEvents known)
        {
            // The texts over heads say the same once more.
            if (e.Kind == EventKind.Popup || Group != EventGroup.All && Group != EventList.GroupOf(e.Kind))
                return false;
            return Player == null || e.Actor > 0 && known.NameOf(e.Actor) == Player || e.Target > 0 && known.NameOf(e.Target) == Player;
        }

        /// <summary>The names that the list can be cut down to: of every hole that is known, each once.</summary>
        /// <param name="holes">The one that is shown first.</param>
        /// <param name="chosen">One that has to be among them. It can be null.</param>
        internal static List<string> Names(IEnumerable<HoleEvents> holes, string chosen)
        {
            var names = new List<string>();
            var seen = new HashSet<string>();
            foreach (HoleEvents hole in holes)
                if (hole != null)
                    foreach (string name in hole.Names)
                        if (seen.Add(name))
                            names.Add(name);
            if (chosen != null && seen.Add(chosen))
                names.Add(chosen);
            return names;
        }

        internal void ScrollBy(float by)
        {
            float was = Scroll;
            ScrollTo(Scroll + by);
            if (Scroll == was)
                return;
            _keepsChosen = false;
            Version++;
        }

        private void ScrollTo(float to) => Scroll = Math.Max(Math.Min(to, Height - _room), 0);

        /// <summary>Goes to a hole when too little of it is seen.</summary>
        private void Reveal(int hole)
        {
            int y = _lines.Find(line => line.Kind == LineKind.Heading && line.Hole == hole).Y;
            Reveal(y, Math.Min(Comfort, Height - y), y);
        }

        /// <summary>Goes somewhere when not all of a stretch is seen.</summary>
        private void Reveal(int y, int height, int to)
        {
            if (_room <= 0 || y >= Scroll && y + height <= Scroll + _room)
                return;
            ScrollTo(to);
            _keepsChosen = false;
            Version++;
        }

        /// <summary>The first line that is seen, and the one after the last.</summary>
        internal (int From, int To) Seen()
        {
            if (_lines.Count == 0)
                return (0, 0);
            int from = LineAt(Scroll), to = from;
            while (to < _lines.Count && _lines[to].Y < Scroll + _room)
                to++;
            return (from, to);
        }

        /// <summary>The line at a height of what is seen, or -1.</summary>
        internal int At(float y)
        {
            if (y < 0 || y >= _room || y + Scroll >= Height)
                return -1;
            return LineAt(y + Scroll);
        }

        /// <summary>The last one that begins there or above.</summary>
        private int LineAt(float y)
        {
            int from = 0, to = _lines.Count - 1;
            while (from < to)
            {
                int middle = (from + to + 1) / 2;
                if (_lines[middle].Y <= y)
                    from = middle;
                else
                    to = middle - 1;
            }
            return from;
        }
    }
}
