using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>Hears the mouse's wheel for everything that it is around.</summary>
    internal sealed class WheelArea : MonoBehaviour, IScrollHandler
    {
        internal Action<float> Turned;

        public void OnScroll(PointerEventData eventData) => Turned?.Invoke(eventData.scrollDelta.y);
    }

    /// <summary>
    /// All that is seen of the replay list, at the places that <see cref="ListLook"/> says and in the colours of a
    /// <see cref="ListPalette"/>. It shows what it is told, and decides nothing.
    /// </summary>
    internal sealed class ReplayListView
    {
        private static readonly string[] FilterNames = { "All", "Hosted", "Joined" }, ButtonNames = { "Watch", "Pin", "Edit note", "Delete", "Open folder", "Back" }, RowNames = { "Replay list", "Viewer" };

        internal readonly TextButton[] Filters = new TextButton[FilterNames.Length], Buttons = new TextButton[ButtonNames.Length];
        /// <summary>The list's row, and the viewer's below it.</summary>
        internal readonly ColourSquare[] Squares = new ColourSquare[ListPalette.Count], ViewerSquares = new ColourSquare[ListPalette.Count];
        internal readonly Scrollbar Bar;
        internal readonly WheelArea Wheel;
        private readonly Action<ReplayRow> _made;
        private readonly List<ReplayRow> _rows = new List<ReplayRow>();
        private readonly TextMeshProUGUI[] _headings = new TextMeshProUGUI[ReplayList.Headings];
        private readonly RectTransform _panel, _pageArea, _lines;
        private readonly Image _back, _upright, _side, _strip, _page, _lineBox;
        private readonly Image[] _waves = new Image[ListPalette.Of(default).Waves.Length];
        private readonly List<Image> _rings = new List<Image>();
        private readonly TextMeshProUGUI _title, _empty, _line;
        /// <summary>What the squares of each choice are for.</summary>
        private readonly TextMeshProUGUI[] _squareLabels = new TextMeshProUGUI[RowNames.Length];
        private Vector2 _size;
        private float _width;
        private ListPalette _palette, _viewers;

        /// <param name="made">Gets every row once.</param>
        internal ReplayListView(Transform root, ListPalette palette, Action<ListFilter> filter, Action<ColourChoice, ListPreset> colour, Action<ListButton> press, Action<ReplayRow> made)
        {
            _palette = palette;
            _made = made;
            _back = UiKit.Box("Background", root, default, 0);
            UiKit.Fill(_back.rectTransform);
            // Nothing of the menu behind it can be clicked.
            _back.raycastTarget = true;
            for (int i = 0; i < _waves.Length; i++)
                _waves[i] = UiKit.Picture("Wave", root, default, UiKit.Wave);
            _upright = UiKit.Box("Upright line", root, default, 0);
            _side = UiKit.Box("Side", root, default, 0);

            _title = UiKit.Label("Title", root, ListLook.Title, ListLook.TitleText, "Replays");
            for (int i = 0; i < Filters.Length; i++)
            {
                var one = (ListFilter)i;
                Filters[i] = UiKit.Button(FilterNames[i], root, ListLook.FilterRadius, ListLook.FilterText, () => filter(one));
                Filters[i].Indent(ListLook.FilterTextX);
                GameParts.AddSound(Filters[i].Button, true);
            }

            for (int row = 0; row < RowNames.Length; row++)
            {
                var of = (ColourChoice)row;
                _squareLabels[row] = UiKit.Label(RowNames[row], root, default, ListLook.SquareText, RowNames[row]);
                ColourSquare[] squares = RowOf(of);
                for (int i = 0; i < squares.Length; i++)
                {
                    var one = (ListPreset)i;
                    squares[i] = new ColourSquare(one.ToString(), root, ListPalette.Of(one), () => colour(of, one));
                    GameParts.AddSound(squares[i].Button);
                }
            }

            _strip = UiKit.Box("Panel", root, default, ListLook.PanelRadius);
            _strip.raycastTarget = true;
            _panel = _strip.rectTransform;
            Wheel = _strip.gameObject.AddComponent<WheelArea>();
            _pageArea = UiKit.Part("Page area", _panel, default);
            _pageArea.gameObject.AddComponent<RectMask2D>();
            _page = UiKit.Box("Page", _pageArea, default, ListLook.PanelRadius);
            _lines = UiKit.Part("Lines", _panel, default);
            _lines.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < _headings.Length; i++)
                _headings[i] = UiKit.Label("Heading", _lines, default, ListLook.HeadingText);
            _empty = UiKit.Label("Empty", _lines, default, ListLook.EmptyText);
            UiKit.Fill(_empty.rectTransform, -60);
            Bar = UiKit.Bar(_panel, default);

            for (int i = 0; i < Buttons.Length; i++)
            {
                var one = (ListButton)i;
                Buttons[i] = UiKit.Button(ButtonNames[i], root, ListLook.ButtonRadius, ListLook.ButtonText, () => press(one));
                GameParts.AddSound(Buttons[i].Button);
            }
            _lineBox = UiKit.Box("Line", root, default, ListLook.TagRadius);
            _lineBox.gameObject.SetActive(false);
            _line = UiKit.Label("Text", _lineBox.transform, default, ListLook.LineText);
            UiKit.FillText(_line, ListLook.TagPadding, ListLook.TagPadding - 1);
        }

        private ColourSquare[] RowOf(ColourChoice of) => of == ColourChoice.List ? Squares : ViewerSquares;

        /// <summary>Gives all but the filters and buttons other colours. Nothing else changes.</summary>
        /// <param name="viewers">What the viewer has. It only says which of its squares is in use.</param>
        internal void Paint(ListPalette palette, ListPalette viewers)
        {
            _palette = palette;
            _viewers = viewers;
            bool hasWaves = palette.HasScenery && UiKit.Wave != null;
            for (int i = 0; i < _waves.Length; i++)
            {
                _waves[i].gameObject.SetActive(hasWaves);
                _waves[i].color = palette.Waves[i];
            }
            _upright.gameObject.SetActive(!hasWaves);
            _side.gameObject.SetActive(!hasWaves);
            _upright.color = palette.Upright;
            _side.color = palette.Side;
            _title.color = palette.Title;
            _strip.color = palette.Strip;
            _page.color = _lineBox.color = palette.Panel;
            foreach (Image ring in _rings)
                ring.color = palette.Ring;
            foreach (TextMeshProUGUI heading in _headings)
                heading.color = palette.Heading;
            _empty.color = palette.Dim;
            _line.color = palette.Text;
            Bar.GetComponent<Image>().color = palette.Rail;
            Bar.targetGraphic.color = palette.Grip;
            for (int row = 0; row < _squareLabels.Length; row++)
            {
                _squareLabels[row].color = palette.SquareLabel;
                ColourSquare[] squares = RowOf((ColourChoice)row);
                for (int i = 0; i < squares.Length; i++)
                    squares[i].Paint(palette, i == InUse((ColourChoice)row));
            }
            foreach (TextButton filter in Filters)
                filter.Paint(palette);
            foreach (TextButton button in Buttons)
                button.Paint(palette);
            foreach (ReplayRow row in _rows)
                row.Paint(palette);
        }

        /// <summary>Whether the menu's scenery is all that is behind the list, and so can be seen.</summary>
        internal bool ShowsScenery { set => _back.color = value ? _palette.Shade : _palette.Back; }

        /// <summary>One sentence in the middle of the panel, for when there are no rows.</summary>
        internal string Empty { set => _empty.text = value ?? ""; }

        /// <summary>One sentence at the bottom.</summary>
        internal string Line
        {
            set
            {
                _line.text = value ?? "";
                PutLine();
            }
        }

        private void PutLine()
        {
            // Its text can be measured only once it is there.
            _lineBox.gameObject.SetActive(_line.text.Length > 0);
            if (_line.text.Length > 0 && _size.x > 0)
                UiKit.Put(_lineBox.rectTransform, ListLook.Line(_line.GetPreferredValues(_line.text, UiKit.Endless, UiKit.Endless).x, _size.x, _size.y));
        }

        /// <summary>Puts everything where it belongs on a screen of this size, and says how much of the list is seen.</summary>
        internal float Lay(float width, float height)
        {
            _size = new Vector2(width, height);
            for (int i = 0; i < _waves.Length; i++)
                UiKit.Put(_waves[i].rectTransform, ListLook.Wave(i, height));
            UiKit.Put(_upright.rectTransform, ListLook.Upright(height));
            UiKit.Put(_side.rectTransform, ListLook.Sidebar(height));
            for (int row = 0; row < _squareLabels.Length; row++)
            {
                var of = (ColourChoice)row;
                UiKit.PutText(_squareLabels[row], ListLook.SquareLabel(of, height));
                for (int i = 0; i < ListPalette.Count; i++)
                    UiKit.Put(RowOf(of)[i].Part, ListLook.Square(of, i, height));
            }

            Place panel = ListLook.Panel(width, height), page = ListLook.Page(panel), view = ListLook.View(panel);
            _width = view.Width;
            UiKit.Put(_panel, panel);
            UiKit.Put(_pageArea, page);
            UiKit.Put(_page.rectTransform, new Place(-ListLook.BelowStrip, 0, page.Width + ListLook.BelowStrip, page.Height));
            UiKit.Put(_lines, view);
            UiKit.Put((RectTransform)Bar.transform, ListLook.Track(view));
            int rings = UiKit.Ring == null ? 0 : ListLook.Rings(panel);
            while (_rings.Count < rings)
            {
                Image ring = UiKit.Picture("Ring", _panel, default, UiKit.Ring);
                ring.color = _palette.Ring;
                _rings.Add(ring);
            }
            for (int i = 0; i < _rings.Count; i++)
            {
                _rings[i].gameObject.SetActive(i < rings);
                if (i < rings)
                    UiKit.Put(_rings[i].rectTransform, ListLook.Ring(i, panel));
            }
            for (int i = 0; i < Buttons.Length; i++)
                UiKit.Put(Buttons[i].Part, ListLook.Button((ListButton)i, width, height));
            PutLine();

            for (int i = ReplayList.MostSeen(view.Height); i > _rows.Count;)
            {
                ReplayRow row = ReplayRow.Make(_lines, _palette);
                _rows.Add(row);
                _made(row);
            }
            // Which row shows which line hangs on how many there are.
            foreach (ReplayRow row in _rows)
                row.ShowNothing();
            return view.Height;
        }

        internal void ShowFilter(ListFilter filter)
        {
            for (int i = 0; i < Filters.Length; i++)
            {
                bool isOn = i == (int)filter;
                UiKit.Put(Filters[i].Part, ListLook.Filter((ListFilter)i, isOn));
                Filters[i].Show(true, isOn ? _palette.FilterOn : _palette.Filter, isOn ? _palette.FilterOn : _palette.FilterLine, isOn ? _palette.FilterOnText : _palette.FilterText);
            }
        }

        internal void ShowButton(ListButton button, bool works)
        {
            TextButton one = Buttons[(int)button];
            if (!works)
                one.Show(false, _palette.ButtonOff, _palette.ButtonOffLine, _palette.ButtonOffText);
            else if (button == ListButton.Watch)
                one.Show(true, _palette.Watch, _palette.WatchLine, _palette.WatchText);
            else
                one.Show(true, _palette.Button, _palette.ButtonLine, _palette.ButtonText);
        }

        /// <summary>Shows the lines that are seen now. A row that has its replay already is only moved.</summary>
        /// <param name="look">Says what a replay's row looks like, and gives its picture.</param>
        /// <param name="anew">What the replays say can have changed.</param>
        internal void ShowLines(ReplayList list, Func<ReplayEntry, (RowLook, Sprite)> look, bool anew)
        {
            (int from, int to) = list.Seen();
            int heading = 0;
            ReplayEntry selected = list.Selected;
            for (int i = from; i < from + _rows.Count; i++)
            {
                ReplayRow row = _rows[i % _rows.Count];
                ReplayEntry entry = i < to ? list.Lines[i].Entry : null;
                if (entry == null)
                {
                    row.ShowNothing();
                    if (i < to && heading < _headings.Length)
                    {
                        _headings[heading].text = list.Lines[i].Heading;
                        UiKit.PutText(_headings[heading++], ListLook.Heading(list.Lines[i].Y - list.Scroll, _width));
                    }
                    continue;
                }
                row.MoveTo(ListLook.Row(list.Lines[i].Y - list.Scroll, _width));
                if (anew || !ReferenceEquals(row.Entry, entry))
                {
                    (RowLook says, Sprite picture) = look(entry);
                    row.Show(entry, says, picture);
                }
                row.IsSelected = ReferenceEquals(entry, selected);
            }
            for (; heading < _headings.Length; heading++)
                _headings[heading].text = "";

            float handle = ListLook.Handle(list.Room, list.Height);
            Bar.gameObject.SetActive(handle < 1);
            Bar.size = handle;
            Bar.SetValueWithoutNotify(list.MostScroll > 0 ? 1 - list.Scroll / list.MostScroll : 1);
            Connect(from, to, list);
        }

        /// <summary>The row that shows a replay, or null when it isn't seen.</summary>
        internal ReplayRow RowOf(ReplayEntry entry) => entry == null ? null : _rows.Find(row => ReferenceEquals(row.Entry, entry));

        /// <summary>
        /// Where a controller goes from each part: up and down the rows, to the filters at their left and to the buttons at their
        /// right. The buttons lead back to the row that is selected. Below the filters are the squares, beginning at the one in
        /// use: the list's and then the viewer's, line by line. From the last of each line it goes on to the buttons.
        /// </summary>
        private void Connect(int from, int to, ReplayList list)
        {
            Selectable filter = Filters[(int)list.Filter].Button, watch = Buttons[0].Button;
            Selectable selected = RowOf(list.Selected);
            Selectable rowAbove = null;
            ReplayRow last = null;
            for (int i = from; i < to; i++)
            {
                ReplayRow row = list.Lines[i].Entry == null ? null : _rows[i % _rows.Count];
                if (row == null)
                    continue;
                if (last != null)
                    Lead(last, rowAbove, row, filter, watch);
                rowAbove = last;
                last = row;
            }
            if (last != null)
                Lead(last, rowAbove, to == list.Lines.Count ? watch : null, filter, watch);
            for (int i = 0; i < Filters.Length; i++)
                Lead(Filters[i].Button, i > 0 ? Filters[i - 1].Button : null, i + 1 < Filters.Length ? Filters[i + 1].Button : Squares[InUse(ColourChoice.List)].Button, null, selected != null ? selected : watch);
            const int line = ListLook.SquaresInLine;
            int lastLine = (Squares.Length - 1) / line * line;
            for (int i = 0; i < Squares.Length; i++)
            {
                int column = i % line;
                bool isFirstLine = i < line, isLastLine = i >= lastLine, isLastOfLine = column == line - 1 || i == Squares.Length - 1;
                // Where the last line is shorter, its last square is below all that are further to the right.
                int above = i - line, below = Math.Min(i + line, Squares.Length - 1);
                Lead(Squares[i].Button, isFirstLine ? Filters[Filters.Length - 1].Button : Squares[above].Button, isLastLine ? ViewerSquares[column].Button : Squares[below].Button,
                    column > 0 ? Squares[i - 1].Button : null, isLastOfLine ? watch : Squares[i + 1].Button);
                Lead(ViewerSquares[i].Button, isFirstLine ? Squares[Math.Min(lastLine + column, Squares.Length - 1)].Button : ViewerSquares[above].Button, isLastLine ? null : ViewerSquares[below].Button,
                    column > 0 ? ViewerSquares[i - 1].Button : null, isLastOfLine ? watch : ViewerSquares[i + 1].Button);
            }
            for (int i = 0; i < Buttons.Length; i++)
                Lead(Buttons[i].Button, selected != null ? selected : filter, null, i > 0 ? Buttons[i - 1].Button : filter, i + 1 < Buttons.Length ? Buttons[i + 1].Button : null);
        }

        private int InUse(ColourChoice of)
        {
            for (int i = 0; i < ListPalette.Count; i++)
                if (ReferenceEquals(of == ColourChoice.List ? _palette : _viewers, ListPalette.Of((ListPreset)i)))
                    return i;
            return 0;
        }

        private static void Lead(Selectable from, Selectable up, Selectable down, Selectable left, Selectable right) =>
            from.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }
}
