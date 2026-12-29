using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The options, at the right over the match, which goes on meanwhile. What is in it, and what a click does to a setting, says
    /// <see cref="OptionTabs"/>. It shows what the settings say, whoever has changed them.
    /// </summary>
    internal sealed class OptionsWindow : ViewerPanel
    {
        private const string Esc = "Esc", CantSave = "The options can't be saved for next time. Details are in the log.";
        private const int Close = 1, Reset = 2, Rail = 3, FirstTab = 4, FirstRow = 10;
        /// <summary>The parts of one row: itself, and what can be pressed in it.</summary>
        private const int PartsOfRow = 8;

        // ---- the rows ----

        /// <summary>What a row looks like: here what most have, and in the others what each kind has in addition.</summary>
        private abstract class RowView
        {
            private protected readonly RectTransform Part;

            private protected RowView(Transform within, OptionRow row) => Part = UiKit.Part(row.Words, within, new Place(0, row.Y, OptionsLook.RowBox.Right, row.Step));

            /// <param name="isOver">The mouse is on it, or holds something of it.</param>
            /// <param name="isPressed">It is pressed as a whole.</param>
            internal abstract void Paint(bool isOver, bool isPressed, ViewerPalette palette);
        }

        private sealed class HeadingView : RowView
        {
            private readonly TextMeshProUGUI _words;

            internal HeadingView(Transform within, OptionRow row) : base(within, row) => _words = UiKit.Label("Text", Part, OptionsLook.HeadingWords, OptionsLook.HeadingText, row.Words);

            internal override void Paint(bool isOver, bool isPressed, ViewerPalette palette) => _words.color = palette.Hot;
        }

        /// <summary>One with something at its right that can be changed, and what that is now in words.</summary>
        private abstract class ValueView : RowView
        {
            private readonly PanelBox _box;
            private readonly TextMeshProUGUI _words;
            private protected readonly TextMeshProUGUI Value;

            private protected ValueView(PanelKit kit, Transform within, OptionRow row, Place value) : base(within, row)
            {
                _box = new PanelBox(kit, "Background", Part, ViewerLook.SmallRadius);
                _box.Put(OptionsLook.RowBox);
                _words = UiKit.Label("Text", Part, OptionsLook.RowWords, OptionsLook.RowText, row.Words);
                Value = UiKit.Label("Value", Part, value, OptionsLook.ValueText);
            }

            internal override void Paint(bool isOver, bool isPressed, ViewerPalette palette)
            {
                _box.IsOn = isOver;
                _box.Colour = palette.Touched(palette.Cell, isPressed ? Touch.Pressed : Touch.None);
                _words.color = Value.color = palette.Text;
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

            internal override void Paint(bool isOver, bool isPressed, ViewerPalette palette)
            {
                base.Paint(isOver, isPressed, palette);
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

            internal override void Paint(bool isOver, bool isPressed, ViewerPalette palette)
            {
                base.Paint(isOver, isPressed, palette);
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

            internal override void Paint(bool isOver, bool isPressed, ViewerPalette palette)
            {
                base.Paint(isOver, isPressed, palette);
                Value.text = _row.Value;
                _rail.Colour = palette.Rail;
                _done.Put(OptionsLook.SliderDone(_row.Along));
                _done.Colour = palette.Hot;
                _knob.Put(OptionsLook.SliderKnob(_row.Along));
                _knob.Colour = palette.Text;
            }
        }

        /// <summary>The rows of one tab. They are all there, and moved together when it is scrolled.</summary>
        private sealed class Page
        {
            internal readonly OptionTab Tab;
            internal readonly RectTransform Part;
            internal readonly RowView[] Views;
            /// <summary>What was seen of each row last.</summary>
            private readonly double[] _shown;

            internal Page(PanelKit kit, Transform within, OptionTab tab)
            {
                Tab = tab;
                Part = UiKit.Part(tab.Name, within, default);
                Views = new RowView[tab.Rows.Length];
                _shown = new double[tab.Rows.Length];
                for (int i = 0; i < Views.Length; i++)
                    Views[i] = ViewOf(kit, Part, tab.Rows[i]);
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
                    default:
                        return new HeadingView(within, row);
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
        private readonly TextMeshProUGUI _foot;
        /// <summary>What is seen of the rows.</summary>
        private readonly RectTransform _view;
        private Place _window, _railAt, _resetAt, _closeAt, _keyAt;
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
                page.Tab.Scroll.Fit(page.Tab.Height, OptionsLook.View(_window).Height);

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

        private Page Shown => _pages[_tabs.Number];

        /// <summary>The row that the mouse holds something of, or else the one that it is on. -1 for none.</summary>
        private int RowNow => _holds != null ? Array.IndexOf(_tabs.Now.Rows, _holds) : _holdsHandle || Over < FirstRow ? -1 : (Over - FirstRow) / PartsOfRow;

        private string FootNow
        {
            get
            {
                int row = RowNow;
                return (row >= 0 ? _tabs.Now.Rows[row].Foot : Over == Reset ? _tabs.Now.ResetFoot : null) ?? OptionTabs.General;
            }
        }

        private protected override void Update()
        {
            if (Shown.HasChanged() || !ReferenceEquals(FootNow, _footWords))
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
                Shown.Views[i].Paint(i == now, tab.Rows[i] is SwitchRow && TouchOf(PartOf(i, 1)) == Touch.Pressed, Palette);
            PanelBox.Switch(_rail, tab.Scroll.IsNeeded);
            PanelBox.Switch(_handle, tab.Scroll.IsNeeded);
            UiKit.Put(_handle.rectTransform, tab.Scroll.Handle(_railAt));
            _handle.color = _holdsHandle || Over == Rail ? Palette.Text : Palette.Dim;

            _footWords = FootNow;
            _foot.text = _footWords;
            _foot.color = Palette.Dim;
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
                Tell(Settings.Change(_tabs.Now.PutBack));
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
                Tell(Settings.Change(() => row.Press(part)));
        }

        private void Open(int tab)
        {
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

        internal override void Rest() => LetGo();
    }
}
