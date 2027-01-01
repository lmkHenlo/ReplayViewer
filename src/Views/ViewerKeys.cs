using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// All keys and the mouse while a hole is shown, but for going back and what the panels do with the mouse. While the panels
    /// or the options show, the mouse is a pointer; without them it turns the camera.
    /// </summary>
    internal sealed class ViewerKeys
    {
        /// <summary>In seconds of the replay.</summary>
        internal const int ShortSkip = 5;
        internal static int LongSkip => Settings.LongSkipSeconds.Value;
        /// <summary>How many times as fast the camera flies with one of the two keys held.</summary>
        private const float Faster = 4, Slower = .25f;
        /// <summary>What some systems report for one notch of the wheel, and others report 1.</summary>
        private const float OneNotch = 120;
        /// <summary>Over this it is the first of the two.</summary>
        private const float MostNotches = 20;
        /// <summary>Windows of the game that need the pointer and the keys.</summary>
        private const InputMode Windows = InputMode.DevConsole | InputMode.SteamOverlay | InputMode.FullScreenMessage;

        private static readonly KeyChord Escape = new KeyChord { Main = Key.Escape };

        private readonly ViewerSession _session;
        private readonly ViewerPanels _panels;
        private readonly PointerLock _pointer = new PointerLock();
        /// <summary>One for all replays, so that what the last one saved is there even if it isn't written yet.</summary>
        private static readonly SavedSpots Spots = new SavedSpots(Path.Combine(Recorder.Folder, SavedSpots.FileName));
        /// <summary>For the speed.</summary>
        private WheelSteps _wheel;
        /// <summary>What the last key said on the screen. The next one takes its place.</summary>
        private string _line;
        /// <summary>What was said when the panels were hidden, if there was something to say.</summary>
        private string _howBack;
        private bool _hinted;
        /// <summary>
        /// All that can be pressed for an action, but for the two buttons that click. Some keys have several names. Ctrl, Shift and
        /// Alt come first, so that they don't count as alone when another key goes down in the same frame.
        /// </summary>
        private static readonly KeyOrButton[] All = Enum.GetValues(typeof(Key)).Cast<Key>().Where(KeyOrButton.IsKey).Distinct().Select(key => (KeyOrButton)key).OrderBy(key => !key.IsModifier)
            .Concat(new KeyOrButton[] { MouseButton.Middle, MouseButton.Back, MouseButton.Forward }).ToArray();
        /// <summary>What was pressed while the options waited for a key, or has led back. It does nothing else until it is up, whatever came of it.</summary>
        private static readonly List<KeyOrButton> Used = new List<KeyOrButton>();
        /// <summary>What was said about them last, also in the replay before.</summary>
        private static Exception _spotProblem;

        internal ViewerKeys(ViewerSession session, ViewerPanels panels)
        {
            _session = session;
            _panels = panels;
            Spots.ReadAgain();
            KeyPrints.Look();
        }

        /// <summary>For the free camera: in metres a second to the right, up and ahead.</summary>
        internal Vector3 Flying { get; private set; }

        private ViewerCamera View => _session.View;

        /// <summary>To be called once a frame while a hole is there to be watched, before the clock runs.</summary>
        internal void Read()
        {
            Flying = Vector3.zero;
            KeyPrints.Look();
            bool elsewhere = IsElsewhere;
            Mouse mouse = Mouse.current;
            // While the options are open the keys of the match do nothing.
            View.Cuts = IsHeld(Settings.CutButtons) && !_session.Shows.HasOptions;
            if (_panels.IsWaiting)
                ReadForOptions(elsewhere);
            else if (!elsewhere && !IsTyping())
                ReadKeys();
            TellOfSpots();
            _pointer.Set(!_session.Shows.HasPointer && !elsewhere);
            // Also while it is a pointer, so that it is known when it can be trusted.
            Vector2 turned = _pointer.Turned();
            if (mouse == null || elsewhere)
                return;
            View.Turn(turned);
            ReadWheel(mouse);
            // Beside the open window a click or the wheel would only be a slip.
            if (_session.Shows.HasOptions)
                return;
            if (_pointer.IsSettled && (IsClicked(MouseButton.Left) || IsClicked(MouseButton.Right)) && (_pointer.IsOn || !_panels.HasMouse))
                View.LetGo();
            Hint();
        }

        /// <summary>Nothing is there to be watched: the pointer is back, whatever comes now. Can be called any time.</summary>
        /// <param name="isChangingHole">
        /// Only another hole loads. In the clean view the pointer stays away then, or it would be in the video.
        /// </param>
        internal void Rest(bool isChangingHole = false)
        {
            Flying = Vector3.zero;
            _wheel.Clear();
            // The key that it names closes the replay now.
            if (_howBack != null)
                PanelsAreBack();
            _pointer.Set(isChangingHole && _session.Shows.IsClean && !IsElsewhere);
            if (_pointer.IsOn)
                _pointer.Idle();
        }

        /// <summary>A window of the game's is open, which has the keys and the mouse now.</summary>
        internal static bool IsElsewhere => GameAccess.Works(GameAccess.Pointer) && IsWindowOpen();

        private static bool IsWindowOpen() => (InputManager.CurrentModeMask & Windows) != 0;

        /// <summary>
        /// The key that leads back went down. Without one Esc does it, so that nobody is locked in. That goes for any moment,
        /// also while a hole loads.
        /// </summary>
        /// <param name="isEscEnough">Something is open that Esc closes, whatever the key is.</param>
        internal static bool IsBackPressed(bool isEscEnough)
        {
            KeySetting back = Settings.Back;
            if ((isEscEnough || !back.HasKey || back.Actions[0].Has(Escape)) && WentDown(Escape.Main))
                return true;
            return !IsElsewhere && !IsTyping() && IsPressed(back);
        }

        /// <summary>
        /// The press that <see cref="IsBackPressed"/> has told of has led back, so it is for nothing else. Another action can have
        /// the same key, such as the one that would open the options again.
        /// </summary>
        internal static void UseUpBack()
        {
            KeyPair back = Settings.Back.Actions[0];
            foreach (KeyOrButton key in new[] { Escape.Main, back.First.Main, back.Second.Main })
                if (WentDown(key))
                    Used.Add(key);
        }

        /// <summary>To be called first in every frame of a replay: what is up again by now can be pressed for something else.</summary>
        internal static void Follow()
        {
            for (int i = Used.Count - 1; i >= 0; i--)
                if (IsUpAgain(Used[i]))
                    Used.RemoveAt(i);
        }

        private static bool IsUpAgain(KeyOrButton key)
        {
            ButtonControl control = ControlOf(key);
            // It can have gone up and down again since the last frame.
            return control == null || !control.isPressed || control.wasPressedThisFrame;
        }

        /// <summary>A box in the options waits for a key: whatever is pressed is told to it, and to nothing else.</summary>
        private void ReadForOptions(bool isElsewhere)
        {
            // Whatever is pressed now is for another window or another program.
            if (isElsewhere || !Application.isFocused)
            {
                _panels.StopChoosing();
                return;
            }
            // What is typed goes to a text field. Esc ends the waiting all the same, so that nobody is stuck in it.
            bool isTyping = IsTyping();
            foreach (KeyOrButton key in All)
            {
                ButtonControl control = ControlOf(key);
                if (control == null)
                    continue;
                bool isPressed = control.wasPressedThisFrame;
                if ((isPressed || control.isPressed) && !IsUsed(key))
                    Used.Add(key);
                if (isPressed && _panels.IsWaiting && (!isTyping || key == Escape.Main))
                    _panels.PressKey(key, KeyRebind.ModifierOf(key, one => ControlOf(one)?.isPressed == true));
            }
            foreach (KeyOrButton key in All)
                if (_panels.IsWaiting && !isTyping && ControlOf(key)?.wasReleasedThisFrame == true)
                    _panels.LetGoOfKey(key);
        }

        private static bool IsUsed(KeyOrButton key)
        {
            foreach (KeyOrButton one in Used)
                if (one == key)
                    return true;
            return false;
        }

        private void ReadKeys()
        {
            // The press that opens the window or closes it is only for that.
            bool hadOptions = _session.Shows.HasOptions;
            if (IsPressed(Settings.Options))
                _panels.ToggleOptions();
            if (hadOptions != _session.Shows.HasOptions)
                return;
            if (IsPressed(Settings.Panels))
                _session.Shows.TogglePanels();
            if (IsPressed(Settings.EventList))
                _panels.ToggleList();
            // What else there is to see can be put away beside the window. All other keys are for the match.
            if (hadOptions)
                return;
            Transport clock = _session.Clock;
            if (IsPressed(Settings.Mute))
                _session.ToggleMute();
            if (IsPressed(Settings.CleanView))
                _session.ToggleClean();

            if (IsPressed(Settings.ThirdPerson))
                Try(View.ThirdPerson(), false);
            if (IsPressed(Settings.FirstPerson))
                Try(View.FirstPerson(), false);
            if (IsPressed(Settings.Ball))
                Try(View.Ball(), true);
            if (IsPressed(Settings.FacePlayer))
                FacePlayer();
            if (IsPressed(Settings.PreviousPlayer))
                Cycle(-1);
            else if (IsPressed(Settings.NextPlayer))
                Cycle(+1);
            for (int i = 0; i < Settings.Players.Actions.Length && i < View.People.All.Count; i++)
                if (IsPressed(Settings.Players.Actions[i]))
                    Watch(i);

            if (IsPressed(Settings.GoToHole))
                View.FlyToHole();
            for (int i = 0; i < Settings.Spots.Actions.Length && i < SavedSpots.Most; i++)
                if (IsPressed(Settings.Spots.Actions[i]))
                    UseSpot(i + 1, IsHeld(Settings.SaveSpot));
            if (WasPressed(Settings.Zoom))
                View.TapZoom(Time.realtimeSinceStartupAsDouble);

            if (IsPressed(Settings.PlayPause))
                clock.TogglePlay();
            if (IsPressed(Settings.Reverse))
                clock.ToggleReverse();
            if (IsPressed(Settings.Faster))
                clock.Faster();
            if (IsPressed(Settings.Slower))
                clock.Slower();
            float skip = IsHeld(Settings.SkipFurther) ? LongSkip : ShortSkip;
            if (IsPressed(Settings.SkipBack))
                clock.Skip(-skip);
            if (IsPressed(Settings.SkipForward))
                clock.Skip(skip);
            if (IsPressed(Settings.PreviousEvent))
                _session.GoToEvent(true);
            else if (IsPressed(Settings.NextEvent))
                _session.GoToEvent(false);

            float speed = Settings.FreeCameraSpeed.Value * (IsHeld(Settings.FlyFaster) ? Faster : 1) * (IsHeld(Settings.FlySlower) ? Slower : 1);
            Flying = Vector3.ClampMagnitude(new Vector3(Way(Settings.FlyLeft, Settings.FlyRight), Way(Settings.FlyDown, Settings.FlyUp), Way(Settings.FlyBack, Settings.FlyForward)), 1) * speed;
        }

        private void ReadWheel(Mouse mouse)
        {
            float turned = mouse.scroll.ReadValue().y, notches = Mathf.Abs(turned) > MostNotches ? turned / OneNotch : turned;
            if (notches == 0)
                return;
            // It often turns a little when it is pressed, which is only meant to turn it with the zoom.
            bool isPressed = IsPressedForSomething(MouseButton.Middle) || _panels.IsWaiting || IsUsed(MouseButton.Middle);
            if (!_pointer.IsOn && _panels.HasMouse)
            {
                if (!isPressed)
                    _panels.Wheel(notches);
                return;
            }
            if (_session.Shows.HasOptions)
                return;
            if (IsHeld(Settings.Zoom))
            {
                View.ZoomBy(notches);
                return;
            }
            if (isPressed)
            {
                _wheel.Clear();
                return;
            }
            int steps = _wheel.Add(notches);
            for (; steps > 0; steps--)
                _session.Clock.Faster();
            for (; steps < 0; steps++)
                _session.Clock.Slower();
        }

        private void FacePlayer()
        {
            if (View.Choice.Kind != ViewKind.Free)
                Notices.SayOnce(nameof(FacePlayer), $"{Settings.FacePlayer.Hint} works in the free camera.");
            else
                Try(View.ToggleFacing(), false);
        }

        private void UseSpot(int number, bool save)
        {
            HoleInfo hole = _session.Hole.Info;
            if (save)
            {
                Spots.Save(hole.Guid, hole.Name, number, View.Place);
                Say($"Camera spot {number} saved.");
            }
            else if (Spots.TryGet(hole.Guid, number, out CameraPose place))
                View.FlyTo(place);
            else
                Say($"Nothing is saved as spot {number} on this hole.");
        }

        /// <summary>The same view of another player, by their place along the top, or why it can't be.</summary>
        internal void Watch(int player)
        {
            if (!View.Watch(player))
                CantShow(player, View.Choice.Kind == ViewKind.Ball);
        }

        /// <summary>One view of the player who is watched, or why it can't be.</summary>
        internal void Show(ViewKind kind) => Try(View.Show(kind), kind == ViewKind.Ball);

        private void Try(bool worked, bool ball)
        {
            if (!worked)
                CantShow(View.Choice.Watched, ball);
        }

        private void CantShow(int player, bool ball)
        {
            Watchable who = View.People.All[player];
            Say(ball && !who.HasBall ? who.NoBall : who.Gone);
        }

        private void Cycle(int direction)
        {
            if (!View.Cycle(direction))
                Say(View.AreOthersHere() ? "Nobody else on the hole has a ball." : "Nobody else is on the hole now.");
        }

        /// <summary>Their button was clicked. Without a key of their own the one that leads back shows them again, which nobody would guess.</summary>
        internal void HidePanels()
        {
            _session.Shows.TogglePanels();
            if (!Settings.Panels.HasKey)
                Notices.Show(_howBack = $"Press {(Settings.Back.HasKey ? Settings.Back.Hint : "Esc")} to show the panels again.");
        }

        /// <summary>That key was pressed. The next press closes the replay, so the line that names it goes.</summary>
        internal void PanelsAreBack()
        {
            Notices.Withdraw(_howBack);
            _howBack = null;
        }

        private void Say(string line)
        {
            Notices.ShowInstead(_line, line);
            _line = line;
        }

        /// <summary>Said once in a replay, when the mouse could turn the camera but is a pointer.</summary>
        private void Hint()
        {
            if (_hinted || _pointer.IsOn || !View.IsTurned || !Settings.Panels.HasKey)
                return;
            _hinted = true;
            Notices.Show($"Press {Settings.Panels.Hint} to hide the panels and turn the camera with the mouse.");
        }

        /// <summary>Spots are written off the game's thread, so it is known a little later that it didn't work.</summary>
        private void TellOfSpots()
        {
            Exception problem = Spots.Problem;
            if (problem == _spotProblem)
                return;
            _spotProblem = problem;
            if (problem == null)
                return;
            Plugin.Log.LogWarning($"The camera spots couldn't be saved ({problem.GetType().Name}: {problem.Message}).");
            Say("The camera spots can't be saved for next time. Details are in the log.");
        }

        /// <summary>For one of a list, say which.</summary>
        private static bool IsPressed(KeySetting setting) => IsPressed(setting.Actions[0]);

        private static bool IsPressed(in KeyPair keys) => IsPressed(keys.First) || IsPressed(keys.Second);

        /// <summary>
        /// Whether a key was pressed in this frame, together with its modifier if it has one. One without goes after another
        /// that is the same key with a modifier that is held, be it of another setting or of its own.
        /// </summary>
        private static bool IsPressed(KeyChord key)
        {
            if (!IsDown(key))
                return false;
            if (key.Modifier != Key.None)
                return true;
            for (int i = 0; i < Settings.AllKeys.Count; i++)
                foreach (KeyPair other in Settings.AllKeys[i].Actions)
                    if (IsLonger(other.First, key) || IsLonger(other.Second, key))
                        return false;
            return true;
        }

        private static bool IsLonger(KeyChord other, KeyChord key) => other.Main == key.Main && other.Modifier != Key.None && IsDown(other);

        private static bool IsDown(KeyChord key) => WentDown(key.Main) && (key.Modifier == Key.None || IsHeld(key.Modifier));

        /// <summary>For a key that is held: what else is pressed with it doesn't matter.</summary>
        private static bool WasPressed(KeySetting setting) => IsDown(setting.Actions[0].First) || IsDown(setting.Actions[0].Second);

        /// <summary>Not for one of a list.</summary>
        private static bool IsHeld(KeySetting setting)
        {
            foreach (KeyPair keys in setting.Actions)
                if (IsHeld(keys.First) || IsHeld(keys.Second))
                    return true;
            return false;
        }

        private static bool IsHeld(KeyChord key) => IsHeld(key.Main) && (key.Modifier == Key.None || IsHeld(key.Modifier));

        /// <summary>A key is down that some action has.</summary>
        private static bool IsPressedForSomething(KeyOrButton key) => IsHeld(key) && HasAction(key);

        private static bool HasAction(KeyOrButton key)
        {
            for (int i = 0; i < Settings.AllKeys.Count; i++)
                foreach (KeyPair keys in Settings.AllKeys[i].Actions)
                    if (keys.First.Main == key || keys.Second.Main == key)
                        return true;
            return false;
        }

        private static bool WentDown(KeyOrButton key) => !IsUsed(key) && ControlOf(key)?.wasPressedThisFrame == true;

        private static bool IsHeld(KeyOrButton key) => !IsUsed(key) && ControlOf(key)?.isPressed == true;

        /// <summary>Null for none, and without a keyboard or a mouse.</summary>
        private static ButtonControl ControlOf(KeyOrButton key)
        {
            if (key.Button != null)
                return Mouse.current == null ? null : ButtonOf(Mouse.current, key.Button.Value);
            return key.IsNone || Keyboard.current == null ? null : Keyboard.current[key.Key];
        }

        private static float Way(KeySetting back, KeySetting ahead) => (IsHeld(ahead) ? 1 : 0) - (IsHeld(back) ? 1 : 0);

        /// <summary>The keys go to a text field, of the game's or of another mod's.</summary>
        private static bool IsTyping()
        {
            if (GUIUtility.keyboardControl != 0)
                return true;
            GameObject chosen = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            return chosen != null && (chosen.TryGetComponent(out TMP_InputField field) && field.isFocused || chosen.TryGetComponent(out InputField old) && old.isFocused);
        }

        /// <summary>A button that makes the camera cut doesn't let go of the player as well.</summary>
        private static bool IsClicked(MouseButton button)
        {
            if (!WentDown(button))
                return false;
            foreach (KeyPair keys in Settings.CutButtons.Actions)
                if (keys.First.Main == button && IsDown(keys.First) || keys.Second.Main == button && IsDown(keys.Second))
                    return false;
            return true;
        }

        private static ButtonControl ButtonOf(Mouse mouse, MouseButton button)
        {
            switch (button)
            {
                case MouseButton.Left:
                    return mouse.leftButton;
                case MouseButton.Right:
                    return mouse.rightButton;
                case MouseButton.Middle:
                    return mouse.middleButton;
                case MouseButton.Forward:
                    return mouse.forwardButton;
                default:
                    return mouse.backButton;
            }
        }
    }
}
