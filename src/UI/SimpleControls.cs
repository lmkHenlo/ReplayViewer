using UnityEngine;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>
    /// Plain buttons and a time line at the bottom of the screen, for as long as the viewer has no panels. They are only
    /// drawn with OnGUI: the mouse is read from the input system, as the game may not pass it on to OnGUI.
    /// </summary>
    internal sealed class SimpleControls : MonoBehaviour
    {
        private static readonly string[] SpeedNames = { "0.25x", "0.5x", "0.75x", "1x", "1.5x", "2x", "4x" };
        /// <summary>In the order of <see cref="ViewKind"/>.</summary>
        private static readonly string[] ViewNames = { "Their view", "Third person", "Ball", "Free camera" };
        private const int Before = 0, Start = 1, Direction = 2, Play = 3, FirstSpeed = 4;
        private static readonly int After = FirstSpeed + SpeedNames.Length, FirstView = After + 1, Buttons = FirstView + ViewNames.Length;

        /// <summary>Lines of text that fit on the screen's height, and how many times a line's height the panel is wide.</summary>
        private const float LinesOnScreen = 45, Wide = 7.5f, Narrow = 3.4f, Gap = .5f;
        private static readonly float LinesAcross = 5 * Wide + SpeedNames.Length * Narrow + (FirstView + 1) * Gap;
        private static readonly Color Back = new Color(0, 0, 0, .8f), Idle = new Color(.25f, .25f, .25f, .9f), Chosen = new Color(.1f, .45f, .8f, .95f), Rail = new Color(1, 1, 1, .35f);

        private readonly Rect[] _buttons = new Rect[Buttons];
        private Rect _panel, _words, _view, _rail;
        private int _size;
        private GUIStyle _button, _text;
        private GuardedStep _step, _draw;
        private bool _held;

        // What the text was made from, so that it is made anew only when it changes.
        private HoleTimeline _hole;
        private string _name, _length, _shown;
        private int _tenths;
        private ViewKind _kind;
        private int _watched = -1;
        private string _viewShown;
        private ViewerCamera _viewOf;

        private static ViewerSession Session => ViewerSession.Current;

        /// <summary>Nothing of it is drawn, and the mouse does nothing here.</summary>
        internal bool IsHidden;

        private void Awake()
        {
            useGUILayout = false;
            _step = new GuardedStep("the controls", ReadMouse, LetGo);
            _draw = new GuardedStep("drawing the controls", Draw, LetGo);
        }

        private void OnDestroy() => LetGo();

        private void Update()
        {
            if (Session is object && Session.IsShowing && !_draw.Off && !IsHidden)
                _step.Run();
            else
                LetGo();
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && Session is object && Session.IsShowing && !_step.Off && !IsHidden)
                _draw.Run();
        }

        /// <summary>The clock goes on by itself again.</summary>
        private void LetGo()
        {
            _held = false;
            // Hidden, it would hold on to a hole that has gone.
            _hole = null;
            _viewOf = null;
            Notices.Below = 0;
            if (Session is object)
                Session.ClockHeld = false;
        }

        /// <summary>Whether something is on them, by the place that the mouse says. A click there isn't one on the match.</summary>
        internal bool Covers(Vector2 at)
        {
            if (IsHidden || _step.Off || _draw.Off)
                return false;
            Lay();
            return _held || _panel.Contains(FromTop(at));
        }

        /// <summary>The mouse counts up from the bottom, OnGUI down from the top.</summary>
        private static Vector2 FromTop(Vector2 at) => new Vector2(at.x, Screen.height - at.y);

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                LetGo();
                return;
            }
            Step(FromTop(mouse.position.ReadValue()), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed);
        }

        /// <param name="at">Where the mouse is, from the top left.</param>
        internal void Step(Vector2 at, bool pressed, bool down)
        {
            Lay();
            Notices.Below = Screen.height - _panel.y;
            if (pressed)
            {
                _held = _rail.Contains(at);
                for (int i = 0; i < Buttons; i++)
                    if (_buttons[i].Contains(at))
                        Click(i);
            }
            _held &= down;
            Session.ClockHeld = _held;
            if (_held)
                Session.Clock.Seek(Mathf.InverseLerp(_rail.xMin, _rail.xMax, at.x) * (double)Session.Clock.Length);
        }

        private static void Click(int button)
        {
            Transport clock = Session.Clock;
            if (button == Before || button == After)
                Session.GoToNext(button == Before);
            else if (button == Start)
                clock.Seek(0);
            else if (button == Direction)
                clock.ToggleReverse();
            else if (button == Play)
                clock.TogglePlay();
            else if (button >= FirstView)
                Session.Keys.Show((ViewKind)(button - FirstView));
            else
                clock.Speed = Transport.Speeds[button - FirstSpeed];
        }

        /// <summary>Where everything is, for the size the screen has now.</summary>
        private void Lay()
        {
            _size = (int)Mathf.Min(Screen.height / LinesOnScreen, Screen.width / (LinesAcross + 2));
            float gap = _size * Gap, height = _size * 1.6f, width = _size * LinesAcross, all = 3 * height + _size + 5 * gap;
            _panel = new Rect((Screen.width - width) / 2, Screen.height - 2 * gap - all, width, all);
            float x = _panel.x + gap;
            float y = _panel.y + gap;
            for (int i = 0; i < Buttons; i++)
            {
                if (i == FirstView)
                {
                    x = _panel.x + gap;
                    y += height + gap;
                }
                float own = _size * (i >= FirstSpeed && i < After ? Narrow : Wide);
                _buttons[i] = new Rect(x, y, own, height);
                x += own + gap;
            }
            _view = new Rect(x, y, _panel.xMax - gap - x, height);
            _words = new Rect(_panel.x + gap, y + height + gap, width - 2 * gap, height);
            _rail = new Rect(_words.x, _words.yMax + gap, _words.width, _size);
        }

        private void Draw()
        {
            Lay();
            if (_button == null || _button.fontSize != _size)
            {
                // Names from a file can hold tags, which must stay text.
                _text = new GUIStyle(GUI.skin.label) { fontSize = _size, richText = false, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
                _button = new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
            }
            Transport clock = Session.Clock;
            Fill(_panel, Back);
            Button(Before, "Previous hole", false);
            Button(Start, "Start", false);
            Button(Direction, clock.Reverse ? "Reverse" : "Forward", clock.Reverse);
            Button(Play, clock.Playing ? "Pause" : "Play", false);
            for (int i = 0; i < SpeedNames.Length; i++)
                Button(FirstSpeed + i, SpeedNames[i], clock.Speed == Transport.Speeds[i]);
            Button(After, "Next hole", false);
            for (int i = 0; i < ViewNames.Length; i++)
                Button(FirstView + i, ViewNames[i], Session.View.Choice.Kind == (ViewKind)i);
            GUI.Label(_view, WhoseView(), _text);
            GUI.Label(_words, Words(), _text);

            Fill(_rail, Rail);
            float done = clock.Length == 0 ? 0 : (float)(clock.Time / clock.Length);
            Fill(new Rect(_rail.x, _rail.y, _rail.width * done, _rail.height), Chosen);
        }

        private string Words()
        {
            HoleTimeline hole = Session.Hole;
            if (!ReferenceEquals(hole, _hole))
            {
                _hole = hole;
                _name = $"Hole {hole.Info.Number}  {hole.Info.Name}    ";
                _length = " / " + Ticks.Clock(hole.Length);
                _tenths = -1;
            }
            int tenths = (int)Session.Clock.Time / (Ticks.PerSecond / 10);
            if (tenths == _tenths)
                return _shown;
            _tenths = tenths;
            return _shown = _name + Ticks.Clock((int)Session.Clock.Time) + _length;
        }

        private string WhoseView()
        {
            ViewerCamera view = Session.View;
            if (ReferenceEquals(view, _viewOf) && view.Choice.Kind == _kind && view.Choice.Watched == _watched)
                return _viewShown;
            _viewOf = view;
            _kind = view.Choice.Kind;
            _watched = view.Choice.Watched;
            string name = view.People.All[_watched].Name;
            switch (_kind)
            {
                case ViewKind.Player:
                    return _viewShown = view.Choice.IsOwn ? name + ", as recorded" : name + ", rebuilt view";
                case ViewKind.ThirdPerson:
                    return _viewShown = name + ", third person";
                case ViewKind.Ball:
                    return _viewShown = name + ", ball";
                default:
                    return _viewShown = "Free camera";
            }
        }

        private void Button(int i, string words, bool chosen)
        {
            Fill(_buttons[i], chosen ? Chosen : Idle);
            GUI.Label(_buttons[i], words, _button);
        }

        private static void Fill(Rect place, Color colour) => GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, colour, 0, 0);
    }
}
