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
    /// All that is seen of the replay list, at the places that <see cref="ListLook"/> says. It shows what it is told, and
    /// decides nothing.
    /// </summary>
    internal sealed class ReplayListView
    {
        private static readonly string[] FilterNames = { "All", "Hosted", "Joined" }, ButtonNames = { "Watch", "Pin", "Edit note", "Delete", "Open folder", "Back" };

        internal readonly TextButton[] Filters = new TextButton[FilterNames.Length], Buttons = new TextButton[ButtonNames.Length];
        internal readonly Scrollbar Bar;
        internal readonly WheelArea Wheel;
        private readonly Action<ReplayRow> _made;
        private readonly List<ReplayRow> _rows = new List<ReplayRow>();
        private readonly TextMeshProUGUI[] _headings = new TextMeshProUGUI[ReplayList.Headings];
        private readonly RectTransform _panel, _lines;
        private readonly RectTransform[] _stripes = new RectTransform[ListLook.Stripes.Length];
        private readonly TextMeshProUGUI _kept, _empty, _line;
        private float _width;

        /// <param name="made">Gets every row once.</param>
        internal ReplayListView(Transform root, Action<ListFilter> filter, Action<ListButton> press, Action<ReplayRow> made)
        {
            _made = made;
            Image back = UiKit.Box("Background", root, default, 0, ListLook.Brown);
            UiKit.Fill(back.rectTransform);
            // Nothing of the menu behind it can be clicked.
            back.raycastTarget = true;
            // Their round corners are off the screen. A plain box would have ragged edges when it leans.
            for (int i = 0; i < _stripes.Length; i++)
                _stripes[i] = UiKit.Box("Stripe", root, default, ListLook.PanelRadius, ListLook.Stripes[i].Colour).rectTransform;

            UiKit.Label("Title", root, ListLook.Title, ListLook.TitleText, "Replays");
            _kept = UiKit.Label("Kept", root, ListLook.Kept, ListLook.KeptText);
            for (int i = 0; i < Filters.Length; i++)
            {
                var one = (ListFilter)i;
                Filters[i] = UiKit.Button(FilterNames[i], root, ListLook.FilterRadius, ListLook.FilterText, ListLook.IdleFilter, () => filter(one));
                Filters[i].Indent(ListLook.FilterTextX);
                GameParts.AddSound(Filters[i].Button, true);
            }

            Image panel = UiKit.Box("Panel", root, default, ListLook.PanelRadius, ListLook.PanelColour);
            panel.raycastTarget = true;
            _panel = panel.rectTransform;
            Wheel = panel.gameObject.AddComponent<WheelArea>();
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
                Buttons[i] = UiKit.Button(ButtonNames[i], root, ListLook.ButtonRadius, ListLook.ButtonText, ListLook.Cream, () => press(one));
                GameParts.AddSound(Buttons[i].Button);
            }
            _line = UiKit.Label("Line", root, default, ListLook.LineText);
        }

        internal string Kept { set => _kept.text = value; }

        /// <summary>One sentence in the middle of the panel, for when there are no rows.</summary>
        internal string Empty { set => _empty.text = value ?? ""; }

        /// <summary>One sentence at the bottom.</summary>
        internal string Line { set => _line.text = value ?? ""; }

        /// <summary>Puts everything where it belongs on a screen of this size, and says how much of the list is seen.</summary>
        internal float Lay(float width, float height)
        {
            // Long enough to reach beyond both ends though they lean, and wide enough to reach beyond the left side.
            float length = height / Mathf.Cos(ListLook.Lean * Mathf.Deg2Rad) + width;
            for (int i = 0; i < _stripes.Length; i++)
            {
                RectTransform stripe = _stripes[i];
                stripe.anchorMin = stripe.anchorMax = new Vector2(0, 1);
                stripe.pivot = new Vector2(1, 0.5f);
                stripe.sizeDelta = new Vector2(width, length);
                stripe.anchoredPosition = new Vector2(ListLook.Stripes[i].At - height / 2 * ListLook.LeanPerUnit, -height / 2);
                stripe.localRotation = Quaternion.Euler(0, 0, -ListLook.Lean);
            }
            Place panel = ListLook.Panel(width, height), view = ListLook.View(panel);
            _width = panel.Width;
            UiKit.Put(_panel, panel);
            UiKit.Put(_lines, view);
            UiKit.Put((RectTransform)Bar.transform, ListLook.Track(view));
            for (int i = 0; i < Buttons.Length; i++)
                UiKit.Put(Buttons[i].Part, ListLook.Button((ListButton)i, width, height));
            UiKit.Put(_line.rectTransform, ListLook.Line(width, height));

            for (int i = ReplayList.MostSeen(view.Height); i > _rows.Count;)
            {
                ReplayRow row = ReplayRow.Make(_lines);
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
                Filters[i].Show(true, isOn ? ListLook.Navy : ListLook.IdleFilter, isOn ? ListLook.Cream : ListLook.Navy);
            }
        }

        internal void ShowButton(ListButton button, bool works)
        {
            bool isWatch = button == ListButton.Watch;
            Buttons[(int)button].Show(works, !works ? ListLook.ButtonOff : isWatch ? ListLook.Orange : ListLook.Cream,
                !works ? ListLook.ButtonOffText : isWatch ? Color.white : ListLook.Navy);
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
                        UiKit.Put(_headings[heading++].rectTransform, ListLook.Heading(list.Lines[i].Y - list.Scroll, _width));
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
        /// right. The buttons lead back to the row that is selected.
        /// </summary>
        private void Connect(int from, int to, ReplayList list)
        {
            Selectable filter = Filters[(int)list.Filter].Button, watch = Buttons[0].Button;
            Selectable selected = RowOf(list.Selected);
            Selectable above = null;
            ReplayRow last = null;
            for (int i = from; i < to; i++)
            {
                ReplayRow row = list.Lines[i].Entry == null ? null : _rows[i % _rows.Count];
                if (row == null)
                    continue;
                if (last != null)
                    Lead(last, above, row, filter, watch);
                above = last;
                last = row;
            }
            if (last != null)
                Lead(last, above, to == list.Lines.Count ? watch : null, filter, watch);
            for (int i = 0; i < Filters.Length; i++)
                Lead(Filters[i].Button, i > 0 ? Filters[i - 1].Button : null, i + 1 < Filters.Length ? Filters[i + 1].Button : watch, null, selected != null ? selected : watch);
            for (int i = 0; i < Buttons.Length; i++)
                Lead(Buttons[i].Button, selected != null ? selected : filter, null, i > 0 ? Buttons[i - 1].Button : filter, i + 1 < Buttons.Length ? Buttons[i + 1].Button : null);
        }

        private static void Lead(Selectable from, Selectable up, Selectable down, Selectable left, Selectable right) =>
            from.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }
}
