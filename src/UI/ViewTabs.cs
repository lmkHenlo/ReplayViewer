using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>The five views, as tabs in the middle of the bar. The one that is shown is marked.</summary>
    internal sealed class ViewTabs : ViewerPanel
    {
        private const int First = 1;
        /// <summary>In the order of <see cref="ViewKind"/>. The first goes by who is watched.</summary>
        private readonly string[] _names = { null, "First person", "Third person", "Ball", "Free camera" };
        private readonly float[] _widths;
        private readonly PanelBox[] _tabs;
        private readonly Image[] _lines;
        private Place[] _places = { };
        private float _width, _height;
        private ViewKind _kind;
        private int _watched = Nothing, _length;

        internal ViewTabs(PanelKit kit, ViewerSession session) : base("Views", kit, session)
        {
            _widths = new float[_names.Length];
            _tabs = new PanelBox[_names.Length];
            _lines = new Image[_names.Length];
            for (int i = 0; i < _names.Length; i++)
            {
                _tabs[i] = new PanelBox(kit, "View", Part, ViewerLook.SmallRadius, ViewerLook.ViewText, _names[i] ?? "");
                _lines[i] = kit.Box("Line", _tabs[i].Part, default);
            }
        }

        internal override void Lay(float width, float height)
        {
            _width = width;
            _height = height;
            _watched = Nothing;
        }

        private protected override void Update()
        {
            ViewChoice choice = Session.View.Choice;
            if (choice.Kind != _kind || choice.Watched != _watched || Session.Clock.Length != _length)
            {
                _length = Session.Clock.Length;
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
            _tabs[0].Label.text = _names[0];
            for (int i = 0; i < _names.Length; i++)
                _widths[i] = Mathf.Min(Kit.WidthOf(ViewerLook.ViewText, _names[i]), ViewerLook.MostView);
            _places = ViewerLook.Views(_widths, _width, _height, TimeTexts.EndInBar(Kit, _length, _height));
            for (int i = 0; i < _places.Length; i++)
            {
                _tabs[i].Put(_places[i]);
                UiKit.PutText(_tabs[i].Label, ViewerLook.ViewWords(_places[i].Width));
                UiKit.Put(_lines[i].rectTransform, ViewerLook.ViewLine(_places[i].Width));
            }
            Repaint();
        }

        private void Paint()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool isOn = i == (int)_kind;
                _tabs[i].Colour = Palette.Touched(isOn ? Palette.Cell : Color.clear, TouchOf(First + i));
                _tabs[i].Label.color = isOn ? Palette.Hot : Palette.Text;
                PanelBox.Switch(_lines[i], isOn);
                _lines[i].color = Palette.Hot;
            }
        }

        internal override int At(Vector2 at)
        {
            for (int i = 0; i < _places.Length; i++)
                if (_places[i].Contains(at))
                    return First + i;
            return Nothing;
        }

        internal override bool HasTip(int part, out PanelTip tip)
        {
            tip = default;
            if (part < First)
                return false;
            var kind = (ViewKind)(part - First);
            Place at = _places[part - First];
            tip = new PanelTip { Words = _names[part - First], Key = KeyOf(kind), X = at.X + at.Width / 2, Y = ViewerLook.TipOverBar(_height) };
            return true;
        }

        private static string KeyOf(ViewKind kind)
        {
            switch (kind)
            {
                case ViewKind.FirstPerson:
                    return Settings.FirstPerson.Hint;
                case ViewKind.Ball:
                    return Settings.Ball.Hint;
                case ViewKind.Free:
                    return "";
                default:
                    // It goes from either of these two to the other.
                    return Settings.ThirdPerson.Hint;
            }
        }

        internal override void Press(int part)
        {
            if (part >= First)
                Session.Keys.Show((ViewKind)(part - First));
        }
    }

    /// <summary>What the mouse is on, in words, with the key that does the same. It is over all but the menus.</summary>
    internal sealed class TipBox : ViewerPanel
    {
        private readonly PanelBox _box;
        private readonly KeyCap _key;
        private PanelTip _tip, _shown;
        private float _width;
        private bool _isOn;

        internal TipBox(PanelKit kit, ViewerSession session) : base("Tip", kit, session)
        {
            _box = new PanelBox(kit, "Background", Part, ViewerLook.Radius, ViewerLook.TipText);
            _key = new KeyCap(kit, _box.Part, ViewerLook.KeyText);
        }

        internal override void Lay(float width, float height)
        {
            _width = width;
            Repaint();
        }

        /// <summary>To be called every frame, before it is shown.</summary>
        /// <param name="over">The panel that the mouse is on, or null.</param>
        /// <param name="part">What of it.</param>
        internal void Set(ViewerPanel over, int part)
        {
            bool isOn = over != null && part > Itself && over.HasTip(part, out _tip);
            if (isOn != _isOn)
                Repaint();
            _isOn = isOn;
        }

        private protected override void Update()
        {
            bool isOther = _isOn && (!ReferenceEquals(_tip.Words, _shown.Words) || !ReferenceEquals(_tip.Key, _shown.Key) || _tip.X != _shown.X || _tip.Y != _shown.Y);
            if (!isOther && !IsStale)
                return;
            _shown = _tip;
            _box.IsOn = _isOn;
            if (!_isOn)
                return;
            float words = Kit.WidthOf(ViewerLook.TipText, _tip.Words), key = Mathf.Min(Kit.WidthOf(ViewerLook.KeyText, _tip.Key), ViewerLook.MostKey);
            Place at = ViewerLook.Tip(words, key, _tip.X, _tip.IsBeside, _tip.Y, _width);
            _box.Put(at);
            _box.Colour = Palette.GroundOnTop;
            _box.Label.text = _tip.Words;
            _box.Label.color = Palette.Text;
            UiKit.PutText(_box.Label, ViewerLook.TipWords(words));
            _key.Show(_tip.Key, ViewerLook.TipKey(key, at), Palette);
        }
    }

    /// <summary>The mod's own lines, above the bar, the newest at the bottom. The mouse goes through them.</summary>
    internal sealed class SaidLines : ViewerPanel
    {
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
                _boxes.Add(new PanelBox(Kit, "Line", Part, ViewerLook.Radius, ViewerLook.SaidText));
            float below = 0;
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                bool isThere = i < lines.Count;
                _boxes[i].IsOn = isThere;
                if (!isThere)
                    continue;
                float text = Kit.WidthOf(ViewerLook.SaidText, lines[i]), high = ViewerLook.SaidHeightOf(text, _width);
                Place at = ViewerLook.Said(text + ViewerLook.SaidPadding, high, below, _width, _height);
                below += high + ViewerLook.SaidGap;
                _boxes[i].Label.text = lines[i];
                _boxes[i].Put(at);
                UiKit.PutText(_boxes[i].Label, new Place(ViewerLook.SaidPadding / 2 - 1, 0, at.Width - ViewerLook.SaidPadding + 2, at.Height));
                _boxes[i].Colour = Palette.GroundOnTop;
                _boxes[i].Label.color = Palette.Text;
            }
        }

        internal override void Rest() => Notices.AreOnPanels = false;
    }
}
