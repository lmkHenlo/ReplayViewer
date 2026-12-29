using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>The four views, in the middle above the bar. The one that is shown is marked.</summary>
    internal sealed class ViewButtons : ViewerPanel
    {
        private const int First = 1;
        /// <summary>In the order of <see cref="ViewKind"/>. The first goes by who is watched.</summary>
        private readonly string[] _names = { null, "Third person", "Ball", "Free camera" };
        private readonly float[] _widths;
        private readonly Image _shadow;
        private readonly PanelBox _box;
        private readonly PanelBox[] _buttons;
        private Place _around;
        private Place[] _places;
        private float _width, _height;
        private ViewKind _kind;
        private int _watched = -1;

        internal ViewButtons(PanelKit kit, ViewerSession session) : base("Views", kit, session)
        {
            _shadow = kit.Shadow(Part);
            _box = new PanelBox("Background", Part, ViewerLook.ViewsRadius);
            _widths = new float[_names.Length];
            _buttons = new PanelBox[_names.Length];
            for (int i = 0; i < _names.Length; i++)
                _buttons[i] = new PanelBox("View", Part, ViewerLook.ViewRadius, ViewerLook.ViewText, _names[i] ?? "");
        }

        internal override void Lay(float width, float height)
        {
            _width = width;
            _height = height;
            _watched = -1;
        }

        private protected override void Update()
        {
            ViewChoice choice = Session.View.Choice;
            if (choice.Kind != _kind || choice.Watched != _watched)
            {
                _kind = choice.Kind;
                _watched = choice.Watched;
                Put();
            }
            if (IsStale)
                Paint();
        }

        private void Put()
        {
            Watchable who = Session.View.People.All[_watched];
            _names[0] = PanelWords.ViewOf(_kind == ViewKind.Free ? null : who.Name ?? "", _watched == Watchables.Me);
            _buttons[0].Label.text = _names[0];
            for (int i = 0; i < _names.Length; i++)
                // As in use, so that nothing moves when another is.
                _widths[i] = Mathf.Min(Kit.WidthOf(ViewerLook.ViewOnText, _names[i]), ViewerLook.MostView);
            _places = ViewerLook.Views(_widths, _width, _height, out _around);
            PanelKit.PutShadow(_shadow, _around);
            _box.Put(_around);
            for (int i = 0; i < _places.Length; i++)
            {
                _buttons[i].Put(_places[i]);
                float edge = (_places[i].Width - _widths[i]) / 2;
                UiKit.Put(_buttons[i].Label.rectTransform, new Place(edge, 0, _widths[i], _places[i].Height));
            }
            Repaint();
        }

        private void Paint()
        {
            _shadow.color = Palette.Shadow;
            _box.Paint(Palette.Side, Palette.ButtonLine);
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool isOn = i == (int)_kind;
                Touch touch = TouchOf(First + i);
                UiKit.SetFont(_buttons[i].Label, isOn ? ViewerLook.ViewOnText.Font : ViewerLook.ViewText.Font);
                if (isOn)
                {
                    _buttons[i].Paint(Palette, ButtonKind.On, touch);
                    continue;
                }
                Color inside = touch == Touch.None ? Palette.Side : Palette.Row;
                _buttons[i].Paint(inside, inside);
                _buttons[i].Label.color = Palette.Text;
            }
        }

        internal override int At(Vector2 at)
        {
            if (!_around.Contains(at))
                return Nothing;
            for (int i = 0; i < _places.Length; i++)
                if (_places[i].Contains(at))
                    return First + i;
            return Itself;
        }

        internal override void Press(int part)
        {
            if (part >= First)
                Session.Keys.Show((ViewKind)(part - First));
        }
    }

    /// <summary>The mod's own lines, above the view buttons, the newest at the bottom. The mouse goes through them.</summary>
    internal sealed class SaidLines : ViewerPanel
    {
        private readonly List<Image> _shadows = new List<Image>();
        private readonly List<PanelBox> _boxes = new List<PanelBox>();
        private float _width, _height;
        private int _version = -1;

        internal SaidLines(PanelKit kit, ViewerSession session) : base("Lines", kit, session) { }

        internal override void Lay(float width, float height)
        {
            _width = width;
            _height = height;
            Repaint();
        }

        private protected override void Update()
        {
            IReadOnlyList<string> lines = Notices.Now(out int version);
            Notices.AreOnPanels = true;
            if (version == _version && !IsStale)
                return;
            _version = version;
            while (_boxes.Count < lines.Count)
            {
                _shadows.Add(Kit.Shadow(Part));
                _boxes.Add(new PanelBox("Line", Part, ViewerLook.SaidRadius, ViewerLook.SaidText));
            }
            float below = 0;
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                bool isThere = i < lines.Count;
                _boxes[i].IsOn = isThere;
                PanelBox.Switch(_shadows[i], isThere);
                if (!isThere)
                    continue;
                float text = Kit.WidthOf(ViewerLook.SaidText, lines[i]), high = ViewerLook.SaidHeightOf(text, _width);
                Place at = ViewerLook.Said(text + ViewerLook.SaidPadding, high, below, _width, _height);
                below += high + ViewerLook.SaidGap;
                _boxes[i].Label.text = lines[i];
                _boxes[i].Put(at);
                UiKit.Put(_boxes[i].Label.rectTransform, new Place(ViewerLook.SaidPadding / 2 - 1, 0, at.Width - ViewerLook.SaidPadding + 2, at.Height));
                PanelKit.PutShadow(_shadows[i], at);
                _boxes[i].Paint(Palette.Side, Palette.ButtonLine);
                _boxes[i].Label.color = Palette.Text;
                _shadows[i].color = Palette.Shadow;
            }
        }

        internal override void Rest() => Notices.AreOnPanels = false;
    }
}
