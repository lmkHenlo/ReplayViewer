using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// Plain buttons and a time line at the bottom of the screen, for as long as the viewer has no panels. They are only
    /// drawn with OnGUI: the mouse is read from the input system, as the game may not pass it on to OnGUI. The keys for going
    /// from event to event are read here, too.
    /// </summary>
    internal sealed class SimpleControls : MonoBehaviour
    {
        private static readonly float[] Speeds = { .25f, .5f, 1, 2, 4 };
        private static readonly string[] SpeedNames = { "0.25x", "0.5x", "1x", "2x", "4x" };
        private const int Before = 0, Start = 1, Direction = 2, Play = 3, FirstSpeed = 4;
        private static readonly int After = FirstSpeed + Speeds.Length, Buttons = After + 1;

        /// <summary>Lines of text that fit on the screen's height, and how many times a line's height the panel is wide.</summary>
        private const float LinesOnScreen = 45, Wide = 7.5f, Narrow = 3.4f, Gap = .5f;
        private static readonly float LinesAcross = 5 * Wide + Speeds.Length * Narrow + (Buttons + 1) * Gap;
        private static readonly Color Back = new Color(0, 0, 0, .8f), Idle = new Color(.25f, .25f, .25f, .9f), Chosen = new Color(.1f, .45f, .8f, .95f), Rail = new Color(1, 1, 1, .35f);

        private readonly Rect[] _buttons = new Rect[Buttons];
        private Rect _panel, _words, _rail;
        private int _size;
        private GUIStyle _button, _text;
        private GuardedStep _step, _draw;
        private bool _held;

        // What the text was made from, so that it is made anew only when it changes.
        private HoleTimeline _hole;
        private string _name, _length, _shown;
        private int _tenths;

        private static ViewerSession Session => ViewerSession.Current;

        private void Awake()
        {
            useGUILayout = false;
            _step = new GuardedStep("the controls", Read, LetGo);
            _draw = new GuardedStep("drawing the controls", Draw, LetGo);
        }

        private void OnDestroy() => LetGo();

        private void Update()
        {
            if (Session is object && Session.IsShowing && !_draw.Off)
                _step.Run();
            else
                LetGo();
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && Session is object && Session.IsShowing && !_step.Off)
                _draw.Run();
        }

        /// <summary>The clock goes on by itself again.</summary>
        private void LetGo()
        {
            _held = false;
            Notices.Below = 0;
            if (Session is object)
                Session.ClockHeld = false;
        }

        private void Read()
        {
            int before = Pressed(Settings.PreviousEvent), after = Pressed(Settings.NextEvent);
            if ((before > 0 || after > 0) && !IsTyping())
                Session.GoToEvent(before >= after);
            ReadMouse();
        }

        /// <summary>
        /// How much of a setting's keys was pressed in this frame: 0 for nothing, 1 for a plain key, and 2 for one with its
        /// modifier, which goes before another setting that has the same key without it.
        /// </summary>
        private static int Pressed(KeySetting setting)
        {
            int most = 0;
            Keyboard keys = Keyboard.current;
            if (keys == null)
                return most;
            foreach (KeyChord key in setting.Keys)
                if (key.Main != Key.None && keys[key.Main].wasPressedThisFrame && (key.Modifier == Key.None || keys[key.Modifier].isPressed))
                    most = Math.Max(most, key.Modifier == Key.None ? 1 : 2);
            return most;
        }

        /// <summary>The keys go to a text field, of the game's or of another mod's.</summary>
        private static bool IsTyping()
        {
            if (GUIUtility.keyboardControl != 0)
                return true;
            GameObject chosen = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            return chosen != null && (chosen.TryGetComponent(out TMP_InputField field) && field.isFocused || chosen.TryGetComponent(out InputField old) && old.isFocused);
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                LetGo();
                return;
            }
            Vector2 at = mouse.position.ReadValue();
            // The mouse counts up from the bottom, OnGUI down from the top.
            Step(new Vector2(at.x, Screen.height - at.y), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed);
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
            else
                clock.Speed = Speeds[button - FirstSpeed];
        }

        /// <summary>Where everything is, for the size the screen has now.</summary>
        private void Lay()
        {
            _size = (int)Mathf.Min(Screen.height / LinesOnScreen, Screen.width / (LinesAcross + 2));
            float gap = _size * Gap, height = _size * 1.6f, width = _size * LinesAcross, all = 2 * height + _size + 4 * gap;
            _panel = new Rect((Screen.width - width) / 2, Screen.height - 2 * gap - all, width, all);
            float x = _panel.x + gap;
            for (int i = 0; i < Buttons; i++)
            {
                float own = _size * (i >= FirstSpeed && i < After ? Narrow : Wide);
                _buttons[i] = new Rect(x, _panel.y + gap, own, height);
                x += own + gap;
            }
            _words = new Rect(_panel.x + gap, _panel.y + height + 2 * gap, width - 2 * gap, height);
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
            for (int i = 0; i < Speeds.Length; i++)
                Button(FirstSpeed + i, SpeedNames[i], clock.Speed == Speeds[i]);
            Button(After, "Next hole", false);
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

        private void Button(int i, string words, bool chosen)
        {
            Fill(_buttons[i], chosen ? Chosen : Idle);
            GUI.Label(_buttons[i], words, _button);
        }

        private static void Fill(Rect place, Color colour) => GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, colour, 0, 0);
    }
}
