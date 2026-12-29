using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The bar at the bottom: the time line with a marker for each event, a row of buttons, the time, and which keys hide the
    /// panels and lead back.
    /// </summary>
    internal sealed class TimelineBar : ViewerPanel
    {
        /// <summary>In the order of <see cref="Transport.Speeds"/>.</summary>
        private static readonly string[] SpeedNames = { "0.25x", "0.5x", "0.75x", "1x", "1.5x", "2x", "4x" };
        /// <summary>The same as its menu has them, the fastest on top.</summary>
        private static readonly string[] SpeedRows = Reversed(SpeedNames);
        private const string HidePanels = "Hide panels", Back = "Back";
        private const int Line = 1, FirstButton = 2;
        /// <summary>How far the menu of the speeds is from its button: to the left, and up from its top.</summary>
        private const float MenuLeft = 10, MenuUp = 8, MenuWidth = 142;

        /// <summary>One of the buttons, with what is drawn on it beside its text.</summary>
        private sealed class BarControl
        {
            internal readonly BarButton What;
            internal readonly PanelBox Box;
            /// <summary>What has the colour of the text.</summary>
            internal readonly List<Image> Signs = new List<Image>();
            internal Place At;

            internal BarControl(BarButton what, PanelBox box)
            {
                What = what;
                Box = box;
            }
        }

        /// <summary>What a key does, with the key beside it as it is on a keyboard.</summary>
        private sealed class KeyHint
        {
            internal readonly KeySetting Setting;
            internal KeyChord[] Shown;
            private readonly TextMeshProUGUI _words;
            private readonly KeyCap _key;
            private readonly string _text;

            internal KeyHint(Transform within, KeySetting setting, string words)
            {
                Setting = setting;
                _text = words;
                _words = UiKit.Label("Hint", within, default, ViewerLook.HintText, words);
                _key = new KeyCap(within, ViewerLook.KeyText);
            }

            /// <summary>Puts it where the one before begins, and says where the next has to end.</summary>
            internal float Put(PanelKit kit, float right, float height)
            {
                Shown = Setting.Keys;
                string key = Shown.Length == 0 ? "" : Shown[0].Hint;
                bool isThere = key.Length > 0;
                PanelBox.Switch(_words, isThere);
                _key.IsOn = isThere;
                if (!isThere)
                    return right;
                float next = ViewerLook.Hint(kit.WidthOf(ViewerLook.HintText, _text), kit.WidthOf(ViewerLook.KeyText, key), right, height, out Place words, out Place cap);
                UiKit.Put(_words.rectTransform, words);
                _key.Put(cap, key);
                return next;
            }

            internal void Paint(ListPalette palette)
            {
                _words.color = palette.Dim;
                _key.Paint(palette);
            }
        }

        /// <summary>A key as it is on a keyboard.</summary>
        private sealed class KeyCap
        {
            private readonly Image _box;
            private readonly TextMeshProUGUI _letters;

            internal KeyCap(Transform within, in TextLook look)
            {
                _box = UiKit.Box("Key", within, default, ViewerLook.KeyRadius);
                _letters = UiKit.Label("Text", _box.transform, default, look);
                UiKit.Fill(_letters.rectTransform);
            }

            internal bool IsOn { set => PanelBox.Switch(_box, value); }

            internal void Put(Place at, string key)
            {
                UiKit.Put(_box.rectTransform, at);
                _letters.text = key;
            }

            internal void Paint(ListPalette palette)
            {
                _box.color = palette.Text;
                _letters.color = palette.Side;
            }
        }

        private readonly ViewerMenu _menus;
        private readonly Image _edge, _back, _rail, _done;
        private readonly RectTransform _markersIn;
        private readonly Image[] _knob = new Image[ViewerLook.Knob.Length];
        private readonly List<Image> _markers = new List<Image>();
        /// <summary>The row of buttons from the left.</summary>
        private readonly List<BarButton> _row = new List<BarButton>
        {
            BarButton.Back20, BarButton.Back5, BarButton.Reverse, BarButton.Play, BarButton.On5, BarButton.On20, BarButton.Speed, BarButton.PreviousEvent, BarButton.NextEvent, BarButton.Record,
        };
        private readonly List<BarControl> _buttons = new List<BarControl>();
        private Image _play, _pauseLeft, _pauseRight, _recordInside, _recordDot;
        private KeyCap _recordKey;
        /// <summary>The keys of the clean view, of which the first is on its button.</summary>
        private KeyChord[] _recordKeys;
        private readonly TextMeshProUGUI _now, _length;
        private readonly KeyHint _backKey, _panelsKey;
        private float _width, _height;
        private Place _bar, _edgeAt, _railAt;
        // What is shown, so that nothing is set that didn't change.
        private EventList _events;
        private double _shownTime = -1;
        private int _shownSecond = -1, _shownLength = -1;
        private bool _isReverse, _isPlaying;
        private float _speed;

        /// <summary>The mouse holds the time line, and so the clock.</summary>
        internal bool IsHeld { get; private set; }

        internal TimelineBar(PanelKit kit, ViewerSession session, ViewerMenu menus) : base("Bar", kit, session)
        {
            _menus = menus;
            _edge = UiKit.Box("Edge", Part, default, 0);
            _back = UiKit.Box("Background", Part, default, 0);
            _markersIn = UiKit.Part("Markers", Part, default);
            UiKit.Fill(_markersIn);
            _rail = UiKit.Box("Rail", Part, default, ViewerLook.RailRadius);
            // While it plays these change in every frame. On a canvas of their own only they are drawn up anew, and not all the panels.
            RectTransform moving = UiKit.Part("Moving", Part, default);
            UiKit.Fill(moving);
            moving.gameObject.AddComponent<Canvas>();
            _done = UiKit.Box("Done", moving, default, ViewerLook.RailRadius);
            for (int i = 0; i < _knob.Length; i++)
                _knob[i] = kit.Shape("Knob", moving, default, Symbol.Dot);
            foreach (BarButton one in _row)
                _buttons.Add(Make(one));
            _length = UiKit.Label("Length", Part, default, ViewerLook.LengthText);
            _now = UiKit.Label("Time", Part, default, ViewerLook.NowText);
            _backKey = new KeyHint(Part, Settings.Back, Back);
            _panelsKey = new KeyHint(Part, Settings.Panels, HidePanels);
        }

        private static string[] Reversed(string[] names)
        {
            var other = (string[])names.Clone();
            Array.Reverse(other);
            return other;
        }

        private BarControl Make(BarButton one)
        {
            string name = one.ToString();
            BarControl made;
            switch (one)
            {
                case BarButton.Reverse:
                    made = new BarControl(one, new PanelBox(name, Part, ViewerLook.ButtonRadius, ViewerLook.LeftButtonText, "Reverse"));
                    UiKit.Put(made.Box.Label.rectTransform, ViewerLook.ReverseWords);
                    made.Signs.Add(Kit.Shape("Arrow", made.Box.Part, ViewerLook.ReverseArrow, Symbol.Left));
                    return made;
                case BarButton.Play:
                    made = new BarControl(one, new PanelBox(name, Part, ViewerLook.ButtonRadius));
                    made.Signs.Add(_play = Kit.Shape("Play", made.Box.Part, ViewerLook.PlayArrow, Symbol.Right));
                    made.Signs.Add(_pauseLeft = UiKit.Box("Pause", made.Box.Part, ViewerLook.PauseLeft, ViewerLook.PauseRadius));
                    made.Signs.Add(_pauseRight = UiKit.Box("Pause", made.Box.Part, ViewerLook.PauseRight, ViewerLook.PauseRadius));
                    return made;
                case BarButton.Speed:
                    made = new BarControl(one, new PanelBox(name, Part, ViewerLook.ButtonRadius, ViewerLook.LeftButtonText));
                    UiKit.Put(made.Box.Label.rectTransform, ViewerLook.SpeedWords);
                    made.Signs.Add(Kit.Shape("Arrow", made.Box.Part, ViewerLook.SpeedArrow, Symbol.Up));
                    return made;
                case BarButton.Record:
                    made = new BarControl(one, new PanelBox(name, Part, ViewerLook.ButtonRadius));
                    made.Signs.Add(Kit.Shape("Ring", made.Box.Part, ViewerLook.RecordRing, Symbol.Dot));
                    _recordInside = Kit.Shape("Inside", made.Box.Part, ViewerLook.RecordInside, Symbol.Dot);
                    _recordDot = Kit.Shape("Dot", made.Box.Part, ViewerLook.RecordDot, Symbol.Dot);
                    _recordKey = new KeyCap(made.Box.Part, ViewerLook.RecordKeyText);
                    return made;
                default:
                    return new BarControl(one, new PanelBox(name, Part, ViewerLook.ButtonRadius, ViewerLook.ButtonText, WordsOf(one)));
            }
        }

        private static string WordsOf(BarButton one)
        {
            switch (one)
            {
                case BarButton.Back20:
                    return "-20 s";
                case BarButton.Back5:
                    return "-5 s";
                case BarButton.On5:
                    return "+5 s";
                case BarButton.On20:
                    return "+20 s";
                case BarButton.PreviousEvent:
                    return "Previous event";
                default:
                    return "Next event";
            }
        }

        internal override void Lay(float width, float height)
        {
            _width = width;
            _height = height;
            UiKit.Put(_edge.rectTransform, _edgeAt = ViewerLook.BarLine(width, height));
            UiKit.Put(_back.rectTransform, _bar = ViewerLook.Bar(width, height));
            UiKit.Put(_rail.rectTransform, _railAt = ViewerLook.Rail(width, height));
            for (int i = 0; i < _buttons.Count; i++)
                _buttons[i].Box.Put(_buttons[i].At = ViewerLook.BarButtonAt(_row, i, height));
            UiKit.Put(_length.rectTransform, ViewerLook.Length(width, height));
            _shownTime = _shownLength = -1;
            _events = null;
            PutHints();
            PutRecord();
            Repaint();
        }

        /// <summary>The recording button is as wide as the name of its key makes it.</summary>
        private void PutRecord()
        {
            _recordKeys = Settings.CleanView.Keys;
            string key = _recordKeys.Length == 0 ? "" : _recordKeys[0].Hint;
            float text = Kit.WidthOf(ViewerLook.RecordKeyText, key);
            _recordKey.IsOn = text > 0;
            if (text > 0)
                _recordKey.Put(ViewerLook.RecordKey(text), key);
            BarControl button = _buttons[_row.IndexOf(BarButton.Record)];
            button.Box.Put(button.At = new Place(button.At.X, button.At.Y, ViewerLook.RecordWidth(text), button.At.Height));
        }

        private void PutHints()
        {
            float next = _backKey.Put(Kit, ViewerLook.HintsRight(_width), _height);
            _panelsKey.Put(Kit, next, _height);
        }

        private protected override void Update()
        {
            Transport clock = Session.Clock;
            if (_backKey.Shown != Settings.Back.Keys || _panelsKey.Shown != Settings.Panels.Keys)
                PutHints();
            if (_recordKeys != Settings.CleanView.Keys)
                PutRecord();
            if (!ReferenceEquals(_events, Session.Events))
                PutMarkers();
            // The clock can have been moved since this frame's time was taken.
            if (clock.Time != _shownTime)
                ShowTime(clock);
            if (clock.Reverse != _isReverse || clock.Playing != _isPlaying || clock.Speed != _speed)
                Repaint();
            _isReverse = clock.Reverse;
            _isPlaying = clock.Playing;
            _speed = clock.Speed;
            if (IsStale)
                Paint();
        }

        private void ShowTime(Transport clock)
        {
            _shownTime = clock.Time;
            float x = TimelineLayout.XOf((int)clock.Time, _railAt.Width, clock.Length);
            // A little of it is there from the start, as round as its ends are.
            UiKit.Put(_done.rectTransform, new Place(_railAt.X, _railAt.Y, Mathf.Max(x, _railAt.Height), _railAt.Height));
            for (int i = 0; i < _knob.Length; i++)
                PanelKit.PutShape(_knob[i], ViewerLook.KnobAt(x, ViewerLook.Knob[i], _railAt));
            int second = (int)clock.Time / Ticks.PerSecond;
            if (second != _shownSecond)
            {
                _shownSecond = second;
                _now.text = TimelineLayout.Clock((int)clock.Time);
            }
            if (clock.Length == _shownLength)
                return;
            _shownLength = clock.Length;
            _length.text = "/ " + TimelineLayout.Clock(clock.Length);
            UiKit.Put(_now.rectTransform, ViewerLook.Now(Kit.WidthOf(ViewerLook.LengthText, _length.text), _width, _height));
        }

        /// <summary>One for each event but the texts over heads, which say the same once more.</summary>
        private void PutMarkers()
        {
            _events = Session.Events;
            var shown = new List<MatchEvent>();
            foreach (MatchEvent e in _events.All)
                if (e.Kind != EventKind.Popup)
                    shown.Add(e);
            float[] places = TimelineLayout.Markers(shown, _railAt.Width, Session.Clock.Length, ViewerLook.MarkerGap);
            _markerColours.Clear();
            for (int i = 0; i < places.Length; i++)
            {
                EventColour colour = EventColours.Of(shown[i]);
                // Those that share a marker have the colour of a finish, or else of a hit.
                if (i > 0 && places[i] == places[i - 1])
                {
                    EventColour last = _markerColours[_markerColours.Count - 1];
                    if (colour == EventColour.Finish || last == EventColour.Other)
                        _markerColours[_markerColours.Count - 1] = colour;
                    continue;
                }
                if (_markers.Count == _markerColours.Count)
                    _markers.Add(UiKit.Box("Marker", _markersIn, default, ViewerLook.MarkerRadius));
                UiKit.Put(_markers[_markerColours.Count].rectTransform, ViewerLook.Marker(places[i], _railAt));
                _markerColours.Add(colour);
            }
            Repaint();
        }

        private readonly List<EventColour> _markerColours = new List<EventColour>();

        private void Paint()
        {
            _edge.color = Palette.Upright;
            _back.color = Palette.Side;
            _rail.color = Palette.Rail;
            _done.color = Palette.Selected;
            _knob[0].color = _knob[2].color = Palette.Text;
            _knob[1].color = Palette.Side;
            for (int i = 0; i < _markers.Count; i++)
            {
                PanelBox.Switch(_markers[i], i < _markerColours.Count);
                if (i < _markerColours.Count)
                    _markers[i].color = Palette.Of(_markerColours[i]);
            }
            foreach (BarControl one in _buttons)
            {
                Touch touch = TouchOf(FirstButton + (int)one.What);
                Color text = one.Box.Paint(Palette, KindOf(one.What), touch);
                foreach (Image sign in one.Signs)
                    sign.color = text;
                if (one.What == BarButton.Play)
                {
                    PanelBox.Switch(_play, !_isPlaying);
                    PanelBox.Switch(_pauseLeft, _isPlaying);
                    PanelBox.Switch(_pauseRight, _isPlaying);
                }
                else if (one.What == BarButton.Speed)
                    one.Box.Label.text = SpeedNames[SpeedNow];
                else if (one.What == BarButton.Record)
                {
                    _recordInside.color = Palette.Touched(Palette.Button, touch);
                    _recordDot.color = Palette.Record;
                    _recordKey.Paint(Palette);
                }
            }
            _length.color = Palette.Dim;
            _now.color = Palette.Text;
            _backKey.Paint(Palette);
            _panelsKey.Paint(Palette);
        }

        private int SpeedNow => Array.IndexOf(Transport.Speeds, Session.Clock.Speed);

        private ButtonKind KindOf(BarButton one)
        {
            if (one == BarButton.Play)
                return ButtonKind.Main;
            bool isOn = one == BarButton.Reverse && _isReverse || one == BarButton.Speed && _menus.IsOf(this, FirstButton + (int)BarButton.Speed);
            return isOn ? ButtonKind.On : ButtonKind.Plain;
        }

        internal override int At(Vector2 at)
        {
            if (!_bar.Contains(at) && !_edgeAt.Contains(at))
                return Nothing;
            if (ViewerLook.Scrub(_width, _height).Contains(at))
                return Line;
            foreach (BarControl one in _buttons)
                if (one.At.Contains(at))
                    return FirstButton + (int)one.What;
            return Itself;
        }

        internal override void Press(int part)
        {
            if (part == Line)
                IsHeld = true;
            else if (part >= FirstButton)
                Press((BarButton)(part - FirstButton));
        }

        private void Press(BarButton one)
        {
            Transport clock = Session.Clock;
            switch (one)
            {
                case BarButton.Back20:
                    clock.Skip(-ViewerKeys.LongSkip);
                    break;
                case BarButton.Back5:
                    clock.Skip(-ViewerKeys.ShortSkip);
                    break;
                case BarButton.Reverse:
                    clock.ToggleReverse();
                    break;
                case BarButton.Play:
                    clock.TogglePlay();
                    break;
                case BarButton.On5:
                    clock.Skip(ViewerKeys.ShortSkip);
                    break;
                case BarButton.On20:
                    clock.Skip(ViewerKeys.LongSkip);
                    break;
                case BarButton.Speed:
                    OpenSpeeds();
                    break;
                case BarButton.PreviousEvent:
                case BarButton.NextEvent:
                    Session.GoToEvent(one == BarButton.PreviousEvent);
                    break;
                case BarButton.Record:
                    Session.ToggleClean();
                    break;
            }
        }

        private void OpenSpeeds()
        {
            Place button = _buttons[_row.IndexOf(BarButton.Speed)].At;
            int last = SpeedRows.Length - 1, chosen = last - SpeedNow;
            _menus.Open(this, FirstButton + (int)BarButton.Speed, MenuRows.Above(SpeedRows.Length, chosen, button.X - MenuLeft, button.Y - MenuUp, MenuWidth), SpeedRows, chosen, true, row => Session.Clock.Speed = Transport.Speeds[last - row]);
        }

        /// <summary>The mouse is held down since it was pressed on the time line, wherever it is by now.</summary>
        internal void Drag(Vector2 at)
        {
            Session.ClockHeld = true;
            Session.Clock.Seek(TimelineLayout.TimeAt(at.x - _railAt.X, _railAt.Width, Session.Clock.Length));
        }

        /// <summary>The clock goes on by itself again.</summary>
        internal void LetGo()
        {
            if (IsHeld)
                Session.ClockHeld = false;
            IsHeld = false;
        }

        internal override void Rest() => LetGo();
    }
}
