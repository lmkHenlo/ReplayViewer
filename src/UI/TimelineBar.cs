using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The bar at the bottom: the time line with the marks of the events, and under it a row with all buttons but the views, and
    /// the time.
    /// </summary>
    internal sealed class TimelineBar : ViewerPanel
    {
        private const int Line = 1, FirstButton = 2;

        /// <summary>One of the buttons at the left. All that is drawn on it is in a box that is only seen under the mouse.</summary>
        private sealed class LeftOne
        {
            internal readonly BarButton What;
            internal readonly PanelBox Box;
            /// <summary>What has the colour of texts.</summary>
            internal readonly List<Graphic> Signs = new List<Graphic>();
            internal Place At;

            internal LeftOne(BarButton what, PanelBox box)
            {
                What = what;
                Box = box;
            }
        }

        /// <summary>One at the right: a word, or the symbol for recording, with its key.</summary>
        private sealed class RightOne
        {
            internal readonly BarButton What;
            internal readonly KeySetting Setting;
            internal readonly PanelBox Box;
            internal readonly KeyCap Cap;
            internal readonly Image Divider;
            /// <summary>Null for the symbol.</summary>
            internal readonly string Words;
            internal readonly TextMeshProUGUI Label;
            /// <summary>What the key was when it was laid out.</summary>
            internal string Key;
            internal ViewerLook.RightButton At;
            /// <summary>What marks it while its window is open. Null for one without a window.</summary>
            internal readonly PanelBox Open;
            internal readonly Image OpenLine;

            internal RightOne(PanelKit kit, Transform within, BarButton what, KeySetting setting, string words, bool opens = false)
            {
                What = what;
                Setting = setting;
                Words = words;
                Box = new PanelBox(kit, what.ToString(), within, ViewerLook.SmallRadius);
                if (opens)
                {
                    Open = new PanelBox(kit, "Open", Box.Part, ViewerLook.SmallRadius);
                    OpenLine = kit.Box("Line", Box.Part, default);
                }
                Cap = new KeyCap(kit, Box.Part, ViewerLook.KeyText);
                Divider = kit.Box("Divider", within, default);
                if (words != null)
                    Label = UiKit.Label("Text", Box.Part, default, ViewerLook.RightText, words);
            }
        }

        /// <summary>The names of two keys together, put together only when one of them is another.</summary>
        private sealed class TwoKeys
        {
            private readonly KeySetting _first, _second;
            private readonly string _between;
            private string _one, _other, _both;

            internal TwoKeys(KeySetting first, string between, KeySetting second)
            {
                _first = first;
                _between = between;
                _second = second;
            }

            /// <summary>Empty when one of them has no key.</summary>
            internal string Hint
            {
                get
                {
                    if (ReferenceEquals(_first.Hint, _one) && ReferenceEquals(_second.Hint, _other))
                        return _both;
                    _one = _first.Hint;
                    _other = _second.Hint;
                    return _both = _one.Length == 0 || _other.Length == 0 ? "" : _one + _between + _other;
                }
            }
        }

        private readonly TwoKeys _farBack = new TwoKeys(Settings.SkipFurther, "+", Settings.SkipBack), _farOn = new TwoKeys(Settings.SkipFurther, "+", Settings.SkipForward), _speeds = new TwoKeys(Settings.Faster, " / ", Settings.Slower);
        private readonly ViewerMenu _menus;
        private readonly EventLines _list;
        private readonly Image _edge, _back, _rail, _done;
        private readonly RawImage _marks;
        private readonly Image[] _knob = new Image[ViewerLook.Knob.Length], _dividers = new Image[3], _record = new Image[3];
        private readonly Image _speaker, _waves, _mutedCross;
        private readonly LeftOne[] _left = new LeftOne[ViewerLook.LeftButtons];
        private readonly RightOne[] _right;
        private PanelBox _reverseBox, _playBox;
        private Image _reverseOff, _reverseOn, _play, _pauseLeft, _pauseRight, _speedArrow, _previousLine, _nextLine;
        private TextMeshProUGUI _speedText, _backFarText, _onFarText;
        private readonly TimeTexts _time;
        private float _width, _height;
        private Place _bar, _railAt;
        // What is shown, so that nothing is set that didn't change.
        private EventList _events;
        private int _filtered;
        private ViewerPalette _marksPalette;
        private double _shownTime = -1;
        private int _shownLength;
        private bool _isReverse, _isPlaying, _hasOptions, _isMuted, _hasSounds;
        private float _speed;
        private float[] _allSpeeds;
        /// <summary>In that order, and as the menu has them, the fastest on top.</summary>
        private string[] _speedNames, _speedRows;
        /// <summary>How many seconds the long skip goes, and what is said of its buttons.</summary>
        private int _far;
        private string _backFar, _onFar;

        private bool _isHeld;

        /// <summary>The mouse holds the time line, and so the clock.</summary>
        internal override bool IsHeld => _isHeld;

        /// <param name="list">Its filters say which events have the larger marks.</param>
        internal TimelineBar(PanelKit kit, ViewerSession session, ViewerMenu menus, EventLines list) : base("Bar", kit, session)
        {
            _menus = menus;
            _list = list;
            _back = kit.Box("Background", Part, default);
            _edge = kit.Box("Edge", Part, default);
            _marks = UiKit.Part("Marks", Part, default).gameObject.AddComponent<RawImage>();
            _marks.raycastTarget = false;
            _rail = kit.Box("Rail", Part, default, ViewerLook.SmallRadius);
            // While it plays these change in every frame. On a canvas of their own only they are drawn up anew, and not all the panels.
            RectTransform moving = UiKit.Part("Moving", Part, default);
            UiKit.Fill(moving);
            moving.gameObject.AddComponent<Canvas>();
            _done = kit.Box("Done", moving, default, ViewerLook.SmallRadius);
            for (int i = 0; i < _knob.Length; i++)
                _knob[i] = kit.Shape("Knob", moving, default, Symbol.Dot);
            for (int i = 0; i < _left.Length; i++)
                Fill(_left[i] = new LeftOne((BarButton)i, new PanelBox(kit, ((BarButton)i).ToString(), Part, ViewerLook.SmallRadius)));
            for (int i = 0; i < _dividers.Length; i++)
                _dividers[i] = kit.Box("Divider", Part, default);
            _time = new TimeTexts(kit, Part, ViewerLook.NowText, ViewerLook.LengthText);
            _right = new[]
            {
                new RightOne(kit, Part, BarButton.Options, Settings.Options, "Options", opens: true), new RightOne(kit, Part, BarButton.Mute, Settings.Mute, null),
                new RightOne(kit, Part, BarButton.Record, Settings.CleanView, null), new RightOne(kit, Part, BarButton.Hide, Settings.Panels, "Hide"), new RightOne(kit, Part, BarButton.Back, Settings.Back, "Back"),
            };
            RectTransform mute = RightOf(BarButton.Mute).Box.Part;
            (_speaker, _waves, _mutedCross) = (kit.Shape("Speaker", mute, default, Symbol.Speaker), kit.Shape("Waves", mute, default, Symbol.SpeakerWaves), kit.Shape("Cross", mute, default, Symbol.Cross));
            for (int i = 0; i < _record.Length; i++)
                _record[i] = kit.Shape("Disc", RightOf(BarButton.Record).Box.Part, default, Symbol.Dot);
        }

        private RightOne RightOf(BarButton what) => _right[(int)what - _left.Length];

        private void NameSpeeds(float[] speeds)
        {
            _allSpeeds = speeds;
            _speedNames = Array.ConvertAll(speeds, one => one.ToString("0.##", CultureInfo.InvariantCulture) + "x");
            _speedRows = (string[])_speedNames.Clone();
            Array.Reverse(_speedRows);
            // It has the others.
            if (_menus.IsOf(this))
                _menus.Close();
            Repaint();
        }

        private void NameFar(int seconds)
        {
            _far = seconds;
            _backFarText.text = _onFarText.text = seconds.ToString(CultureInfo.InvariantCulture);
            _backFar = $"Back {seconds} seconds";
            _onFar = $"Ahead {seconds} seconds";
        }

        /// <summary>Makes what is on one of the buttons at the left.</summary>
        private void Fill(LeftOne one)
        {
            Transform within = one.Box.Part;
            switch (one.What)
            {
                case BarButton.BackFar:
                case BarButton.Back5:
                case BarButton.On5:
                case BarButton.OnFar:
                    bool isBack = one.What == BarButton.BackFar || one.What == BarButton.Back5, isFar = one.What == BarButton.BackFar || one.What == BarButton.OnFar;
                    TextMeshProUGUI seconds = isBack ? UiKit.Label("Text", within, ViewerLook.SkipWords(one.What), ViewerLook.SkipBackText, "5") : UiKit.Label("Text", within, ViewerLook.SkipWords(one.What), ViewerLook.SkipOnText, "5");
                    if (isFar && isBack)
                        _backFarText = seconds;
                    else if (isFar)
                        _onFarText = seconds;
                    one.Signs.Add(seconds);
                    for (int i = 0; i < (isFar ? 2 : 1); i++)
                        one.Signs.Add(Kit.Shape("Arrow", within, ViewerLook.SkipArrow(one.What, i), isBack ? Symbol.ChevronLeft : Symbol.ChevronRight));
                    break;
                case BarButton.Reverse:
                    _reverseBox = new PanelBox(Kit, "On", within, ViewerLook.SmallRadius);
                    _reverseBox.Put(ViewerLook.ReverseBox);
                    _reverseOff = Kit.Shape("Arrow", within, ViewerLook.ReverseOff, Symbol.HollowLeft);
                    _reverseOn = Kit.Shape("Arrow", within, ViewerLook.ReverseOn, Symbol.Left);
                    one.Signs.Add(_reverseOff);
                    break;
                case BarButton.Play:
                    _playBox = new PanelBox(Kit, "Box", within, ViewerLook.SmallRadius);
                    _playBox.Put(ViewerLook.PlayBox);
                    _play = Kit.Shape("Play", within, ViewerLook.PlayArrow, Symbol.Right);
                    _pauseLeft = Kit.Box("Pause", within, ViewerLook.PauseLeft, 1);
                    _pauseRight = Kit.Box("Pause", within, ViewerLook.PauseRight, 1);
                    break;
                case BarButton.Speed:
                    _speedText = UiKit.Label("Text", within, ViewerLook.SpeedWords, ViewerLook.SpeedText);
                    _speedArrow = Kit.Shape("Arrow", within, ViewerLook.SpeedArrow, Symbol.Up);
                    break;
                case BarButton.PreviousEvent:
                    one.Signs.Add(Kit.Shape("Arrow", within, ViewerLook.PreviousArrow, Symbol.Left));
                    _previousLine = Kit.Box("Event", within, ViewerLook.PreviousLine);
                    break;
                default:
                    one.Signs.Add(Kit.Shape("Arrow", within, ViewerLook.NextArrow, Symbol.Right));
                    _nextLine = Kit.Box("Event", within, ViewerLook.NextLine);
                    break;
            }
        }

        internal override Place Covered => _bar;

        internal override void Lay(float width, float height)
        {
            _width = width;
            _height = height;
            UiKit.Put(_edge.rectTransform, ViewerLook.BarEdge(width, height));
            UiKit.Put(_back.rectTransform, _bar = ViewerLook.Bar(width, height));
            UiKit.Put(_rail.rectTransform, _railAt = ViewerLook.Rail(width, height));
            foreach (LeftOne one in _left)
            {
                one.At = ViewerLook.LeftButton(one.What, height);
                one.Box.Put(one.At);
            }
            Place[] dividers = ViewerLook.LeftDividers(height);
            for (int i = 0; i < _dividers.Length; i++)
                UiKit.Put(_dividers[i].rectTransform, dividers[i]);
            _shownTime = -1;
            _time.Forget();
            _events = null;
            PutRight();
            Repaint();
        }

        /// <summary>The buttons at the right are as wide as the names of their keys make them.</summary>
        private void PutRight()
        {
            var words = new float[_right.Length];
            var keys = new float[_right.Length];
            for (int i = 0; i < _right.Length; i++)
            {
                _right[i].Key = _right[i].Setting.Hint;
                words[i] = Kit.WidthOf(ViewerLook.RightText, _right[i].Words);
                keys[i] = Kit.WidthOf(ViewerLook.KeyText, _right[i].Key);
            }
            ViewerLook.RightButton[] places = ViewerLook.RightButtons(words, keys, _width, _height);
            for (int i = 0; i < _right.Length; i++)
            {
                _right[i].At = places[i];
                _right[i].Box.Put(places[i].All);
                UiKit.Put(_right[i].Divider.rectTransform, places[i].Divider);
                if (_right[i].Label is object)
                    UiKit.PutText(_right[i].Label, places[i].Words);
                if (_right[i].Open == null)
                    continue;
                _right[i].Open.Put(ViewerLook.OpenBox(places[i].All.Width));
                UiKit.Put(_right[i].OpenLine.rectTransform, ViewerLook.OpenLine(places[i].All.Width));
            }
            Place muteAt = RightOf(BarButton.Mute).At.Words;
            PanelKit.PutShape(_speaker, ViewerLook.Speaker(muteAt));
            PanelKit.PutShape(_waves, ViewerLook.Speaker(muteAt));
            PanelKit.PutShape(_mutedCross, ViewerLook.SpeakerCross(muteAt));
            for (int i = 0; i < _record.Length; i++)
                PanelKit.PutShape(_record[i], ViewerLook.RecordDisc(RightOf(BarButton.Record).At.Words, i));
            Repaint();
        }

        private protected override void Update()
        {
            Transport clock = Session.Clock;
            if (!ReferenceEquals(_allSpeeds, clock.Speeds))
                NameSpeeds(clock.Speeds);
            if (_far != ViewerKeys.LongSkip)
                NameFar(ViewerKeys.LongSkip);
            foreach (RightOne one in _right)
                if (!ReferenceEquals(one.Key, one.Setting.Hint))
                {
                    PutRight();
                    break;
                }
            if (!ReferenceEquals(_events, Session.Events) || _filtered != _list.Filtered || !ReferenceEquals(_marksPalette, Palette))
                PutMarks();
            // The clock can have been moved since this frame's time was taken.
            if (clock.Time != _shownTime || clock.Length != _shownLength)
                ShowTime(clock);
            if (clock.Reverse != _isReverse || clock.Playing != _isPlaying || clock.Speed != _speed || Session.Shows.HasOptions != _hasOptions || ViewerSession.IsMuted != _isMuted || Session.HasSounds != _hasSounds)
                Repaint();
            _hasOptions = Session.Shows.HasOptions;
            _isMuted = ViewerSession.IsMuted;
            _hasSounds = Session.HasSounds;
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
            UiKit.Put(_done.rectTransform, new Place(_railAt.X, _railAt.Y, x, _railAt.Height));
            for (int i = 0; i < _knob.Length; i++)
                PanelKit.PutShape(_knob[i], ViewerLook.KnobAt(x, ViewerLook.Knob[i], _railAt));
            _shownLength = clock.Length;
            if (!_time.Show(clock))
                return;
            UiKit.PutText(_time.Now, ViewerLook.Now(_time.NowWidth, _height));
            UiKit.PutText(_time.Length, ViewerLook.Length(_time.NowWidth, _time.LengthWidth, _height));
        }

        /// <summary>One for each event but the texts over heads, which say the same once more.</summary>
        private void PutMarks()
        {
            _events = Session.Events;
            _filtered = _list.Filtered;
            _marksPalette = Palette;
            HoleEvents known = Session.Book[Session.HoleNumber];
            var marks = new List<EventMark>(_events.All.Count);
            foreach (MatchEvent e in _events.All)
                if (e.Kind != EventKind.Popup)
                    marks.Add(new EventMark(e.Time, EventColours.Of(e), _list.Has(e, known)));
            RectInt at = ViewerLook.Marks(_railAt, Kit.Scale);
            Kit.Paint(_marks, at, MarkPixels.Draw(marks, Session.Clock.Length, _railAt, Kit.Scale, at, Palette));
        }

        private void Paint()
        {
            _back.color = Palette.GroundOfMore;
            _edge.color = Palette.Edge;
            _rail.color = Palette.Rail;
            _done.color = _knob[1].color = Palette.Hot;
            _knob[0].color = Palette.Text;
            foreach (Image divider in _dividers)
                divider.color = Palette.Divider;
            foreach (LeftOne one in _left)
            {
                bool isOpen = one.What == BarButton.Speed && _menus.IsOf(this, FirstButton + (int)BarButton.Speed);
                one.Box.Colour = Palette.Touched(isOpen ? Palette.Cell : Color.clear, TouchOf(FirstButton + (int)one.What));
                foreach (Graphic sign in one.Signs)
                    sign.color = Palette.Text;
            }
            _reverseBox.IsOn = _isReverse;
            _reverseBox.Colour = Palette.Hot;
            PanelBox.Switch(_reverseOff, !_isReverse);
            PanelBox.Switch(_reverseOn, _isReverse);
            PanelBox.Switch(_play, !_isPlaying);
            PanelBox.Switch(_pauseLeft, _isPlaying);
            PanelBox.Switch(_pauseRight, _isPlaying);
            _reverseOn.color = _play.color = _pauseLeft.color = _pauseRight.color = Palette.OnHot;
            _playBox.Colour = Palette.Touched(Palette.Hot, TouchOf(FirstButton + (int)BarButton.Play));
            _speedText.text = _speedNames[SpeedNow];
            _speedText.color = _speed == 1 ? Palette.Text : Palette.Hot;
            _speedArrow.color = Palette.Dim;
            _previousLine.color = _nextLine.color = Palette.Hit;
            _time.Now.color = Palette.Text;
            _time.Length.color = Palette.Dim;
            foreach (RightOne one in _right)
            {
                one.Box.Colour = Palette.Touched(Color.clear, TouchOf(FirstButton + (int)one.What));
                one.Cap.Show(one.Key, one.At.Key, Palette);
                one.Divider.color = Palette.Divider;
                bool isOpen = one.Open != null && _hasOptions;
                if (one.Label is object)
                    one.Label.color = isOpen ? Palette.Hot : Palette.Text;
                if (one.Open == null)
                    continue;
                one.Open.IsOn = isOpen;
                one.Open.Colour = Palette.Cell;
                PanelBox.Switch(one.OpenLine, isOpen);
                one.OpenLine.color = Palette.Hot;
            }
            bool isMuted = Session.HasSounds && _isMuted;
            _speaker.color = Session.HasSounds ? Palette.Text : Palette.FaintText;
            _waves.color = Palette.Text;
            _mutedCross.color = Palette.Record;
            PanelBox.Switch(_waves, Session.HasSounds && !isMuted);
            PanelBox.Switch(_mutedCross, isMuted);
            _record[0].color = Palette.Text;
            _record[1].color = Palette.OnHot;
            _record[2].color = Palette.Record;
        }

        private int SpeedNow => Array.IndexOf(_allSpeeds, Session.Clock.Speed);

        internal override int At(Vector2 at)
        {
            if (!_bar.Contains(at))
                return Nothing;
            if (ViewerLook.Scrub(_width, _height).Contains(at))
                return Line;
            foreach (LeftOne one in _left)
                if (one.At.Contains(at))
                    return FirstButton + (int)one.What;
            foreach (RightOne one in _right)
                if (one.At.All.Contains(at))
                    return FirstButton + (int)one.What;
            return Itself;
        }

        internal override bool HasTip(int part, out PanelTip tip)
        {
            tip = default;
            if (part < FirstButton)
                return false;
            var what = (BarButton)(part - FirstButton);
            Place at = (int)what < _left.Length ? _left[(int)what].At : RightOf(what).At.All;
            tip = new PanelTip { Words = WordsOf(what), Key = KeyOf(what), X = at.X + at.Width / 2, Y = ViewerLook.TipOverBar(_height) };
            return true;
        }

        private string WordsOf(BarButton one)
        {
            switch (one)
            {
                case BarButton.BackFar:
                    return _backFar;
                case BarButton.Back5:
                    return "Back 5 seconds";
                case BarButton.Reverse:
                    return _isReverse ? "Play forward" : "Play in reverse";
                case BarButton.Play:
                    return _isPlaying ? "Pause" : "Play";
                case BarButton.On5:
                    return "Ahead 5 seconds";
                case BarButton.OnFar:
                    return _onFar;
                case BarButton.Speed:
                    return "Speed";
                case BarButton.PreviousEvent:
                    return "Previous event";
                case BarButton.NextEvent:
                    return "Next event";
                case BarButton.Options:
                    return _hasOptions ? "Close the options" : "Open the options";
                case BarButton.Mute:
                    return !Session.HasSounds ? "No sound was saved" : _isMuted ? "Unmute" : "Mute";
                case BarButton.Record:
                    return "Clean view for recording";
                case BarButton.Hide:
                    return "Hide the panels";
                default:
                    return "Back to the list of replays";
            }
        }

        private string KeyOf(BarButton one)
        {
            switch (one)
            {
                case BarButton.BackFar:
                    return _farBack.Hint;
                case BarButton.OnFar:
                    return _farOn.Hint;
                case BarButton.Speed:
                    return _speeds.Hint;
                case BarButton.Back5:
                    return Settings.SkipBack.Hint;
                case BarButton.Reverse:
                    return Settings.Reverse.Hint;
                case BarButton.Play:
                    return Settings.PlayPause.Hint;
                case BarButton.On5:
                    return Settings.SkipForward.Hint;
                case BarButton.PreviousEvent:
                    return Settings.PreviousEvent.Hint;
                case BarButton.NextEvent:
                    return Settings.NextEvent.Hint;
                case BarButton.Options:
                    return Settings.Options.Hint;
                case BarButton.Mute:
                    return Settings.Mute.Hint;
                case BarButton.Record:
                    return Settings.CleanView.Hint;
                case BarButton.Hide:
                    return Settings.Panels.Hint;
                default:
                    return Settings.Back.Hint;
            }
        }

        internal override void Press(int part)
        {
            if (part == Line)
                _isHeld = true;
            else if (part >= FirstButton)
                Press((BarButton)(part - FirstButton));
        }

        private void Press(BarButton one)
        {
            Transport clock = Session.Clock;
            switch (one)
            {
                case BarButton.BackFar:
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
                case BarButton.OnFar:
                    clock.Skip(ViewerKeys.LongSkip);
                    break;
                case BarButton.Speed:
                    OpenSpeeds();
                    break;
                case BarButton.PreviousEvent:
                case BarButton.NextEvent:
                    Session.GoToEvent(one == BarButton.PreviousEvent);
                    break;
                case BarButton.Options:
                    Session.ToggleOptions();
                    break;
                case BarButton.Mute:
                    Session.ToggleMute();
                    break;
                case BarButton.Record:
                    Session.ToggleClean();
                    break;
                case BarButton.Hide:
                    Session.Keys.HidePanels();
                    break;
                case BarButton.Back:
                    Session.StepBack();
                    break;
            }
        }

        private void OpenSpeeds()
        {
            float[] speeds = _allSpeeds;
            int last = speeds.Length - 1, chosen = last - SpeedNow;
            _menus.Open(this, FirstButton + (int)BarButton.Speed, ViewerLook.Speeds(speeds.Length, chosen, _height), _speedRows, chosen, true, row => Session.Clock.Speed = speeds[last - row]);
        }

        /// <summary>The mouse is held down since it was pressed on the time line, wherever it is by now.</summary>
        internal override void Drag(Vector2 at)
        {
            Session.ClockHeld = true;
            Session.Clock.Seek(TimelineLayout.TimeAt(at.x - _railAt.X, _railAt.Width, Session.Clock.Length));
        }

        /// <summary>The clock goes on by itself again.</summary>
        internal override void LetGo()
        {
            if (_isHeld)
                Session.ClockHeld = false;
            _isHeld = false;
        }

        internal override void Rest() => LetGo();
    }
}
