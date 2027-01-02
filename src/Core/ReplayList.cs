using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    internal enum ListFilter { All, Hosted, Joined }

    /// <summary>A line of the list: a replay, or the heading over some.</summary>
    internal readonly struct ListLine
    {
        /// <summary>Null for a heading.</summary>
        internal readonly ReplayEntry Entry;
        internal readonly string Heading;
        /// <summary>How far down its top is.</summary>
        internal readonly float Y;

        internal ListLine(ReplayEntry entry, string heading, float y)
        {
            Entry = entry;
            Heading = heading;
            Y = y;
        }

        internal float Height => Entry == null ? ListLook.HeadingHeight : ListLook.RowHeight;
    }

    /// <summary>
    /// What the list of replays shows: which replays under which headings, the one that is selected and how far it is scrolled.
    /// It outlives the screen that shows it, so that the list is as it was after a replay was watched.
    /// </summary>
    internal sealed class ReplayList
    {
        internal const string NoReplays = "No replays yet. Matches you play show up here.";
        internal const string NoneHosted = "None of your replays were hosted.", NoneJoined = "None of your replays were joined.";

        private List<ReplayEntry> _all = new List<ReplayEntry>();
        private readonly List<ListLine> _lines = new List<ListLine>();
        /// <summary>The path of the replay that is selected.</summary>
        private string _selected;
        private bool _isUnread;
        private float _room;
        /// <summary>Where it is rolling to. Null while it stands still.</summary>
        private float? _goal;

        internal IReadOnlyList<ListLine> Lines => _lines;
        internal ListFilter Filter { get; private set; }
        /// <summary>How high all lines are together.</summary>
        internal float Height { get; private set; }
        /// <summary>How far down the top of what is seen is.</summary>
        internal float Scroll { get; private set; }

        internal float MostScroll => Math.Max(Height - _room, 0);

        /// <summary>How much of the list is seen at once.</summary>
        internal float Room
        {
            get => _room;
            set
            {
                _room = value;
                ScrollTo(Scroll);
            }
        }

        /// <summary>The replay that is selected, or null when there is none to select.</summary>
        internal ReplayEntry Selected
        {
            get
            {
                int at = SelectedLine;
                return at < 0 ? null : _lines[at].Entry;
            }
        }

        /// <summary>Its line, or -1.</summary>
        internal int SelectedLine { get; private set; } = -1;

        /// <summary>What to say when no replay is shown. Null when there are some, and when nobody knows.</summary>
        internal string Empty => _lines.Count > 0 || _isUnread ? null : Filter == ListFilter.Hosted ? NoneHosted : Filter == ListFilter.Joined ? NoneJoined : NoReplays;

        internal bool Has(ReplayEntry entry) => _all.Contains(entry);

        /// <summary>Shows other replays. The one that was selected stays selected, or else the one that came after it is.</summary>
        internal void Fill(List<ReplayEntry> all)
        {
            _all = all;
            _isUnread = false;
            Lay();
        }

        /// <summary>The folder couldn't be read. What is shown stays, and without any that doesn't mean that there are none.</summary>
        internal void CantBeRead() => _isUnread = _all.Count == 0;

        /// <summary>Sorts the replays again after one of them was changed.</summary>
        internal void Changed() => Lay();

        /// <summary>One that has been deleted.</summary>
        internal void Remove(ReplayEntry entry)
        {
            _all.Remove(entry);
            Lay();
        }

        internal void Show(ListFilter filter)
        {
            if (filter == Filter)
                return;
            Filter = filter;
            Scroll = 0;
            // Hidden by the filter, it isn't followed by anything: the newest is selected then.
            _lines.Clear();
            SelectedLine = -1;
            Lay();
            Reveal();
        }

        internal void Select(ReplayEntry entry) => Select(entry.Path);

        /// <summary>Selects a replay by its path, if it is shown.</summary>
        internal void SelectIfThere(string path)
        {
            if (LineOf(path) >= 0)
                Select(path);
        }

        private void Select(string path)
        {
            _selected = path;
            SelectedLine = path == null ? -1 : LineOf(path);
        }

        /// <summary>Scrolls as little as it takes to see all of the row that is selected, and the heading right above it.</summary>
        internal void Reveal()
        {
            int at = SelectedLine;
            if (at < 0)
                return;
            float top = at > 0 && _lines[at - 1].Entry == null ? _lines[at - 1].Y : _lines[at].Y;
            float bottom = _lines[at].Y + ListLook.RowHeight;
            if (bottom > Scroll + _room - ListLook.Edge)
                ScrollTo(bottom - _room + ListLook.Edge);
            if (top < Scroll + ListLook.Edge)
                ScrollTo(top - ListLook.Edge);
        }

        internal void ScrollTo(float to)
        {
            _goal = null;
            Scroll = Within(to);
        }

        private float Within(float to) => Math.Min(Math.Max(float.IsNaN(to) ? 0 : to, 0), MostScroll);

        /// <summary>Goes on by so much, softly: see <see cref="Step"/>. What is still to go counts as gone.</summary>
        internal void Roll(float by) => _goal = Within((_goal ?? Scroll) + by);

        /// <summary>Moves on after so many seconds; false when it stands still.</summary>
        internal bool Step(float seconds)
        {
            if (_goal == null)
                return false;
            float left = (_goal.Value - Scroll) * (float)Math.Exp(-RollRate * seconds);
            if (Math.Abs(left) < 0.5f)
                ScrollTo(_goal.Value);
            else
                Scroll = Within(_goal.Value - left);
            return true;
        }

        /// <summary>The first line that is seen, and the one after the last. A line more on both sides comes with them.</summary>
        internal (int From, int To) Seen()
        {
            int low = 0, high = _lines.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_lines[middle].Y + _lines[middle].Height <= Scroll)
                    low = middle + 1;
                else
                    high = middle;
            }
            int to = low;
            while (to < _lines.Count && _lines[to].Y < Scroll + _room)
                to++;
            return (Math.Max(low - 1, 0), Math.Min(to + 1, _lines.Count));
        }

        /// <summary>The most lines that <see cref="Seen"/> ever gives.</summary>
        internal static int MostSeen(float room) => (int)Math.Ceiling(room / ListLook.RowStep) + 1 + Headings + 2;

        internal const int Headings = 3;
        /// <summary>How fast it rolls: by so much of the rest a second.</summary>
        private const float RollRate = 18;

        private int LineOf(string path) => _lines.FindIndex(line => line.Entry?.Path == path);

        private bool IsShown(ReplayEntry e) =>
            Filter == ListFilter.All || e.Info != null && e.Info.WasHost == (Filter == ListFilter.Hosted);

        private void Lay()
        {
            int was = SelectedLine;
            var before = new List<string>(_lines.Count);
            foreach (ListLine line in _lines)
                before.Add(line.Entry?.Path);

            _all.Sort(ReplayLibrary.InOrder);
            _lines.Clear();
            float y = ListLook.Edge;
            y = Add("Pinned", e => e.Info != null && e.Info.Pinned, y);
            y = Add("Recent", e => e.Info != null && !e.Info.Pinned, y);
            y = Add("Can't be read", e => e.Info == null, y);
            Height = _lines.Count == 0 ? 0 : y - ListLook.RowGap + ListLook.Edge;

            Select(_selected);
            if (SelectedLine < 0)
                Select(Next(before, was) ?? Newest());
            ScrollTo(Scroll);
        }

        private float Add(string heading, Predicate<ReplayEntry> isOne, float y)
        {
            List<ReplayEntry> found = _all.FindAll(e => IsShown(e) && isOne(e));
            if (found.Count == 0)
                return y;
            _lines.Add(new ListLine(null, $"{heading} ({found.Count})", y));
            y += ListLook.HeadingHeight;
            foreach (ReplayEntry e in found)
            {
                _lines.Add(new ListLine(e, null, y));
                y += ListLook.RowStep;
            }
            return y;
        }

        /// <summary>The first of those after the one that has gone that is still there, or else the last one before it.</summary>
        private string Next(List<string> before, int gone)
        {
            if (gone < 0)
                return null;
            var there = new HashSet<string>();
            foreach (ListLine line in _lines)
                if (line.Entry != null)
                    there.Add(line.Entry.Path);
            for (int i = gone + 1; i < before.Count; i++)
                if (before[i] != null && there.Contains(before[i]))
                    return before[i];
            for (int i = gone - 1; i >= 0; i--)
                if (before[i] != null && there.Contains(before[i]))
                    return before[i];
            return null;
        }

        /// <summary>The replay that was recorded last. One that can't be read only when there is no other.</summary>
        private string Newest()
        {
            ReplayEntry newest = null;
            foreach (ListLine line in _lines)
                if (line.Entry != null && (newest == null || line.Entry.Info != null && (newest.Info == null || Retention.NewestFirst(line.Entry, newest) < 0)))
                    newest = line.Entry;
            return newest?.Path;
        }
    }
}
