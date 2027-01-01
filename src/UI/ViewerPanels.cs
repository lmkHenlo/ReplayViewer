using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// All of the viewer's panels, on a canvas of their own in the hole's scene. The session makes them anew for each hole and
    /// steps them; which holes are open in the list, the filters and the chosen event go on from one hole to the next. The
    /// mouse is read from the input system, and each panel says itself what is at a place, so nothing here can get in the way
    /// of the game's own buttons, and no key presses one of these a second time.
    /// </summary>
    internal sealed class ViewerPanels
    {
        /// <summary>Said when none of them can be shown.</summary>
        private const string All = "the viewer's panels";

        private sealed class One
        {
            /// <summary>What the log and the screen call it.</summary>
            internal readonly string Name;
            /// <summary>Null when it has failed.</summary>
            internal ViewerPanel Now;
            /// <summary>It is seen, as far as its panel wants to be.</summary>
            internal bool IsOn;

            internal One(string name, ViewerPanel now)
            {
                Name = name;
                Now = now;
            }
        }

        private readonly ViewerSession _session;
        private EventLines _lines;
        /// <summary>From the lowest to the one on top.</summary>
        private One[] _all = { };
        /// <summary>The numbers of the hole's line and of the players among them.</summary>
        private const int Hole = 0, Players = 1;
        private GameObject _root;
        /// <summary>One of them at least is seen, so the canvas is on.</summary>
        private bool _isUp;
        private Canvas _canvas;
        private PanelKit _kit;
        private ViewerMenu _menu;
        private TipBox _tip;
        private EventPanel _events;
        private OptionsWindow _options;
        /// <summary>What is in it goes on from hole to hole, too.</summary>
        private OptionTabs _tabs;
        private IPortraits _portraits;
        private ListPreset _preset;
        private int _pixelsWide, _pixelsHigh;
        private float _scale;
        /// <summary>The last press of the mouse was for them, so it isn't one on the match.</summary>
        private bool _took;
        /// <summary>What the mouse is on, and which part of it.</summary>
        private One _under;
        /// <summary>What was pressed and goes along with the mouse, wherever that is by now. Null when nothing is.</summary>
        private One _held;
        private int _part;

        internal ViewerPanels(ViewerSession session) => _session = session;

        /// <summary>They are on the screen now.</summary>
        internal bool IsShown => Room.IsTaken;

        /// <summary>They are there for the hole, whether or not somebody has put them away.</summary>
        internal bool CanShow => _root != null;

        /// <summary>What they take up of it.</summary>
        internal readonly PanelRoom Room = new PanelRoom();

        /// <summary>Some of them are on the screen, and the mouse is a pointer for them.</summary>
        private bool AreForMouse => _isUp && _session.Shows.HasPointer;

        /// <summary>One of their menus is open.</summary>
        private bool HasMenu => IsShown && _menu.IsOpen;

        /// <summary>That, or a question in the options: what the key that leads back closes first.</summary>
        internal bool HasSomethingOpen => HasMenu || _options is object && _options.IsAsking;

        /// <summary>The options wait for a key, so whatever is pressed is only for that.</summary>
        internal bool IsWaiting => _options is object && _options.IsWaiting;

        /// <summary>A hole is there to be watched: makes the panels for it. The loading screen is still in front.</summary>
        internal void Begin()
        {
            LetGo();
            _pixelsWide = _pixelsHigh = 0;
            try
            {
                _lines ??= new EventLines(_session.Holes.Count, hole => _session.WhyNot(hole) == null, hole => _session.Book[hole]);
                _lines.Comes(_session.HoleNumber);
                _tabs ??= new OptionTabs();
                Build();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void Build()
        {
            UiKit.CaptureFromHole();
            _root = new GameObject("Replay panels");
            _root.SetActive(false);
            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = ViewerLook.Order(HighestDisplay(), LoadingOrder());
            // What the letters need. They ask for it themselves, but only once they are drawn.
            _canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ViewerLook.Width, ViewerLook.Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // A text can only be measured once it is there.
            _root.SetActive(true);
            _preset = Settings.ViewerColors.Value;
            _kit = new PanelKit((RectTransform)_root.transform) { Palette = Colours() };
            _portraits = new GolferPortraits(_session.Golfers, new ProfilePictures(_session.Hole));
            // Made first, as others open it. It is on top of all.
            _menu = new ViewerMenu(_kit, _session);
            _all = new[]
            {
                Make("the hole and its par", () => new HoleSign(_kit, _session)),
                Make("the row of players", () => new PlayerRow(_kit, _session, _portraits)),
                Make("the countdown", () => new CountdownBox(_kit, _session)),
                Make("the mod's lines on the panels", () => new SaidLines(_kit, _session)),
                Make("the list of events", () => _events = new EventPanel(_kit, _session, _lines, _menu)),
                Make("the bar at the bottom", () => new TimelineBar(_kit, _session, _menu, _lines)),
                Make("the view buttons", () => new ViewTabs(_kit, _session)),
                Make("the time without the panels", () => new TimeAlone(_kit, _session)),
                Make("the options", () => _options = new OptionsWindow(_kit, _session, _tabs)),
                Make("the words for what the mouse is on", () => _tip = new TipBox(_kit, _session)),
                new One("the menus of the panels", _menu),
            };
            if (_options == null)
                _session.Shows.CloseOptions();
            _menu.Part.SetAsLastSibling();
            _root.SetActive(false);
        }

        /// <summary>The screen mixes what can be seen through as light if the game has it so.</summary>
        private ViewerPalette Colours() => new ViewerPalette(ListPalette.Of(_preset), QualitySettings.activeColorSpace == ColorSpace.Linear);

        private One Make(string name, Func<ViewerPanel> make)
        {
            var one = new One(name, null);
            int before = _root.transform.childCount;
            try
            {
                ViewerPanel made = make();
                made.Switch(false);
                one.Now = made;
            }
            catch (Exception e)
            {
                Tell(name, e);
                // What it had by then is on the canvas already, and nobody else knows of it.
                for (int i = _root.transform.childCount - 1; i >= before; i--)
                    Object.Destroy(_root.transform.GetChild(i).gameObject);
            }
            return one;
        }

        /// <summary>The layer of what the scene of the hole shows, of which the copied display is a part.</summary>
        private static int HighestDisplay()
        {
            int highest = 0;
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace && canvas.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                    highest = Math.Max(highest, canvas.sortingOrder);
            return highest;
        }

        /// <summary>That of the game's loading screen. Null when it can't be told.</summary>
        private static int? LoadingOrder()
        {
            if (!SingletonBehaviour<LoadingScreen>.HasInstance)
                return null;
            LoadingScreen screen = SingletonBehaviour<LoadingScreen>.Instance;
            Canvas canvas = screen.GetComponentInParent<Canvas>(true);
            if (canvas == null)
                canvas = screen.GetComponentInChildren<Canvas>(true);
            return canvas == null ? (int?)null : canvas.rootCanvas.sortingOrder;
        }

        private static void Tell(string name, Exception e)
        {
            string cause = MessageTally.Causes(e);
            Plugin.Log.LogError($"Failed: {name} ({cause}).\n{e.StackTrace}");
            ViewerSession.Current?.Reporter?.Report.Off($"{name} ({cause})");
            Notices.ShowMissing(name);
        }

        /// <summary>None of them can go on.</summary>
        private void Fail(Exception e)
        {
            Tell(All, e);
            _session.Shows.CloseOptions();
            LetGo();
        }

        /// <summary>The others go on without it.</summary>
        private void Drop(One one, Exception e)
        {
            ViewerPanel panel = one.Now;
            one.Now = null;
            one.IsOn = false;
            if (_under == one)
                _under = null;
            if (_held == one)
                _held = null;
            Tell(one.Name, e);
            try
            {
                panel.Rest();
            }
            catch (Exception again)
            {
                Plugin.Log.LogError($"Letting go of {one.Name} failed ({MessageTally.Causes(again)}).");
            }
            _menu.Close();
            if (panel.Part != null)
                Object.Destroy(panel.Part.gameObject);
            if (panel == _options)
            {
                _options = null;
                _session.Shows.CloseOptions();
            }
            if (panel == _tip)
                _tip = null;
            if (panel == _events)
                _events = null;
        }

        // ---- the mouse ----

        /// <summary>To be called every frame while a hole is there to be watched, before the keys are read.</summary>
        /// <param name="isElsewhere">A window of the game's is open, and the mouse is for that.</param>
        internal void ReadMouse(bool isElsewhere)
        {
            _took = false;
            Mouse mouse = Mouse.current;
            if (mouse == null || isElsewhere)
            {
                LetGoOfHeld();
                return;
            }
            Vector2 at = mouse.position.ReadValue();
            Step(FromTop(at), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed);
        }

        /// <summary>The mouse counts up from the bottom, the panels down from the top.</summary>
        private static Vector2 FromTop(Vector2 at) => new Vector2(at.x, Screen.height - at.y);

        /// <param name="at">Where the mouse is, in pixels from the top left.</param>
        /// <param name="pressed">Its left button went down in this frame.</param>
        /// <param name="down">It is held down.</param>
        internal void Step(Vector2 at, bool pressed, bool down)
        {
            _took = false;
            if (!AreForMouse || !(_scale > 0))
                return;
            Vector2 here = at / _scale;
            bool hadMenu = _menu.IsOpen;
            bool isWaiting = IsWaiting;
            _under = Find(here, pressed && !isWaiting, down, out _part);
            if (pressed && isWaiting)
            {
                _took = true;
                DoWithOptions(options => options.PressWhileWaiting(_under?.Now == options ? _part : ViewerPanel.Nothing));
            }
            else if (pressed)
            {
                // It can have been let go of and pressed again since the last frame.
                LetGoOfHeld();
                _took = _under != null || hadMenu;
                if (hadMenu && !(_under?.Now is ViewerMenu))
                    _menu.Close();
                else if (_under != null)
                    Press(_under, _part);
            }
            // It goes to where it is pressed, also when the button is up again in the same frame.
            if (_held != null && (pressed || down))
                try
                {
                    _held.Now.Drag(here);
                }
                catch (Exception e)
                {
                    Drop(_held, e);
                }
            if (!down)
                LetGoOfHeld();
        }

        private void LetGoOfHeld()
        {
            One one = _held;
            _held = null;
            if (one == null)
                return;
            try
            {
                one.Now.LetGo();
            }
            catch (Exception e)
            {
                Drop(one, e);
            }
        }

        /// <summary>What is on top at a place, and which part of it. With a menu open, only that is there for the mouse.</summary>
        private One Find(Vector2 at, bool pressed, bool down, out int part)
        {
            One found = null;
            part = ViewerPanel.Nothing;
            for (int i = _all.Length - 1; i >= 0; i--)
            {
                One one = _all[i];
                if (!one.IsOn)
                    continue;
                try
                {
                    int its = found != null || _menu.IsOpen && one.Now != _menu ? ViewerPanel.Nothing : one.Now.At(at);
                    if (its != ViewerPanel.Nothing)
                    {
                        found = one;
                        part = its;
                    }
                    one.Now.Touched(its, pressed, down);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            }
            return found;
        }

        private void Press(One one, int part)
        {
            try
            {
                one.Now.Press(part);
                // It can have closed itself.
                if (one.IsOn && one.Now.IsHeld)
                    _held = one;
            }
            catch (Exception e)
            {
                Drop(one, e);
            }
        }

        /// <summary>
        /// Whether the mouse is theirs now: it is on one of them, a menu is open, or it holds something. The press that closed the
        /// last of them was still for that.
        /// </summary>
        internal bool HasMouse => _took || AreForMouse && (_under != null || HasMenu || _held != null);

        /// <summary>The wheel was turned with the mouse on them. One that can't be scrolled does nothing with it.</summary>
        internal void Wheel(float notches)
        {
            One one = _under;
            if (one?.Now == null)
                return;
            try
            {
                one.Now.Wheel(notches);
            }
            catch (Exception e)
            {
                Drop(one, e);
            }
        }

        /// <summary>Closes what <see cref="HasSomethingOpen"/> is about.</summary>
        internal void CloseWhatIsOpen()
        {
            if (HasMenu)
                _menu.Close();
            else
                StopChoosing();
        }

        /// <summary>A key or a button of the mouse goes down or up while <see cref="IsWaiting"/>.</summary>
        /// <param name="modifier">Which of Ctrl, Shift and Alt is down with it.</param>
        internal void PressKey(KeyOrButton key, Key modifier) => DoWithOptions(options => options.PressKey(key, modifier));

        internal void LetGoOfKey(KeyOrButton key) => DoWithOptions(options => options.LetGoOfKey(key));

        /// <summary>The options don't wait for a key any more, nor ask about one.</summary>
        internal void StopChoosing() => DoWithOptions(options => options.StopChoosing());

        private void DoWithOptions(Action<OptionsWindow> what)
        {
            if (_options is null)
                return;
            try
            {
                what(_options);
            }
            catch (Exception e)
            {
                Drop(Array.Find(_all, one => one.Now == _options), e);
            }
        }

        /// <summary>The key for the list of events was pressed.</summary>
        internal void ToggleList()
        {
            if (_events is object)
                _session.Shows.ToggleList();
        }

        /// <summary>The key for the options or one of their buttons was pressed. Without a window for this hole nothing opens.</summary>
        internal void ToggleOptions()
        {
            if (_options is object)
                _session.Shows.ToggleOptions();
        }

        // ---- what is seen ----

        /// <summary>To be called at the end of every frame while a hole is there to be watched.</summary>
        internal void Show()
        {
            if (_root == null)
            {
                Rest();
                return;
            }
            try
            {
                ShowAll();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void ShowAll()
        {
            bool isAny = false;
            foreach (One one in _all)
            {
                bool isOn = one.Now != null && one.Now.IsWanted;
                isAny |= isOn;
                if (!isOn)
                    PutAway(one);
                else if (!one.IsOn)
                    one.Now.Switch(one.IsOn = true);
            }
            if (!isAny)
            {
                Rest();
                return;
            }
            if (!_isUp)
                _root.SetActive(_isUp = true);
            Fit();
            Room.Take(_scale, _session.Shows.HasPanels);
            if (Settings.ViewerColors.Value != _preset)
            {
                _preset = Settings.ViewerColors.Value;
                _kit.Palette = Colours();
                foreach (One one in _all)
                    one.Now?.Repaint();
            }
            for (int i = 0; i < _all.Length; i++)
            {
                One one = _all[i];
                if (!one.IsOn)
                {
                    Room.Set(i, default);
                    continue;
                }
                try
                {
                    // While something is held the mouse is only pulled over the rest.
                    if (one.Now == _tip)
                        _tip?.Set(_held != null ? null : _under?.Now, _part);
                    one.Now.Show();
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
                Room.Set(i, CoveredBy(i));
            }
            Room.WindTop = ViewerLook.WindTop(CoveredBy(Hole), CoveredBy(Players).Right, _pixelsWide / _scale);
        }

        private Place CoveredBy(int number) => _all[number].IsOn ? _all[number].Now.Covered : default;

        private void PutAway(One one)
        {
            if (!one.IsOn)
                return;
            one.IsOn = false;
            if (_under == one)
                _under = null;
            if (_held == one)
                _held = null;
            one.Now.Touched(ViewerPanel.Nothing, false, false);
            try
            {
                one.Now.Rest();
                // The scene can be gone already.
                if (one.Now.Part != null)
                    one.Now.Switch(false);
            }
            catch (Exception e)
            {
                Drop(one, e);
            }
        }

        /// <summary>Puts everything where it belongs when the size of the screen has changed.</summary>
        private void Fit()
        {
            float scale = _canvas.scaleFactor;
            if (Screen.width == _pixelsWide && Screen.height == _pixelsHigh && scale == _scale || !(scale > 0))
                return;
            _pixelsWide = Screen.width;
            _pixelsHigh = Screen.height;
            _kit.Scale = _scale = scale;
            foreach (One one in _all)
            {
                if (one.Now == null)
                    continue;
                try
                {
                    one.Now.Lay(_pixelsWide / scale, _pixelsHigh / scale);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            }
        }

        /// <summary>
        /// Nothing of them shows until the next <see cref="Show"/>: menus close, the clock and the mouse are let go of, and the
        /// mod's lines stand at the bottom left again. Can be called any time.
        /// </summary>
        internal void Rest()
        {
            _took = false;
            _under = null;
            if (!_isUp)
                return;
            _isUp = false;
            Room.Leave();
            if (_root != null)
                _root.SetActive(false);
            foreach (One one in _all)
                PutAway(one);
        }

        /// <summary>Takes them off the screen for good. What the list shows is kept for the next hole.</summary>
        internal void LetGo()
        {
            Rest();
            _all = new One[0];
            _menu = null;
            _tip = null;
            _events = null;
            _options = null;
            _portraits?.LetGo();
            _portraits = null;
            _kit?.LetGo();
            _kit = null;
            _canvas = null;
            if (_root != null)
                Object.Destroy(_root);
            _root = null;
        }
    }
}
