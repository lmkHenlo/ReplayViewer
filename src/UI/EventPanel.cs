using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The list at the left: the replay's holes, what happened in those that are open, and two filters. What is in it says
    /// <see cref="EventLines"/>, which goes on from hole to hole.
    /// </summary>
    internal sealed class EventPanel : ViewerPanel
    {
        private const string Everyone = "Everyone", You = " (you)", StartOfHole = "Start of the hole";
        /// <summary>In the order of <see cref="EventGroup"/>.</summary>
        private static readonly string[] Groups = { "All events", "Hits", "Knockouts", "Scores", "Chat" };
        private const int Who = 1, What = 2, FirstLine = 3;
        /// <summary>The parts of one line: itself, and the two buttons that one can have.</summary>
        private const int PartsOfLine = 3;

        /// <summary>One of the two filters.</summary>
        private sealed class FilterBox
        {
            internal readonly PanelBox Box;
            private readonly TextMeshProUGUI _words;
            private readonly Image _arrow;

            internal FilterBox(PanelKit kit, Transform within, int number)
            {
                Box = new PanelBox("Filter", within, ViewerLook.FilterRadius);
                Box.Put(ViewerLook.Filter(number));
                _words = UiKit.Label("Text", Box.Part, ViewerLook.FilterWords, ViewerLook.FilterText);
                _arrow = kit.Shape("Arrow", Box.Part, ViewerLook.Arrow(ViewerLook.FilterArrowAt, ViewerLook.FilterArrow, Symbol.Down), Symbol.Down);
            }

            internal void Show(string words, bool isOpen, Touch touch, ListPalette palette)
            {
                _words.text = words;
                Box.Paint(palette.Touched(palette.Row, touch), isOpen ? palette.Selected : palette.ButtonLine);
                _words.color = palette.Text;
                _arrow.color = palette.Dim;
            }
        }

        /// <summary>What one line shows. It is given another when the list is scrolled.</summary>
        private sealed class Row
        {
            private readonly RectTransform _part;
            private readonly PanelBox _heading, _box;
            private readonly PanelBox[] _choices = new PanelBox[2];
            private readonly TextMeshProUGUI _name, _refusal, _time, _words, _note;
            private readonly Image _dot, _minus, _plus;
            private EventLine _line;
            private bool _isKnown;

            internal Row(PanelKit kit, Transform within)
            {
                _part = UiKit.Part("Line", within, default);
                _heading = new PanelBox("Hole", _part, ViewerLook.HeadingRadius);
                _name = UiKit.Label("Name", _heading.Part, ViewerLook.HeadingWords, ViewerLook.HeadingText);
                _refusal = UiKit.Label("Refusal", _heading.Part, ViewerLook.Refusal, ViewerLook.RefusalText);
                _minus = UiKit.Box("Minus", _heading.Part, ViewerLook.Minus, 1.5f);
                _plus = UiKit.Box("Plus", _heading.Part, ViewerLook.Plus, 1.5f);
                _box = new PanelBox("Event", _part, ViewerLook.EventRadius);
                _time = UiKit.Label("Time", _part, ViewerLook.EventTime, ViewerLook.TimeText);
                _dot = kit.Shape("Dot", _part, ViewerLook.EventDot, Symbol.Dot);
                _words = UiKit.Label("Text", _part, ViewerLook.EventWordsAt, ViewerLook.EventText);
                _note = UiKit.Label("Note", _part, ViewerLook.NoteWords, ViewerLook.EventText);
                for (int i = 0; i < _choices.Length; i++)
                    _choices[i] = new PanelBox("Watch", _part, ViewerLook.ChoiceRadius, ViewerLook.ChoiceText);
            }

            internal bool IsOn { set => PanelBox.Switch(_part, value); }

            /// <summary>Whether it shows a line already, wherever that is.</summary>
            private bool IsThis(in EventLine line) => _isKnown && line.Kind == _line.Kind && line.Hole == _line.Hole && line.Event == _line.Event && line.Words == _line.Words;

            /// <param name="number">Which of the lines it is.</param>
            /// <param name="y">Where it is in what is seen of the list.</param>
            internal void Show(in EventLine line, int number, float y, EventPanel panel)
            {
                bool isOther = !IsThis(line), isHeading = line.Kind == LineKind.Heading, isEvent = line.Kind == LineKind.Event || line.Kind == LineKind.Start;
                _line = line;
                _isKnown = true;
                UiKit.Put(_part, isHeading ? ViewerLook.Heading(y) : ViewerLook.Event(y));
                _heading.IsOn = isHeading;
                PanelBox.Switch(_time, isEvent);
                PanelBox.Switch(_dot, isEvent);
                PanelBox.Switch(_words, isEvent);
                PanelBox.Switch(_note, line.Kind == LineKind.Note);
                Touch touch = panel.TouchOf(PartOf(number, 0));
                bool isChosen = panel.Lines.IsChosen(line);
                _box.IsOn = isEvent && (isChosen || touch != Touch.None);
                foreach (PanelBox choice in _choices)
                    choice.IsOn = false;
                ListPalette palette = panel.Palette;
                if (isHeading)
                    ShowHeading(isOther, touch, panel);
                else if (isEvent)
                {
                    MatchEvent? e = line.Kind == LineKind.Event ? panel.Book[line.Hole].List.All[line.Event] : (MatchEvent?)null;
                    if (isOther)
                    {
                        _time.text = TimelineLayout.Clock(e?.Time ?? 0);
                        _words.text = e is MatchEvent known ? EventWords.For(known, panel.Book[line.Hole].NameOf) : StartOfHole;
                    }
                    _box.Put(new Place(0, 0, 432, ViewerLook.EventStep));
                    Color inside = isChosen ? palette.RowSelected : palette.Row;
                    _box.Paint(isChosen ? palette.Touched(inside, touch) : inside, isChosen ? palette.Selected : inside);
                    _time.color = palette.Dim;
                    _dot.color = palette.Of(e is MatchEvent what ? EventColours.Of(what) : EventColour.Other);
                    _words.color = palette.Text;
                }
                else if (line.Kind == LineKind.Note)
                {
                    _note.text = line.Words;
                    _note.color = palette.Dim;
                }
                else
                    ShowChoices(number, panel);
            }

            private void ShowHeading(bool isOther, Touch touch, EventPanel panel)
            {
                ListPalette palette = panel.Palette;
                string refusal = panel.Session.WhyNot(_line.Hole);
                bool isOpen = panel.Lines.IsOpen(_line.Hole);
                _heading.Put(new Place(0, 0, 432, 49));
                if (isOther)
                    _name.text = HoleSign.NameOf(panel.Session.Holes[_line.Hole].Number);
                Color box = refusal != null ? palette.RowOff : isOpen ? palette.FilterOn : palette.Row, words = refusal != null ? palette.OffText : isOpen ? palette.FilterOnText : palette.Text;
                if (refusal == null)
                    box = palette.Touched(box, touch);
                _heading.Paint(box, isOpen ? palette.Selected : box);
                _name.color = _minus.color = _plus.color = words;
                _refusal.color = palette.OffText;
                _refusal.text = refusal ?? "";
                PanelBox.Switch(_minus, refusal == null);
                PanelBox.Switch(_plus, refusal == null && !isOpen);
            }

            private void ShowChoices(int number, EventPanel panel)
            {
                for (int i = 0; i < _choices.Length; i++)
                {
                    _choices[i].IsOn = panel._watchers[i] >= 0;
                    if (panel._watchers[i] < 0)
                        continue;
                    _choices[i].Label.text = panel._watchWords[i];
                    // They are laid out from the edge of the screen, and this line begins a little in.
                    Place at = panel._choicesAt[i], box = ViewerLook.Event(0);
                    _choices[i].Put(new Place(at.X - box.X, at.Y - box.Y, at.Width, at.Height));
                    _choices[i].Paint(panel.Palette, i == 0 ? ButtonKind.Main : ButtonKind.Plain, panel.TouchOf(PartOf(number, 1 + i)));
                }
            }
        }

        internal readonly EventLines Lines;
        private readonly Func<int, bool> _isWanted;
        private readonly ViewerMenu _menus;
        private readonly Image _shadow, _back;
        private readonly RectTransform _view;
        private readonly FilterBox _who, _what;
        private readonly List<Row> _rows = new List<Row>();
        /// <summary>The players whose view the chosen event offers, by their places in the list of all, or -1.</summary>
        private readonly int[] _watchers = { Nothing, Nothing };
        private readonly string[] _watchWords = new string[2];
        /// <summary>Where their buttons are, for a line at the very top.</summary>
        private Place[] _choicesAt = new Place[2];
        private (int, int)? _watchersOf;
        private float _height;
        private int _version = -1;
        private Place _box;
        private bool _wasAway;

        internal EventPanel(PanelKit kit, ViewerSession session, EventLines lines, ViewerMenu menus) : base("Events", kit, session)
        {
            Lines = lines;
            _isWanted = lines.IsWanted;
            _menus = menus;
            _shadow = kit.Shadow(Part);
            _back = UiKit.Box("Background", Part, default, ViewerLook.ListRadius);
            _who = new FilterBox(kit, Part, 0);
            _what = new FilterBox(kit, Part, 1);
            _view = UiKit.Part("Lines", Part, default);
            _view.gameObject.AddComponent<RectMask2D>();
        }

        private EventBook Book => Session.Book;

        internal override void Lay(float width, float height)
        {
            _height = height;
            Lines.Room = ViewerLook.LinesRoom(height);
            Repaint();
        }

        private protected override void Update()
        {
            // While it was away, a hole can have turned out to be one that can't be shown.
            if (Book.Step(_isWanted) || _wasAway)
                Lines.Refresh();
            _wasAway = false;
            FindWatchers();
            if (Lines.Version != _version)
                Repaint();
            _version = Lines.Version;
            if (IsStale)
                Paint();
        }

        /// <summary>Whose view the chosen event offers: who did it, and to whom, if the hole that is shown has them.</summary>
        private void FindWatchers()
        {
            (int Hole, int Event)? chosen = Lines.Chosen?.Hole == Session.HoleNumber ? Lines.Chosen : null;
            if (chosen == _watchersOf)
                return;
            _watchersOf = chosen;
            _watchers[0] = _watchers[1] = Nothing;
            if (chosen != null)
            {
                MatchEvent e = Book[chosen.Value.Hole].List.All[chosen.Value.Event];
                List<Watchable> people = Session.View.People.All;
                int count = 0;
                foreach (int id in new[] { e.Actor, e.Target })
                {
                    int who = id <= 0 ? Nothing : people.FindIndex(one => one.Id == id);
                    if (who < 0 || count > 0 && who == _watchers[0])
                        continue;
                    _watchWords[count] = PanelWords.WatchFrom(people[who].Name, who == Watchables.Me, count == 0);
                    _watchers[count++] = who;
                }
                _choicesAt = ViewerLook.EventButtons(Kit.WidthOf(ViewerLook.ChoiceText, _watchWords[0]), _watchers[1] < 0 ? 0 : Kit.WidthOf(ViewerLook.ChoiceText, _watchWords[1]), 0);
            }
            Lines.HasButtons = _watchers[0] >= 0;
            Repaint();
        }

        private void Paint()
        {
            _box = ViewerLook.Events(Lines.Height, _height);
            UiKit.Put(_back.rectTransform, _box);
            PanelKit.PutShadow(_shadow, _box);
            _back.color = Palette.Side;
            _shadow.color = Palette.Shadow;
            _who.Show(Lines.Player == null ? Everyone : Called(Lines.Player), _menus.IsOf(this, Who), TouchOf(Who), Palette);
            _what.Show(Groups[(int)Lines.Group], _menus.IsOf(this, What), TouchOf(What), Palette);

            Place view = ViewerLook.LinesView(_box);
            UiKit.Put(_view, view);
            (int from, int to) = Lines.Seen();
            while (_rows.Count < to - from)
                _rows.Add(new Row(Kit, _view));
            // Each line keeps its row while the list is scrolled, so that few texts are made anew.
            for (int i = from; i < from + _rows.Count; i++)
            {
                Row row = _rows[i % _rows.Count];
                row.IsOn = i < to;
                if (i < to)
                    row.Show(Lines.All[i], i, Lines.All[i].Y - Lines.Scroll + ViewerLook.LinesTop - view.Y, this);
            }
        }

        private string Called(string name)
        {
            Watchable me = Session.View.People.All[Watchables.Me];
            return name == me.Name && me.Id > 0 ? name + You : name;
        }

        private static int PartOf(int number, int button) => FirstLine + number * PartsOfLine + button;

        internal override int At(Vector2 at)
        {
            if (!_box.Contains(at))
                return Nothing;
            if (ViewerLook.Filter(0).Contains(at))
                return Who;
            if (ViewerLook.Filter(1).Contains(at))
                return What;
            float y = at.y - ViewerLook.LinesTop + ViewerLook.LineRise;
            int number = Lines.At(y);
            if (number < 0)
                return Itself;
            EventLine line = Lines.All[number];
            Place box = line.Kind == LineKind.Heading ? ViewerLook.Heading(0) : ViewerLook.Event(0);
            if (at.x < box.X || at.x >= box.Right)
                return Itself;
            int part = PartOf(number, 0);
            if (line.Kind == LineKind.Heading)
                return Session.WhyNot(line.Hole) == null ? part : Itself;
            if (line.Kind == LineKind.Event || line.Kind == LineKind.Start)
                return part;
            if (line.Kind == LineKind.Buttons)
                for (int i = 0; i < _watchers.Length; i++)
                    if (_watchers[i] >= 0 && at.x >= _choicesAt[i].X && at.x < _choicesAt[i].Right)
                        return part + 1 + i;
            return Itself;
        }

        internal override void Press(int part)
        {
            if (part == Who)
                OpenPlayers();
            else if (part == What)
                _menus.Open(this, What, new MenuRows(Groups.Length, (int)Lines.Group, ViewerLook.Filter(1).X, MenuTop, ViewerLook.Filter(1).Width, ViewerLook.MenuLimit(_height)), Groups, (int)Lines.Group, false, chosen => Lines.Show(Lines.Player, (EventGroup)chosen));
            else if (part >= FirstLine)
                Press(Lines.All[(part - FirstLine) / PartsOfLine], (part - FirstLine) % PartsOfLine);
        }

        private void Press(in EventLine line, int button)
        {
            if (line.Kind == LineKind.Heading)
                Lines.Toggle(line.Hole);
            else if (line.Kind == LineKind.Start)
                Session.GoToStart(line.Hole);
            else if (line.Kind == LineKind.Event)
            {
                Lines.Choose(line.Hole, line.Event);
                Session.GoToEvent(line.Hole, Book[line.Hole].List, line.Event);
            }
            else if (line.Kind == LineKind.Buttons && button > 0)
                Session.Keys.Watch(_watchers[button - 1]);
        }

        private static float MenuTop => ViewerLook.Filter(0).Bottom + ViewerLook.MenuGap;

        private void OpenPlayers()
        {
            var holes = new List<HoleEvents> { Book[Session.HoleNumber] };
            for (int i = 0; i < Session.Holes.Count; i++)
                holes.Add(Book[i]);
            List<string> names = EventLines.Names(holes, Lines.Player);
            var rows = new string[names.Count + 1];
            rows[0] = Everyone;
            for (int i = 0; i < names.Count; i++)
                rows[i + 1] = Called(names[i]);
            int chosen = Lines.Player == null ? 0 : 1 + names.IndexOf(Lines.Player);
            _menus.Open(this, Who, new MenuRows(rows.Length, chosen, ViewerLook.Filter(0).X, MenuTop, ViewerLook.Filter(0).Width, ViewerLook.MenuLimit(_height)), rows, chosen, false, row => Lines.Show(row == 0 ? null : names[row - 1], Lines.Group));
        }

        internal override void Wheel(float notches) => Lines.ScrollBy(-notches * 2 * ViewerLook.EventStep);

        internal override void Rest() => _wasAway = true;
    }

    /// <summary>
    /// The menu that is open, if there is one, over all other panels. It belongs to a part of one of them. A click on a row
    /// picks it, and a click anywhere else only closes the menu.
    /// </summary>
    internal sealed class ViewerMenu : ViewerPanel
    {
        private const int FirstRow = 1;

        private readonly Image _shadow;
        private readonly PanelBox _box;
        /// <summary>What is seen of the rows.</summary>
        private readonly RectTransform _view;
        private readonly List<PanelBox> _rows = new List<PanelBox>();
        private ViewerPanel _owner;
        private int _ownersPart;
        private MenuRows _menu;
        private IReadOnlyList<string> _texts;
        private int _chosen;
        private bool _isCentred;
        private Action<int> _pick;
        private WheelSteps _wheel;

        internal ViewerMenu(PanelKit kit, ViewerSession session) : base("Menu", kit, session)
        {
            _shadow = kit.Shadow(Part);
            _box = new PanelBox("Background", Part, ViewerLook.MenuRadius);
            _view = UiKit.Part("Rows", Part, default);
            _view.gameObject.AddComponent<RectMask2D>();
            PanelBox.Switch(Part, false);
        }

        internal bool IsOpen => _owner != null;

        internal bool IsOf(ViewerPanel owner, int part) => _owner == owner && _ownersPart == part;

        internal void Open(ViewerPanel owner, int part, MenuRows menu, IReadOnlyList<string> texts, int chosen, bool isCentred, Action<int> pick)
        {
            // It has failed.
            if (Part == null)
                return;
            _owner = owner;
            _ownersPart = part;
            _menu = menu;
            _texts = texts;
            _chosen = chosen;
            _isCentred = isCentred;
            _pick = pick;
            _wheel.Clear();
            PanelBox.Switch(Part, true);
            owner.Repaint();
            Repaint();
        }

        internal void Close()
        {
            if (_owner == null)
                return;
            _owner.Repaint();
            _owner = null;
            _pick = null;
            if (Part != null)
                PanelBox.Switch(Part, false);
        }

        /// <summary>Its place goes by the size of the screen.</summary>
        internal override void Lay(float width, float height) => Close();

        private protected override void Update()
        {
            if (_owner == null || !IsStale)
                return;
            PanelKit.PutShadow(_shadow, _menu.Box);
            _shadow.color = Palette.MenuShadow;
            _box.Put(_menu.Box);
            _box.Paint(Palette.Side, Palette.Selected);
            Place view = _menu.Inside;
            UiKit.Put(_view, view);
            int seen = _menu.End - _menu.First;
            while (_rows.Count < seen)
                _rows.Add(new PanelBox("Row", _view, ViewerLook.MenuRowRadius, ViewerLook.MenuText));
            for (int i = 0; i < _rows.Count; i++)
            {
                PanelBox row = _rows[i];
                row.IsOn = i < seen;
                if (i >= seen)
                    continue;
                int number = _menu.First + i;
                bool isChosen = number == _chosen;
                Touch touch = TouchOf(FirstRow + number);
                Place at = _menu.PlaceOf(number);
                row.Put(new Place(at.X - view.X, at.Y - view.Y, at.Width, at.Height));
                Color inside = isChosen ? Palette.Touched(Palette.FilterOn, touch) : touch == Touch.None ? Palette.Side : Palette.Row;
                row.Paint(inside, inside);
                row.Label.text = _texts[number];
                UiKit.SetFont(row.Label, isChosen ? ViewerLook.MenuOnText.Font : ViewerLook.MenuText.Font);
                row.Label.color = isChosen ? Palette.FilterOnText : Palette.Text;
                row.Label.horizontalAlignment = _isCentred ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Left;
                float left = _isCentred ? 0 : ViewerLook.MenuTextX - ViewerLook.MenuEdge;
                UiKit.Put(row.Label.rectTransform, new Place(left, 0, at.Width - left, at.Height));
            }
        }

        internal override int At(Vector2 at)
        {
            int row = _owner == null ? MenuRows.Outside : _menu.At(at);
            return row == MenuRows.Outside ? Nothing : row == MenuRows.Edge ? Itself : FirstRow + row;
        }

        internal override void Press(int part)
        {
            if (part < FirstRow)
                return;
            Action<int> pick = _pick;
            Close();
            pick(part - FirstRow);
        }

        internal override void Wheel(float notches)
        {
            int steps = _wheel.Add(notches);
            if (_owner == null || steps == 0)
                return;
            _menu.Scroll(-steps);
            Repaint();
        }

        internal override void Rest() => Close();
    }
}
