using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The options, at the right over the match, which goes on meanwhile. What is in it, and what a click does to a setting, says
    /// <see cref="OptionTabs"/>. It shows what the settings say, whoever has changed them.
    /// </summary>
    internal sealed class OptionsWindow : ViewerPanel
    {
        private const string Esc = "Esc", UseIt = "Use it here", CancelIt = "Cancel", CantSave = "The options can't be saved for next time. Details are in the log.";
        private const int Close = 1, Reset = 2, Rail = 3, FirstTab = 4, Use = 8, Cancel = 9, FirstRow = 10;
        /// <summary>The parts of one row: itself, and what can be pressed in it.</summary>
        private const int PartsOfRow = 8;

        // ---- the rows ----

        /// <summary>What a row looks like: here what most have, and in the others what each kind has in addition.</summary>
        private abstract class RowView
        {
            private protected readonly RectTransform Part;

            private protected RowView(Transform within, OptionRow row) => Part = UiKit.Part(row.Words, within, new Place(0, row.Y, OptionsLook.RowBox.Right, row.Step));

            /// <param name="part">Which part of it the mouse is on, or -1 when the mouse isn't on it and holds nothing of it.</param>
            /// <param name="isPressed">That part is pressed.</param>
            internal abstract void Paint(int part, bool isPressed, ViewerPalette palette);

            /// <summary>It can have moved, or isn't there any more, when others were opened or closed.</summary>
            internal void Put(OptionRow row, bool isThere)
            {
                PanelBox.Switch(Part, isThere);
                UiKit.Put(Part, new Place(0, row.Y, OptionsLook.RowBox.Right, row.Step));
            }
        }

        private sealed class HeadingView : RowView
        {
            private readonly TextMeshProUGUI _words;
            /// <summary>What the boxes under it are for.</summary>
            private readonly TextMeshProUGUI[] _columns = { };

            internal HeadingView(Transform within, HeadingRow row) : base(within, row)
            {
                _words = UiKit.Label("Text", Part, OptionsLook.HeadingWords, OptionsLook.HeadingText, row.Words);
                if (row.HasColumns)
                    _columns = Array.ConvertAll(new[] { false, true }, isSecond => UiKit.Label("Column", Part, OptionsLook.Column(isSecond), OptionsLook.ColumnText, isSecond ? "Alternative" : "Key"));
            }

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                _words.color = palette.Hot;
                foreach (TextMeshProUGUI column in _columns)
                    column.color = palette.Dim;
            }
        }

        /// <summary>One that is about something that can be changed.</summary>
        private abstract class LitView : RowView
        {
            private readonly PanelBox _box;
            private protected readonly TextMeshProUGUI Words;

            private protected LitView(PanelKit kit, Transform within, OptionRow row, Place words) : base(within, row)
            {
                _box = new PanelBox(kit, "Background", Part, ViewerLook.SmallRadius);
                _box.Put(OptionsLook.RowBox);
                Words = UiKit.Label("Text", Part, words, OptionsLook.RowText, row.Words);
            }

            private protected void Light(bool isLit, bool isPressed, ViewerPalette palette)
            {
                _box.IsOn = isLit;
                _box.Colour = palette.Touched(palette.Cell, isPressed ? Touch.Pressed : Touch.None);
                Words.color = palette.Text;
            }
        }

        /// <summary>One with what it is now in words, before what changes it.</summary>
        private abstract class ValueView : LitView
        {
            private protected readonly TextMeshProUGUI Value;

            private protected ValueView(PanelKit kit, Transform within, OptionRow row, Place value) : base(kit, within, row, OptionsLook.RowWords) =>
                Value = UiKit.Label("Value", Part, value, OptionsLook.ValueText);

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                Light(part >= 0, false, palette);
                Value.color = palette.Text;
            }
        }

        private sealed class SwitchView : ValueView
        {
            private readonly SwitchRow _row;
            private readonly PanelBox _switch, _knob;

            internal SwitchView(PanelKit kit, Transform within, SwitchRow row) : base(kit, within, row, OptionsLook.SwitchWords)
            {
                _row = row;
                _switch = new PanelBox(kit, "Switch", Part, ViewerLook.SmallRadius);
                _switch.Put(OptionsLook.SwitchBox);
                _knob = new PanelBox(kit, "Knob", Part, OptionsLook.KnobRadius);
            }

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                // All of the row is the switch.
                Light(part >= 0, isPressed, palette);
                bool isOn = _row.IsOn;
                Value.text = _row.Value;
                Value.color = isOn ? palette.Text : palette.Dim;
                _switch.Colour = isOn ? palette.Hot : palette.SwitchOff;
                _knob.Put(OptionsLook.SwitchKnob(isOn));
                _knob.Colour = isOn ? palette.OnHot : palette.Dim;
            }
        }

        private sealed class ColoursView : ValueView
        {
            private readonly ColoursRow _row;
            /// <summary>Around the square in use, and what is free between.</summary>
            private readonly PanelBox _ring, _gap;
            private readonly PanelBox[] _lines = new PanelBox[ListPalette.Count];
            private readonly Color[] _insides = new Color[ListPalette.Count];

            internal ColoursView(PanelKit kit, Transform within, ColoursRow row) : base(kit, within, row, OptionsLook.SquareWords)
            {
                _row = row;
                _ring = new PanelBox(kit, "Ring", Part, ViewerLook.Radius);
                _gap = new PanelBox(kit, "Gap", Part, ViewerLook.SmallRadius);
                for (int i = 0; i < _lines.Length; i++)
                {
                    // Its own colours, whatever the window's are.
                    var its = new ViewerPalette(ListPalette.Of((ListPreset)i), false);
                    Place at = OptionsLook.Square(i);
                    _lines[i] = new PanelBox(kit, "Square", Part, ViewerLook.SmallRadius);
                    _lines[i].Put(at);
                    kit.Box("Inside", _lines[i].Part, new Place(0, 0, at.Width, at.Height).Inside(1), 1).color = _insides[i] = its.OnHot;
                    kit.Box("Dot", _lines[i].Part, OptionsLook.SquareDot, 1).color = its.Hot;
                }
            }

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                base.Paint(part, isPressed, palette);
                Value.text = _row.Value;
                _ring.Put(OptionsLook.Square(_row.Chosen).Inside(-OptionsLook.SquareRing));
                _ring.Colour = palette.Hot;
                _gap.Put(OptionsLook.Square(_row.Chosen).Inside(-OptionsLook.SquareGap));
                _gap.Colour = palette.OnHot;
                for (int i = 0; i < _lines.Length; i++)
                    _lines[i].Colour = i == _row.Chosen ? _insides[i] : palette.LineAround(_insides[i]);
            }
        }

        private sealed class SliderView : ValueView
        {
            private readonly SliderRow _row;
            private readonly PanelBox _rail, _done, _knob;

            internal SliderView(PanelKit kit, Transform within, SliderRow row) : base(kit, within, row, OptionsLook.SliderWords)
            {
                _row = row;
                _rail = new PanelBox(kit, "Rail", Part, ViewerLook.SmallRadius);
                _rail.Put(OptionsLook.SliderRail);
                _done = new PanelBox(kit, "Done", Part, ViewerLook.SmallRadius);
                _knob = new PanelBox(kit, "Knob", Part, OptionsLook.KnobRadius);
            }

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                base.Paint(part, isPressed, palette);
                Value.text = _row.Value;
                _rail.Colour = palette.Rail;
                _done.Put(OptionsLook.SliderDone(_row.Along));
                _done.Colour = palette.Hot;
                _knob.Put(OptionsLook.SliderKnob(_row.Along));
                _knob.Colour = palette.Text;
            }
        }

        /// <summary>What marks a box that waits for a key, or that asks about one.</summary>
        private static Color ColourOf(KeyBoxState state, ViewerPalette palette) => state == KeyBoxState.Waits ? palette.Hot : palette.Hit;

        /// <summary>One of the two boxes for a key in a row.</summary>
        private sealed class KeyBoxView
        {
            private readonly PanelKit _kit;
            private readonly KeyRow _row;
            private readonly bool _isSecond;
            private readonly PanelBox _box;
            private readonly Image _frame, _plus, _cross;
            private readonly TextMeshProUGUI _key;
            /// <summary>Made when it waits for a key or asks for the first time, as hardly any of them ever does.</summary>
            private PanelBox _inside;
            private TextMeshProUGUI _wait;
            private string _shown;
            private bool _wasOver;

            internal KeyBoxView(PanelKit kit, Transform within, KeyRow row, bool isSecond)
            {
                _kit = kit;
                _row = row;
                _isSecond = isSecond;
                Place at = OptionsLook.KeyBox(isSecond);
                _box = new PanelBox(kit, "Box", within, ViewerLook.SmallRadius);
                _box.Put(at);
                // Beside the box and not in it, as an empty one has no box.
                Place From(Place inBox) => new Place(at.X + inBox.X, at.Y + inBox.Y, inBox.Width, inBox.Height);
                _frame = kit.Frame("Frame", within, at);
                _plus = kit.Shape("Plus", within, From(OptionsLook.KeyPlus), Symbol.Plus);
                _cross = kit.Shape("Cross", within, From(OptionsLook.KeyCross), Symbol.Cross);
                _key = UiKit.Label("Key", _box.Part, OptionsLook.KeyWords(false), OptionsLook.KeyText);
            }

            /// <param name="isLit">Its row stands out.</param>
            /// <param name="part">What of the row the mouse is on.</param>
            internal void Paint(bool isLit, int part, bool isPressed, ViewerPalette palette)
            {
                KeyBoxState state = _row.StateOf(_isSecond);
                string key = state == KeyBoxState.Asks ? _row.Wanted : _row.KeyIn(_isSecond);
                bool rests = state == KeyBoxState.Rests, isOnClear = part == (_isSecond ? KeyRow.ClearAlternative : KeyRow.ClearKey), isOver = rests && (isOnClear || part == (_isSecond ? KeyRow.Alternative : KeyRow.Key)), hasKey = key.Length > 0;
                PaintAround(state, palette);
                _box.IsOn = hasKey || !rests;
                if (rests)
                    _box.Colour = palette.Touched(isOver ? palette.KeyBoxOver : isLit ? palette.KeyBoxInRow : palette.KeyBox, isOver && isPressed ? Touch.Pressed : Touch.None);
                PanelBox.Switch(_frame, rests && (isOver || !hasKey));
                _frame.color = isOver ? palette.Dim : palette.EmptyLine;
                PanelBox.Switch(_plus, rests && !hasKey);
                _plus.color = isOver ? palette.Text : palette.Dim;
                PanelBox.Switch(_cross, isOver && hasKey);
                _cross.color = isOnClear ? palette.Hit : palette.Text;
                PanelBox.Switch(_key, hasKey && state != KeyBoxState.Waits);
                _key.color = palette.Text;
                Write(key, isOver);
            }

            /// <summary>As much of the name as there is room for. That is only worked out when it is another.</summary>
            private void Write(string key, bool isOver)
            {
                if (ReferenceEquals(key, _shown) && isOver == _wasOver)
                    return;
                _shown = key;
                _wasOver = isOver;
                Place at = OptionsLook.KeyWords(isOver);
                UiKit.PutText(_key, at);
                _key.text = _kit.Shorten(OptionsLook.KeyText, key, at.Width);
            }

            /// <summary>The line around it while it waits or asks, and the ground within.</summary>
            private void PaintAround(KeyBoxState state, ViewerPalette palette)
            {
                bool rests = state == KeyBoxState.Rests;
                if (_inside == null)
                {
                    if (rests)
                        return;
                    _inside = new PanelBox(_kit, "Inside", _box.Part, 1);
                    UiKit.Fill(_inside.Part, -OptionsLook.KeyLine);
                    _inside.Part.SetAsFirstSibling();
                    _wait = UiKit.Label("Wait", _box.Part, OptionsLook.KeyWords(false), OptionsLook.WaitText, "Press a key");
                }
                _inside.IsOn = !rests;
                _inside.Colour = palette.OnHot;
                PanelBox.Switch(_wait, state == KeyBoxState.Waits);
                _wait.color = palette.Hot;
                if (!rests)
                    _box.Colour = ColourOf(state, palette);
            }
        }

        /// <summary>One with keys: it can be marked, and its usual keys put back.</summary>
        private abstract class KeysView : LitView
        {
            private readonly RowOfKeys _row;
            private readonly Image _mark;
            private readonly TextMeshProUGUI _default;

            private protected KeysView(PanelKit kit, Transform within, RowOfKeys row, Place words) : base(kit, within, row, words)
            {
                _row = row;
                _mark = kit.Box("Mark", Part, OptionsLook.RowMark);
                _default = UiKit.Label("Default", Part, OptionsLook.DefaultWords, OptionsLook.BesideKeyText, "Default");
            }

            /// <returns>Whether the row stands out.</returns>
            private protected bool PaintRow(int part, bool isPressed, ViewerPalette palette)
            {
                KeyBoxState marked = _row.Marked;
                bool isMarked = marked != KeyBoxState.Rests, isLit = part >= 0 || isMarked;
                Light(isLit, isPressed, palette);
                PanelBox.Switch(_mark, isMarked);
                if (isMarked)
                    _mark.color = ColourOf(marked, palette);
                PanelBox.Switch(_default, part >= 0);
                _default.color = part == RowOfKeys.Default ? palette.Text : palette.Dim;
                return isLit;
            }
        }

        private sealed class KeyView : KeysView
        {
            private readonly KeyBoxView[] _boxes;

            internal KeyView(PanelKit kit, Transform within, KeyRow row) : base(kit, within, row, row.IsOneOfMany ? OptionsLook.InnerWords : OptionsLook.RowWords) =>
                _boxes = new[] { new KeyBoxView(kit, Part, row, false), new KeyBoxView(kit, Part, row, true) };

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                bool isLit = PaintRow(part, false, palette);
                foreach (KeyBoxView box in _boxes)
                    box.Paint(isLit, part, isPressed, palette);
            }
        }

        private sealed class KeyListView : KeysView
        {
            private readonly KeyListRow _row;
            /// <summary>All of its keys in one box, for while it is closed.</summary>
            private readonly PanelBox _box;
            private readonly TextMeshProUGUI _open;
            private readonly Image _down, _up;

            internal KeyListView(PanelKit kit, Transform within, KeyListRow row) : base(kit, within, row, OptionsLook.RowWords)
            {
                _row = row;
                _box = new PanelBox(kit, "Box", Part, ViewerLook.SmallRadius, OptionsLook.KeyText);
                _box.Put(OptionsLook.KeyBox(false));
                _open = UiKit.Label("Open", Part, OptionsLook.OneByOne, OptionsLook.BesideKeyText, "One by one");
                _down = kit.Shape("Down", Part, OptionsLook.OpensArrow(false), Symbol.Down);
                _up = kit.Shape("Up", Part, OptionsLook.OpensArrow(true), Symbol.Up);
            }

            internal override void Paint(int part, bool isPressed, ViewerPalette palette)
            {
                bool isLit = PaintRow(part, isPressed && part == KeyListRow.Itself, palette), isOpen = _row.IsOpen;
                Words.text = _row.Words;
                _box.IsOn = !isOpen;
                _box.Colour = isLit ? palette.KeyBoxInRow : palette.KeyBox;
                _box.Label.text = _row.Keys;
                _box.Label.color = palette.Text;
                PanelBox.Switch(_open, !isOpen);
                PanelBox.Switch(_down, !isOpen);
                PanelBox.Switch(_up, isOpen);
                _open.color = _down.color = _up.color = part == KeyListRow.Itself ? palette.Text : palette.Dim;
            }
        }

        /// <summary>The rows of one tab. They are all there, and moved together when it is scrolled.</summary>
        private sealed class Page
        {
            internal readonly OptionTab Tab;
            internal readonly RectTransform Part;
            /// <summary>One for each of <see cref="_rows"/>.</summary>
            internal RowView[] Views { get; private set; }
            private readonly PanelKit _kit;
            /// <summary>Those of the tab, when it was looked at last.</summary>
            private OptionRow[] _rows = { };
            /// <summary>All that were ever made, as rows that are closed can be opened again.</summary>
            private readonly Dictionary<OptionRow, RowView> _all = new Dictionary<OptionRow, RowView>();
            /// <summary>What was seen of each row last.</summary>
            private double[] _shown;

            internal Page(PanelKit kit, Transform within, OptionTab tab)
            {
                _kit = kit;
                Tab = tab;
                Part = UiKit.Part(tab.Name, within, default);
                TakeRows();
            }

            /// <returns>Whether the tab has other rows than before.</returns>
            internal bool TakeRows()
            {
                if (ReferenceEquals(_rows, Tab.Rows))
                    return false;
                foreach (OptionRow row in _rows)
                    _all[row].Put(row, false);
                _rows = Tab.Rows;
                _shown = new double[_rows.Length];
                Views = Array.ConvertAll(_rows, row =>
                {
                    if (!_all.TryGetValue(row, out RowView view))
                        _all.Add(row, view = ViewOf(_kit, Part, row));
                    view.Put(row, true);
                    return view;
                });
                return true;
            }

            private static RowView ViewOf(PanelKit kit, Transform within, OptionRow row)
            {
                switch (row)
                {
                    case SwitchRow one:
                        return new SwitchView(kit, within, one);
                    case ColoursRow one:
                        return new ColoursView(kit, within, one);
                    case SliderRow one:
                        return new SliderView(kit, within, one);
                    case KeyRow one:
                        return new KeyView(kit, within, one);
                    case KeyListRow one:
                        return new KeyListView(kit, within, one);
                    default:
                        return new HeadingView(within, (HeadingRow)row);
                }
            }

            /// <summary>One of its settings isn't any more what it was when this was asked last.</summary>
            internal bool HasChanged()
            {
                bool has = false;
                for (int i = 0; i < _shown.Length; i++)
                {
                    double now = Tab.Rows[i].State;
                    has |= !now.Equals(_shown[i]);
                    _shown[i] = now;
                }
                return has;
            }
        }

        // ---- the window ----

        private readonly OptionTabs _tabs;
        private readonly Page[] _pages;
        private readonly PanelBox _back, _reset, _closeBox;
        private readonly PanelBox[] _tabBoxes;
        private readonly Image[] _tabLines;
        private readonly Image _cross, _headerDivider, _headerLine, _footLine, _rail, _handle;
        private readonly KeyCap _key;
        private readonly TextMeshProUGUI _foot, _question;
        /// <summary>What can be answered to that.</summary>
        private readonly PanelBox _use, _cancel, _cancelInside;
        /// <summary>What is seen of the rows.</summary>
        private readonly RectTransform _view;
        private Place _window, _railAt, _resetAt, _closeAt, _keyAt, _useAt, _cancelAt;
        private Place[] _tabsAt = { };
        private string _footWords;

        /// <summary>What the mouse holds: the handle, or something in a row.</summary>
        private bool _holdsHandle;
        private OptionRow _holds;
        /// <summary>It was only just pressed. / What it holds has changed its setting, which isn't in the file yet.</summary>
        private bool _isFresh, _isUnsaved;

        internal OptionsWindow(PanelKit kit, ViewerSession session, OptionTabs tabs) : base("Options", kit, session)
        {
            _tabs = tabs;
            _back = new PanelBox(kit, "Background", Part, ViewerLook.Radius);
            _tabBoxes = new PanelBox[tabs.All.Length];
            _tabLines = new Image[tabs.All.Length];
            for (int i = 0; i < _tabBoxes.Length; i++)
            {
                _tabBoxes[i] = new PanelBox(kit, "Tab", _back.Part, ViewerLook.SmallRadius, OptionsLook.TabText, tabs.All[i].Name);
                _tabLines[i] = kit.Box("Line", _tabBoxes[i].Part, default);
            }
            _reset = new PanelBox(kit, "Reset", _back.Part, ViewerLook.SmallRadius, OptionsLook.ResetText);
            _headerDivider = kit.Box("Divider", _back.Part, default);
            _closeBox = new PanelBox(kit, "Close", _back.Part, ViewerLook.SmallRadius);
            _key = new KeyCap(kit, _back.Part, ViewerLook.KeyText);
            _cross = kit.Shape("Cross", _back.Part, OptionsLook.Cross, Symbol.Cross);
            _headerLine = kit.Box("Line", _back.Part, OptionsLook.HeaderLine);
            _view = UiKit.Part("Rows", _back.Part, default);
            _view.gameObject.AddComponent<RectMask2D>();
            _pages = Array.ConvertAll(tabs.All, tab => new Page(kit, _view, tab));
            _rail = kit.Box("Rail", _back.Part, default, ViewerLook.SmallRadius);
            _handle = kit.Box("Handle", _back.Part, default, ViewerLook.SmallRadius);
            _footLine = kit.Box("Line", _back.Part, default);
            _foot = UiKit.Label("Foot", _back.Part, default, OptionsLook.FootText);
            _question = UiKit.Label("Question", _back.Part, default, OptionsLook.QuestionText);
            _use = new PanelBox(kit, "Use", _back.Part, ViewerLook.SmallRadius, OptionsLook.AnswerText, UseIt);
            _cancel = new PanelBox(kit, "Cancel", _back.Part, ViewerLook.SmallRadius);
            _cancelInside = new PanelBox(kit, "Inside", _cancel.Part, 1, OptionsLook.AnswerText, CancelIt);
            UiKit.Fill(_cancelInside.Part, -1);
            foreach (OptionTab tab in tabs.All)
                if (tab is KeyTab keys)
                    keys.IsTooLong = name => kit.WidthOf(OptionsLook.KeyText, name) > OptionsLook.KeyWords(true).Width;
        }

        internal override bool IsWanted => Session.Shows.HasOptions;

        internal override Place Covered => _window;

        internal override void Lay(float width, float height)
        {
            _window = OptionsLook.Window(width, height);
            _back.Put(_window);
            UiKit.Put(_view, OptionsLook.View(_window));
            _railAt = OptionsLook.Rail(_window);
            UiKit.Put(_rail.rectTransform, _railAt);
            UiKit.Put(_footLine.rectTransform, OptionsLook.FootLine(_window));
            UiKit.PutText(_foot, OptionsLook.FootWords(_window), OptionsLook.FootText.Lines);
            foreach (Page page in _pages)
                FitRows(page.Tab);
            Place[] answers = OptionsLook.Answers(_window, Array.ConvertAll(new[] { UseIt, CancelIt }, words => Kit.WidthOf(OptionsLook.AnswerText, words)));
            _use.Put(_useAt = answers[0]);
            _cancel.Put(_cancelAt = answers[1]);
            UiKit.PutText(_question, OptionsLook.Question(_window, _useAt), OptionsLook.QuestionText.Lines);

            _tabsAt = OptionsLook.Tabs(Array.ConvertAll(_tabs.All, tab => Kit.WidthOf(OptionsLook.TabText, tab.Name)));
            for (int i = 0; i < _tabsAt.Length; i++)
            {
                _tabBoxes[i].Put(_tabsAt[i]);
                UiKit.Put(_tabLines[i].rectTransform, OptionsLook.TabLine(_tabsAt[i].Width));
            }
            float key = Kit.WidthOf(ViewerLook.KeyText, Esc);
            _keyAt = OptionsLook.CloseKey(key);
            _closeAt = OptionsLook.Close(key);
            _closeBox.Put(_closeAt);
            UiKit.Put(_headerDivider.rectTransform, OptionsLook.HeaderDivider(key));
            PutReset();
            Repaint();
        }

        private void PutReset()
        {
            string words = _tabs.Now.ResetWords;
            _resetAt = OptionsLook.Reset(Kit.WidthOf(OptionsLook.ResetText, words), Kit.WidthOf(ViewerLook.KeyText, Esc));
            _reset.Put(_resetAt);
            _reset.Label.text = words;
        }

        private void FitRows(OptionTab tab) => tab.Scroll.Fit(tab.Height, OptionsLook.View(_window).Height);

        private Page Shown => _pages[_tabs.Number];

        /// <summary>The row that the mouse holds something of, or else the one that it is on. -1 for none.</summary>
        private int RowNow
        {
            get
            {
                if (_holds != null)
                    return Array.IndexOf(_tabs.Now.Rows, _holds);
                int row = _holdsHandle || IsWaiting || Over < FirstRow ? -1 : (Over - FirstRow) / PartsOfRow;
                // There can be fewer than when the mouse was looked at.
                return row < _tabs.Now.Rows.Length ? row : -1;
            }
        }

        /// <summary>The part of that row.</summary>
        private int PartNow => _holds != null || Over < FirstRow ? OptionRow.Nothing : (Over - FirstRow) % PartsOfRow;

        private string FootNow
        {
            get
            {
                OptionTab tab = _tabs.Now;
                int row = RowNow;
                return tab.Says ?? (row >= 0 ? tab.Rows[row].FootAt(PartNow) : Over == Reset ? tab.ResetFoot : null) ?? tab.General;
            }
        }

        private protected override void Update()
        {
            _tabs.Now.Follow(Time.realtimeSinceStartupAsDouble);
            bool hasOthers = Shown.TakeRows();
            if (hasOthers)
                FitRows(_tabs.Now);
            if (Shown.HasChanged() || hasOthers || !ReferenceEquals(FootNow, _footWords))
                Repaint();
            if (IsStale)
                Paint();
        }

        private void Paint()
        {
            _back.Colour = Palette.GroundOfOptions;
            _headerLine.color = _footLine.color = _rail.color = Palette.Edge;
            _headerDivider.color = Palette.Divider;
            for (int i = 0; i < _tabBoxes.Length; i++)
            {
                bool isOpen = i == _tabs.Number;
                _tabBoxes[i].Colour = Palette.Touched(isOpen ? Palette.Cell : Color.clear, isOpen ? Touch.None : TouchOf(FirstTab + i));
                _tabBoxes[i].Label.color = isOpen ? Palette.Hot : Palette.Text;
                PanelBox.Switch(_tabLines[i], isOpen);
                _tabLines[i].color = Palette.Hot;
                PanelBox.Switch(_pages[i].Part, isOpen);
            }
            _reset.Colour = Palette.Touched(Color.clear, TouchOf(Reset));
            _reset.Label.color = Palette.Dim;
            _closeBox.Colour = Palette.Touched(Color.clear, TouchOf(Close));
            _key.Show(Esc, _keyAt, Palette);
            _cross.color = Palette.Text;

            OptionTab tab = _tabs.Now;
            UiKit.Put(Shown.Part, new Place(0, -tab.Scroll.By, OptionsLook.View(_window).Width, tab.Height));
            int now = RowNow;
            for (int i = 0; i < tab.Rows.Length; i++)
                Shown.Views[i].Paint(i == now ? PartNow : -1, i == now && TouchOf(Over) == Touch.Pressed, Palette);
            PanelBox.Switch(_rail, tab.Scroll.IsNeeded);
            PanelBox.Switch(_handle, tab.Scroll.IsNeeded);
            UiKit.Put(_handle.rectTransform, tab.Scroll.Handle(_railAt));
            _handle.color = _holdsHandle || Over == Rail ? Palette.Text : Palette.Dim;

            _footWords = FootNow;
            bool isAsking = tab.IsAsking;
            PanelBox.Switch(_foot, !isAsking);
            PanelBox.Switch(_question, isAsking);
            _use.IsOn = _cancel.IsOn = isAsking;
            (isAsking ? _question : _foot).text = _footWords;
            _foot.color = Palette.Dim;
            _question.color = Palette.Hit;
            _use.Colour = Palette.Touched(Palette.Hot, TouchOf(Use));
            _use.Label.color = Palette.OnHot;
            _cancel.Colour = Palette.Dim;
            _cancelInside.Colour = Palette.Touched(Palette.OnHot, TouchOf(Cancel));
            _cancelInside.Label.color = Palette.Text;
        }

        // ---- the mouse ----

        private static int PartOf(int row, int part) => FirstRow + row * PartsOfRow + part;

        /// <summary>From the top left of the window.</summary>
        private Vector2 Inside(Vector2 at) => new Vector2(at.x - _window.X, at.y - _window.Y);

        internal override int At(Vector2 at)
        {
            if (!_window.Contains(at))
                return Nothing;
            Vector2 inside = Inside(at);
            if (_closeAt.Contains(inside))
                return Close;
            if (_resetAt.Contains(inside))
                return Reset;
            for (int i = 0; i < _tabsAt.Length; i++)
                if (_tabsAt[i].Contains(inside))
                    return FirstTab + i;
            OptionTab tab = _tabs.Now;
            if (tab.IsAsking && _useAt.Contains(inside))
                return Use;
            if (tab.IsAsking && _cancelAt.Contains(inside))
                return Cancel;
            if (tab.Scroll.IsNeeded && OptionsLook.RailArea(_window).Contains(inside))
                return Rail;
            Place view = OptionsLook.View(_window);
            if (!view.Contains(inside))
                return Itself;
            int row = tab.At(new Vector2(inside.x, inside.y - view.Y), out int part);
            return row < 0 ? Itself : PartOf(row, part);
        }

        internal override void Press(int part)
        {
            if (part == Close)
                Session.ToggleOptions();
            else if (part == Reset)
                Do(_tabs.Now.PutBack());
            else if (part == Use)
                Do(_tabs.Now.UseHere());
            else if (part == Cancel)
                StopChoosing();
            else if (part == Rail)
                _holdsHandle = _isFresh = true;
            else if (part >= FirstRow)
                Press(_tabs.Now.Rows[(part - FirstRow) / PartsOfRow], (part - FirstRow) % PartsOfRow);
            else if (part >= FirstTab)
                Open(part - FirstTab);
        }

        private void Press(OptionRow row, int part)
        {
            if (row.IsDragged(part))
                _holds = row;
            else if (part != OptionRow.Nothing)
                Do(_tabs.Now.Press(row, part));
        }

        /// <param name="problem">What came of something that was done.</param>
        private void Do(Exception problem)
        {
            Tell(problem);
            Repaint();
        }

        private void Open(int tab)
        {
            StopChoosing();
            _tabs.Number = tab;
            PutReset();
            Repaint();
        }

        internal override bool IsHeld => _holdsHandle || _holds != null;

        internal override void Drag(Vector2 at)
        {
            Vector2 inside = Inside(at);
            if (_holds != null)
            {
                bool changed = false;
                // It counts at once, but the file is written when it is let go of.
                Settings.ChangeUnsaved(() => changed = _holds.Drag(inside.x));
                _isUnsaved |= changed;
                return;
            }
            Scrolling scroll = _tabs.Now.Scroll;
            float was = scroll.By;
            if (_isFresh)
                scroll.Grab(inside.y, _railAt);
            else
                scroll.Drag(inside.y, _railAt);
            _isFresh = false;
            if (scroll.By != was)
                Repaint();
        }

        internal override void LetGo()
        {
            if (!IsHeld)
                return;
            _holdsHandle = false;
            _holds = null;
            Repaint();
            if (_isUnsaved)
                Tell(Settings.Save());
            _isUnsaved = false;
        }

        internal override void Wheel(float notches)
        {
            Scrolling scroll = _tabs.Now.Scroll;
            float was = scroll.By;
            scroll.To(was - notches * OptionsLook.WheelStep);
            if (scroll.By != was)
                Repaint();
        }

        /// <summary>What was changed counts all the same, so it is only said that it won't last, and not at every change.</summary>
        /// <param name="problem">Why the file couldn't be written, or null.</param>
        private void Tell(Exception problem)
        {
            if (problem != null && !_tabs.HasSaidProblem)
            {
                Plugin.Log.LogWarning($"The settings couldn't be saved ({problem.GetType().Name}: {problem.Message}).");
                Notices.Show(CantSave);
            }
            _tabs.HasSaidProblem = problem != null;
        }

        // ---- keys ----

        private KeyTab Keys => _tabs.Now as KeyTab;

        /// <summary>A box waits for a key, so whatever is pressed is for that, and does nothing else.</summary>
        internal bool IsWaiting => Keys?.IsWaiting == true;

        /// <summary>It is asked what to do about a key that something else has.</summary>
        internal bool IsAsking => _tabs.Now.IsAsking;

        /// <summary>A key or a button of the mouse goes down or up. Only to be told while it waits for one.</summary>
        internal void PressKey(KeyOrButton key, Key modifier) => Do(Keys.PressKey(key, modifier));

        internal void LetGoOfKey(KeyOrButton key) => Do(Keys.LetGoOfKey(key));

        /// <summary>Nothing waits for a key or asks about one any more, and all keys are as they were. Can be called any time.</summary>
        internal void StopChoosing()
        {
            _tabs.Now.Cancel();
            Repaint();
        }

        /// <summary>The left button was pressed while a box waits. Anywhere else than on that box this ends the waiting, and does nothing else.</summary>
        /// <param name="part">Where it was, or <see cref="ViewerPanel.Nothing"/> beside the window.</param>
        internal void PressWhileWaiting(int part)
        {
            if (part < FirstRow || !(_tabs.Now.Rows[(part - FirstRow) / PartsOfRow] is KeyRow row) || row.StateOfPart((part - FirstRow) % PartsOfRow) != KeyBoxState.Waits)
                StopChoosing();
        }

        internal override void Rest()
        {
            LetGo();
            StopChoosing();
        }
    }
}
