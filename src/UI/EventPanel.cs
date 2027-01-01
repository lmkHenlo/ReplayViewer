using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The list at the left: the replay's holes, what happened in those that are open, and two filters. What is in it says
    /// <see cref="EventLines"/>, which goes on from hole to hole. An arrow at its edge puts it away, and then a small tab at the
    /// edge of the screen brings it back.
    /// </summary>
    internal sealed class EventPanel : ViewerPanel
    {
        private const string Everyone = "Everyone", You = " (you)", StartOfHole = "Start of the hole", HideList = "Hide the list of events", ShowList = "Show the list of events", CloseAll = "Collapse all", OpenAll = "Expand all";
        /// <summary>In the order of <see cref="EventGroup"/>.</summary>
        private static readonly string[] Groups = { "All events", "Hits", "Knockouts", "Scores", "Chat" };
        private const int Who = 1, What = 2, Tab = 3, Close = 4, Open = 5, FirstLine = 6;
        /// <summary>The parts of one line: itself, and the two buttons that one can have.</summary>
        private const int PartsOfLine = 3;

        /// <summary>One of the two filters.</summary>
        private sealed class FilterBox
        {
            private readonly PanelBox _box;
            private readonly TextMeshProUGUI _words;
            private readonly Image _arrow;

            internal FilterBox(PanelKit kit, Transform within, int number)
            {
                _box = new PanelBox(kit, "Filter", within, ViewerLook.SmallRadius);
                _box.Put(ViewerLook.Filter(number));
                _words = UiKit.Label("Text", _box.Part, ViewerLook.FilterWords, ViewerLook.FilterText);
                _arrow = kit.Shape("Arrow", _box.Part, ViewerLook.FilterArrow, Symbol.Down);
            }

            internal void Show(string words, bool isOpen, Touch touch, ViewerPalette palette)
            {
                _words.text = words;
                _box.Colour = palette.Touched(palette.Cell, touch);
                _words.color = isOpen ? palette.Hot : palette.Text;
                _arrow.color = isOpen ? palette.Hot : palette.Dim;
            }
        }

        /// <summary>What one line shows. It is given another when the list is scrolled.</summary>
        private sealed class Row
        {
            private readonly RectTransform _part;
            private readonly PanelBox _heading, _box;
            private readonly PanelBox[] _choices = new PanelBox[2], _choicesInside = new PanelBox[2];
            private readonly TextMeshProUGUI _name, _refusal, _time, _words, _note, _actor, _target, _item, _way;
            private readonly Image _stripe, _mark, _minus, _plus, _arrow;
            private EventLine _line;
            private bool _isKnown, _hasNames;

            internal Row(PanelKit kit, Transform within)
            {
                _part = UiKit.Part("Line", within, default);
                _heading = new PanelBox(kit, "Hole", _part, ViewerLook.SmallRadius);
                UiKit.Fill(_heading.Part);
                _name = UiKit.Label("Name", _heading.Part, ViewerLook.HeadingWords, ViewerLook.HeadingText);
                _refusal = UiKit.Label("Refusal", _heading.Part, ViewerLook.Refusal, ViewerLook.RefusalText);
                _minus = kit.Box("Minus", _heading.Part, ViewerLook.Minus);
                _plus = kit.Box("Plus", _heading.Part, ViewerLook.Plus);
                // The box of the chosen event goes on in the row below, so its corners aren't round.
                _box = new PanelBox(kit, "Event", _part);
                UiKit.Fill(_box.Part);
                _stripe = kit.Box("Stripe", _part, default);
                _time = UiKit.Label("Time", _part, ViewerLook.EventTime, ViewerLook.TimeText);
                _mark = kit.Box("Mark", _part, ViewerLook.EventMark);
                _words = UiKit.Label("Text", _part, ViewerLook.EventWordsAt, ViewerLook.EventText);
                _actor = UiKit.Label("Who", _part, default, ViewerLook.EventText);
                _target = UiKit.Label("Whom", _part, default, ViewerLook.EventText);
                _item = UiKit.Label("Item", _part, default, ViewerLook.ItemText);
                _arrow = kit.Shape("Arrow", _part, default, Symbol.Right);
                _note = UiKit.Label("Note", _part, ViewerLook.NoteWords, ViewerLook.NoteText);
                _way = UiKit.Label("How", _part, default, ViewerLook.WayText);
                for (int i = 0; i < _choices.Length; i++)
                {
                    _choices[i] = new PanelBox(kit, "Watch", _part, ViewerLook.SmallRadius);
                    _choicesInside[i] = new PanelBox(kit, "Inside", _choices[i].Part, 1, ViewerLook.ChoiceText);
                    UiKit.Fill(_choicesInside[i].Part, -1);
                    UiKit.FillText(_choicesInside[i].Label, ViewerLook.ChoicePadding - 1, ViewerLook.ChoicePadding - 1);
                }
            }

            internal bool IsOn { set => PanelBox.Switch(_part, value); }

            /// <summary>Whether it shows a line already, wherever that is.</summary>
            private bool IsThis(in EventLine line) => _isKnown && line.Kind == _line.Kind && line.Hole == _line.Hole && line.Event == _line.Event && line.Words == _line.Words;

            /// <param name="number">Which of the lines it is.</param>
            /// <param name="y">Where it is in what is seen of the list.</param>
            internal void Show(in EventLine line, int number, float y, EventPanel panel)
            {
                bool isOther = !IsThis(line), isHeading = line.Kind == LineKind.Heading, isEvent = line.Kind == LineKind.Event || line.Kind == LineKind.Start, isBelow = line.Kind == LineKind.Below;
                _line = line;
                _isKnown = true;
                Place at = isHeading ? ViewerLook.Heading(y) : isBelow ? ViewerLook.Event(y, panel.Lines.Below) : ViewerLook.Event(y);
                UiKit.Put(_part, new Place(at.X - panel._box.X, at.Y, at.Width, at.Height));
                bool isChosen = isBelow || panel.Lines.IsChosen(line), isOpen = isHeading && panel.Lines.IsOpen(line.Hole);
                ViewerPalette palette = panel.Palette;
                Touch touch = isBelow ? Touch.None : panel.TouchOf(PartOf(number, 0));
                _heading.IsOn = isHeading;
                PanelBox.Switch(_time, isEvent);
                PanelBox.Switch(_mark, isEvent);
                PanelBox.Switch(_note, line.Kind == LineKind.Note);
                PanelBox.Switch(_way, isBelow && panel._wayLines > 0);
                PanelBox.Switch(_stripe, isChosen || isOpen);
                UiKit.Put(_stripe.rectTransform, ViewerLook.Stripe(at.Height));
                _stripe.color = palette.Hot;
                _box.IsOn = isEvent && (isChosen || touch != Touch.None) || isBelow;
                _box.Colour = palette.Touched(isChosen ? palette.Cell : Color.clear, touch);
                if (isEvent)
                    ShowEvent(isOther, panel);
                PanelBox.Switch(_words, isEvent && !_hasNames);
                bool hasNames = isEvent && _hasNames;
                PanelBox.Switch(_actor, hasNames);
                PanelBox.Switch(_target, hasNames);
                PanelBox.Switch(_item, hasNames);
                PanelBox.Switch(_arrow, hasNames);
                if (isHeading)
                    ShowHeading(isOther, isOpen, touch, panel);
                if (line.Kind == LineKind.Note)
                {
                    _note.text = line.Words;
                    _note.color = palette.Dim;
                }
                if (isBelow && panel._wayLines > 0)
                {
                    UiKit.PutText(_way, ViewerLook.Way(panel._wayLines), panel._wayLines);
                    _way.text = panel._way;
                    _way.color = palette.Dim;
                }
                for (int i = 0; i < _choices.Length; i++)
                    ShowChoice(i, isBelow && panel._watchers[i] >= 0, panel.TouchOf(PartOf(number, 1 + i)), panel);
            }

            private void ShowEvent(bool isOther, EventPanel panel)
            {
                MatchEvent? e = _line.Kind == LineKind.Event ? panel.Book[_line.Hole].List.All[_line.Event] : (MatchEvent?)null;
                if (isOther)
                {
                    _time.text = TimelineLayout.Clock(e?.Time ?? 0);
                    _hasNames = false;
                    if (e is MatchEvent known)
                        Write(known, panel);
                    else
                        _words.text = StartOfHole;
                }
                ViewerPalette palette = panel.Palette;
                _time.color = _item.color = palette.Dim;
                _mark.color = _arrow.color = palette.Of(e is MatchEvent what ? EventColours.Of(what) : EventColour.Other);
                _words.color = _actor.color = _target.color = palette.Text;
            }

            private void Write(in MatchEvent e, EventPanel panel)
            {
                Func<int, string> name = panel.Book[_line.Hole].NameOf;
                _hasNames = EventWords.Parts(e, name, out string actor, out string target, out string with, out _);
                if (!_hasNames)
                {
                    _words.text = EventWords.For(e, name);
                    return;
                }
                PanelKit kit = panel.Kit;
                float item = kit.WidthOf(ViewerLook.ItemText, with);
                ViewerLook.EventNames(kit.WidthOf(ViewerLook.EventText, actor), kit.WidthOf(ViewerLook.EventText, target), item, out float actorRoom, out float targetRoom);
                _actor.text = kit.Shorten(ViewerLook.EventText, actor, actorRoom);
                _target.text = kit.Shorten(ViewerLook.EventText, target, targetRoom);
                _item.text = with;
                ViewerLook.EventNamesAt(kit.WidthOf(ViewerLook.EventText, _actor.text), targetRoom, item, out Place first, out Place arrow, out Place second, out Place what);
                UiKit.PutText(_actor, first);
                PanelKit.PutShape(_arrow, arrow);
                UiKit.PutText(_target, second);
                UiKit.PutText(_item, what);
            }

            private void ShowHeading(bool isOther, bool isOpen, Touch touch, EventPanel panel)
            {
                ViewerPalette palette = panel.Palette;
                string refusal = panel.Session.WhyNot(_line.Hole);
                if (isOther)
                    _name.text = HoleSign.NameOf(panel.Session.Holes[_line.Hole].Number);
                _heading.Colour = palette.Touched(isOpen ? palette.Cell : palette.FaintCell, refusal == null ? touch : Touch.None);
                _name.color = refusal != null ? palette.OffText : isOpen ? palette.Hot : palette.Text;
                _minus.color = _plus.color = isOpen ? palette.Hot : palette.Dim;
                _refusal.color = palette.OffText;
                _refusal.text = refusal ?? "";
                PanelBox.Switch(_minus, refusal == null);
                PanelBox.Switch(_plus, refusal == null && !isOpen);
            }

            private void ShowChoice(int number, bool isOn, Touch touch, EventPanel panel)
            {
                _choices[number].IsOn = isOn;
                if (!isOn)
                    return;
                _choices[number].Put(panel._choicesAt[number]);
                _choices[number].Colour = _choicesInside[number].Label.color = panel.Palette.Hot;
                _choicesInside[number].Colour = panel.Palette.Touched(panel.Palette.OnHot, touch);
                _choicesInside[number].Label.text = panel._watchWords[number];
            }
        }

        internal readonly EventLines Lines;
        private readonly Func<int, bool> _isWanted;
        private readonly ViewerMenu _menus;
        /// <summary>All of the list, and what is there in its place while it is away.</summary>
        private readonly RectTransform _list, _away;
        private readonly PanelBox _back, _hide, _show;
        private readonly Image _hideArrow, _showArrow;
        private readonly KeyCap _showKey;
        private readonly RectTransform _view;
        private readonly FilterBox _who, _what;
        /// <summary>For all holes at once.</summary>
        private readonly PanelBox _closeAll, _openAll;
        private readonly List<Row> _rows = new List<Row>();
        /// <summary>The players whose view the chosen event offers, by their places in the list of all, or -1.</summary>
        private readonly int[] _watchers = { Nothing, Nothing };
        private readonly string[] _watchWords = new string[2];
        /// <summary>Where their buttons are, from the top left of what is below the event.</summary>
        private Place[] _choicesAt = new Place[2];
        /// <summary>How the chosen event happened, and how many lines that takes. 0 when its own line says it all.</summary>
        private string _way;
        private int _wayLines;
        private (int, int)? _below;
        private float _height;
        private int _version = -1;
        private Place _box, _tab;
        private string _key;
        private bool _wasAway, _isHidden;

        internal EventPanel(PanelKit kit, ViewerSession session, EventLines lines, ViewerMenu menus) : base("Events", kit, session)
        {
            Lines = lines;
            _isWanted = lines.IsWanted;
            _menus = menus;
            _list = UiKit.Part("List", Part, default);
            UiKit.Fill(_list);
            _back = new PanelBox(kit, "Background", _list, ViewerLook.Radius);
            _who = new FilterBox(kit, _list, 0);
            _what = new FilterBox(kit, _list, 1);
            _closeAll = MakeAll(0, CloseAll);
            _openAll = MakeAll(1, OpenAll);
            _view = UiKit.Part("Lines", _list, default);
            _view.gameObject.AddComponent<RectMask2D>();
            _hide = new PanelBox(kit, "Hide", _list, ViewerLook.Radius, Corners.Right);
            _hideArrow = kit.Shape("Arrow", _hide.Part, ViewerLook.HideArrow, Symbol.Left);
            _away = UiKit.Part("Away", Part, default);
            UiKit.Fill(_away);
            _show = new PanelBox(kit, "Show", _away, ViewerLook.Radius, Corners.Right);
            _showArrow = kit.Shape("Arrow", _show.Part, default, Symbol.Right);
            _showKey = new KeyCap(kit, _show.Part, ViewerLook.TabKeyText);
        }

        private PanelBox MakeAll(int which, string words)
        {
            var box = new PanelBox(Kit, words, _list, ViewerLook.SmallRadius, ViewerLook.AllText, words);
            box.Put(ViewerLook.AllButton(which));
            return box;
        }

        private EventBook Book => Session.Book;

        internal override Place Covered => _isHidden ? _tab : _box;

        internal override void Lay(float width, float height)
        {
            _height = height;
            Lines.Room = ViewerLook.LinesRoom(height);
            Repaint();
        }

        private protected override void Update()
        {
            if (Session.Shows.IsListHidden != _isHidden)
            {
                _isHidden = !_isHidden;
                // The menus of its filters go with it.
                if (_menus.IsOf(this))
                    _menus.Close();
                Repaint();
            }
            if (!ReferenceEquals(_key, Settings.EventList.Hint))
            {
                _key = Settings.EventList.Hint;
                Repaint();
            }
            // Which event is chosen counts for the next time that it shows, too.
            FindBelow();
            if (_isHidden)
                _wasAway = true;
            else
            {
                // While it was away, a hole can have turned out to be one that can't be shown.
                if (Book.Step(_isWanted) || _wasAway)
                    Lines.Refresh();
                _wasAway = false;
                if (Lines.Version != _version)
                    Repaint();
                _version = Lines.Version;
            }
            if (!IsStale)
                return;
            PanelBox.Switch(_list, !_isHidden);
            PanelBox.Switch(_away, _isHidden);
            if (_isHidden)
                PaintTab();
            else
                Paint();
        }

        /// <summary>
        /// What there is to say of the chosen event below its line, and whose view it offers: who did it, and to whom, if the hole
        /// that is shown has them.
        /// </summary>
        private void FindBelow()
        {
            (int Hole, int Event)? chosen = Lines.Chosen?.Hole == Session.HoleNumber ? Lines.Chosen : null;
            if (chosen == _below)
                return;
            _below = chosen;
            _watchers[0] = _watchers[1] = Nothing;
            _wayLines = 0;
            if (chosen != null)
            {
                HoleEvents hole = Book[chosen.Value.Hole];
                MatchEvent e = hole.List.All[chosen.Value.Event];
                FindWay(e, hole.NameOf);
                List<Watchable> people = Session.View.People.All;
                int count = 0;
                foreach (int id in new[] { e.Actor, e.Target })
                {
                    int who = id <= 0 ? Nothing : people.FindIndex(one => one.Id == id);
                    if (who < 0 || count > 0 && who == _watchers[0])
                        continue;
                    _watchWords[count] = PanelWords.WatchFrom(people[who].Name, who == Watchables.Me);
                    _watchers[count++] = who;
                }
                _choicesAt = ViewerLook.EventButtons(Kit.WidthOf(ViewerLook.ChoiceText, _watchWords[0]), _watchers[1] < 0 ? 0 : Kit.WidthOf(ViewerLook.ChoiceText, _watchWords[1]), _wayLines);
            }
            Lines.Below = ViewerLook.BelowStep(_wayLines, _watchers[0] >= 0);
            Repaint();
        }

        /// <summary>The way that it happened, or the whole sentence of an event that has no room for it in its line.</summary>
        private void FindWay(in MatchEvent e, Func<int, string> name)
        {
            if (!EventWords.Parts(e, name, out _, out _, out _, out _way))
            {
                _way = EventWords.For(e, name);
                if (Kit.WidthOf(ViewerLook.EventText, _way) <= ViewerLook.EventWordsAt.Width)
                    return;
            }
            _wayLines = Kit.WidthOf(ViewerLook.WayText, _way) <= ViewerLook.BelowWords ? 1 : 2;
        }

        private void Paint()
        {
            _box = ViewerLook.Events(Lines.Height, _height);
            _tab = ViewerLook.HideTab(_box);
            _back.Put(_box);
            _back.Colour = Palette.GroundOfMore;
            _hide.Put(_tab);
            _hide.Colour = Palette.Touched(Palette.Ground, TouchOf(Tab));
            _hideArrow.color = Palette.Text;
            _who.Show(Lines.Player == null ? Everyone : Called(Lines.Player), _menus.IsOf(this, Who), TouchOf(Who), Palette);
            _what.Show(Groups[(int)Lines.Group], _menus.IsOf(this, What), TouchOf(What), Palette);
            PaintAll(_closeAll, Lines.CanCloseAll, TouchOf(Close));
            PaintAll(_openAll, Lines.CanOpenAll, TouchOf(Open));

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
                    row.Show(Lines.All[i], i, Lines.All[i].Y - Lines.Scroll, this);
            }
        }

        /// <param name="isUseful">There is something for it to do.</param>
        private void PaintAll(PanelBox box, bool isUseful, Touch touch)
        {
            box.Colour = Palette.Touched(isUseful ? Palette.Cell : Palette.FaintCell, isUseful ? touch : Touch.None);
            box.Label.color = isUseful ? Palette.Text : Palette.OffText;
        }

        private void PaintTab()
        {
            float key = Kit.WidthOf(ViewerLook.TabKeyText, _key);
            _tab = ViewerLook.ShowTab(key, _height);
            _show.Put(_tab);
            _show.Colour = Palette.Touched(Palette.Ground, TouchOf(Tab));
            PanelKit.PutShape(_showArrow, ViewerLook.ShowArrow(_tab, key > 0));
            _showArrow.color = Palette.Text;
            _showKey.Show(_key, ViewerLook.ShowKey(key), Palette);
        }

        private string Called(string name)
        {
            Watchable me = Session.View.People.All[Watchables.Me];
            return name == me.Name && me.Id > 0 ? name + You : name;
        }

        private static int PartOf(int number, int button) => FirstLine + number * PartsOfLine + button;

        internal override int At(Vector2 at)
        {
            if (_tab.Contains(at))
                return Tab;
            if (_isHidden || !_box.Contains(at))
                return Nothing;
            if (ViewerLook.Filter(0).Contains(at))
                return Who;
            if (ViewerLook.Filter(1).Contains(at))
                return What;
            if (ViewerLook.AllButton(0).Contains(at))
                return Lines.CanCloseAll ? Close : Itself;
            if (ViewerLook.AllButton(1).Contains(at))
                return Lines.CanOpenAll ? Open : Itself;
            int number = Lines.At(at.y - ViewerLook.LinesTop);
            if (number < 0)
                return Itself;
            EventLine line = Lines.All[number];
            float y = at.y - ViewerLook.LinesTop + Lines.Scroll - line.Y;
            Place box = line.Kind == LineKind.Heading ? ViewerLook.Heading(0) : line.Kind == LineKind.Below ? ViewerLook.Event(0, Lines.Below) : ViewerLook.Event(0);
            if (!box.Contains(new Vector2(at.x, y)))
                return Itself;
            int part = PartOf(number, 0);
            if (line.Kind == LineKind.Heading)
                return Session.WhyNot(line.Hole) == null ? part : Itself;
            if (line.Kind == LineKind.Event || line.Kind == LineKind.Start)
                return part;
            if (line.Kind == LineKind.Below)
                for (int i = 0; i < _watchers.Length; i++)
                    if (_watchers[i] >= 0 && _choicesAt[i].Contains(new Vector2(at.x - box.X, y)))
                        return part + 1 + i;
            return Itself;
        }

        internal override bool HasTip(int part, out PanelTip tip)
        {
            tip = default;
            if (part != Tab)
                return false;
            // The tab that brings it back has the key on it.
            tip = new PanelTip { Words = _isHidden ? ShowList : HideList, Key = _isHidden ? "" : Settings.EventList.Hint, X = _tab.Right + 6, IsBeside = true, Y = _tab.Y + (_tab.Height - ViewerLook.TipHeight) / 2 };
            return true;
        }

        internal override void Press(int part)
        {
            if (part == Who)
                OpenPlayers();
            else if (part == What)
                _menus.Open(this, What, new MenuRows(Groups.Length, (int)Lines.Group, ViewerLook.Filter(1).X, MenuTop, ViewerLook.Filter(1).Width, ViewerLook.MenuLimit(_height)), Groups, (int)Lines.Group, false, chosen => Lines.Show(Lines.Player, (EventGroup)chosen));
            else if (part == Tab)
                Session.Shows.ToggleList();
            else if (part == Close || part == Open)
                Lines.OpenAll(part == Open);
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
            else if (line.Kind == LineKind.Below && button > 0)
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

        internal override void Wheel(float notches)
        {
            if (!_isHidden)
                Lines.ScrollBy(-notches * 2 * ViewerLook.EventStep);
        }

        internal override void Rest() => _wasAway = true;
    }

    /// <summary>
    /// The menu that is open, if there is one, over all other panels. It belongs to a part of one of them. A click on a row
    /// picks it, and a click anywhere else only closes the menu.
    /// </summary>
    internal sealed class ViewerMenu : ViewerPanel
    {
        private const int FirstRow = 1;

        private readonly PanelBox _box;
        /// <summary>What is seen of the rows.</summary>
        private readonly RectTransform _view;
        private readonly List<PanelBox> _rows = new List<PanelBox>();
        /// <summary>At the left of the row that is in use.</summary>
        private readonly Image _stripe;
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
            _box = new PanelBox(kit, "Background", Part, ViewerLook.Radius);
            _view = UiKit.Part("Rows", Part, default);
            _view.gameObject.AddComponent<RectMask2D>();
            _stripe = kit.Box("Stripe", Part, default);
            PanelBox.Switch(Part, false);
        }

        internal bool IsOpen => _owner != null;

        internal bool IsOf(ViewerPanel owner, int part) => _owner == owner && _ownersPart == part;

        /// <summary>It belongs to one of a panel's parts.</summary>
        internal bool IsOf(ViewerPanel owner) => _owner == owner;

        internal override Place Covered => _owner == null ? default : _menu.Box;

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

        /// <summary>There is only something to be seen while it is open, so it does that itself.</summary>
        internal override void Switch(bool on) { }

        /// <summary>Its place goes by the size of the screen.</summary>
        internal override void Lay(float width, float height) => Close();

        private protected override void Update()
        {
            if (_owner == null || !IsStale)
                return;
            _box.Put(_menu.Box);
            _box.Colour = Palette.GroundOnTop;
            Place view = _menu.Inside;
            UiKit.Put(_view, view);
            int seen = _menu.End - _menu.First;
            while (_rows.Count < seen)
                _rows.Add(new PanelBox(Kit, "Row", _view, ViewerLook.SmallRadius, ViewerLook.MenuText));
            Place inUse = default;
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
                if (isChosen)
                    inUse = Within(at, view);
                row.Colour = Palette.Touched(isChosen ? Palette.Cell : Color.clear, touch);
                row.Label.text = _texts[number];
                row.Label.color = isChosen ? Palette.Hot : Palette.Text;
                row.Label.horizontalAlignment = _isCentred ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Left;
                UiKit.PutText(row.Label, ViewerLook.MenuWords(at.Width, _isCentred));
            }
            PanelBox.Switch(_stripe, inUse.Height > 0);
            UiKit.Put(_stripe.rectTransform, new Place(inUse.X, inUse.Y, ViewerLook.Stripe(0).Width, inUse.Height));
            _stripe.color = Palette.Hot;
        }

        /// <summary>What of a row is seen.</summary>
        private static Place Within(Place row, Place view)
        {
            float top = Mathf.Max(row.Y, view.Y);
            return new Place(row.X, top, row.Width, Mathf.Min(row.Bottom, view.Bottom) - top);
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
