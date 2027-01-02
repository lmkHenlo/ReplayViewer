using System;
using System.Collections.Generic;
using System.IO;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The list of replays, a screen of the main menu like the game's own ones: it goes with the menu's scene. What it lists
    /// and where it was stays, for when it is opened again. Everything that touches a file is done in the background.
    /// </summary>
    internal sealed class ReplayListScreen : MonoBehaviour
    {
        private const string Failure = "The replay list can't be shown. Details are in the log.";
        private const string Failed = "The replay list was closed because of an error. Details are in the log.";
        private const string Looking = "Looking for replays...";
        private const string Question = "Delete this replay?\n{0}\nIt can't be brought back.";
        private const string KeepText = "Keep", DeleteText = "Delete";
        /// <summary>The game's screen that is meant to show over all others of the menu.</summary>
        private const string AboveUs = "Message of the day";
        /// <summary>How long something in the background may take, in seconds, before the player is told.</summary>
        private const float Moment = 0.3f;
        private const float DoubleClick = 0.4f;
        /// <summary>Rows that the wheel goes on by for each notch.</summary>
        private const float RowsPerNotch = 1.5f;

        private static readonly ReplayList _list = new ReplayList();
        private static readonly LibraryWork _work = new LibraryWork();
        private static readonly GuardedStep _lettering = new GuardedStep("lightening the letters of Delete", () => WarningLetters.Lighten(FullScreenMessage.Instance, _open._question, DeleteText, KeepText), WarningLetters.PutBack),
            _letters = new GuardedStep("keeping the letters of Delete light", WarningLetters.Follow, WarningLetters.PutBack);
        private static ReplayListScreen _open;
        private static string _gameVersion;

        /// <summary>Since when the folder is being read, and since when a file is being changed. Null when none is.</summary>
        private static double? _scanning, _changing;
        /// <summary>What is to be done to files once the change that is under way is done.</summary>
        private static readonly Queue<Action> _changes = new Queue<Action>();
        /// <summary>A replay was closed and the menu isn't ready yet. The line says why it was, if there is a reason.</summary>
        private static bool _isWaiting;
        private static string _waitingLine;

        private readonly BackSteps _steps = new BackSteps();
        private GuardedStep _pictures;
        /// <summary>The hole that a picture is wanted of, and what was found.</summary>
        private HoleData _pictured;
        private Sprite _picture;
        private ReplayListView _view;
        private MenuNavigation _menu;
        private NoteField _note;
        private ListPreset _preset, _viewers;
        private ListPalette _palette;
        private HiddenMenu _menuBehind;
        private GuardedStep _hiding;
        private Dictionary<string, HoleData> _holes;
        private Vector2 _size;
        private bool _hasList, _isSlow, _isFollowing;
        /// <summary>The path of the replay whose note is typed. Null when none is.</summary>
        private string _typing;
        private bool _isSavingNote;
        /// <summary>The path of a row that was clicked while a note was typed. It is selected once that is done.</summary>
        private string _next;
        /// <summary>What the selected row says. Null when that has to be worked out again.</summary>
        private RowLook _look;
        private ReplayEntry _lookOf;
        /// <summary>The question that is being asked, as the game shows it.</summary>
        private string _question;
        private int _askedAt;
        private string _clicked;
        private double _clickedAt;

        internal static bool IsOpen => _open != null;

        private static bool InMatch => NetworkClient.active || NetworkServer.active;

        /// <summary>A replay is open or opens: until the menu is back, nothing here can be used.</summary>
        private static bool IsWatching => ViewerSession.Current is object && !ViewerSession.Current.IsBackInMenu;

        /// <summary>Shows the list, or says why not. It opens only from the menu itself, not over one of its screens.</summary>
        /// <param name="message">What to say in it, such as why a replay was closed.</param>
        internal static void Open(string message = null)
        {
            if (IsOpen)
            {
                Say(message);
                return;
            }
            string refusal = ViewerSession.Refusal() ?? (MenuButton.IsMenuOnTop ? null : ViewerSession.NotNow);
            if (refusal == null)
                Make(message, false);
            else if (refusal != "")
                Notices.Say(refusal);
        }

        /// <summary>
        /// A replay was closed: shows the list as it was, as soon as the menu is ready. False when it can't be shown, and then the
        /// message is for someone else to say.
        /// </summary>
        internal static bool Return(string message)
        {
            if (MenuButton.Current is null)
                return false;
            if (IsOpen)
            {
                Say(message);
                return true;
            }
            _isWaiting = true;
            _waitingLine = message;
            return true;
        }

        /// <summary>To be called every frame, whether it is open or not.</summary>
        internal static void Look()
        {
            try
            {
                _work.Look();
            }
            catch (Exception e)
            {
                Fail(e);
            }
            if (!_isWaiting)
                return;
            bool isLost = InMatch || !SingletonBehaviour<MainMenu>.HasInstance;
            // While the loading screen goes away the list can be there already.
            if (!isLost && (LoadingScreen.IsVisible || !MenuButton.IsMenuOnTop || !GameHoles.AreKnown))
                return;
            _isWaiting = false;
            if (!isLost)
                Make(_waitingLine, true);
            else if (_waitingLine != null)
                Notices.Show(_waitingLine);
        }

        private static void Make(string message, bool isBack)
        {
            GameObject screen = null;
            try
            {
                Transform menu = SingletonBehaviour<MainMenu>.Instance.transform;
                UiKit.Capture(SingletonBehaviour<MainMenu>.Instance);
                RectTransform part = UiKit.Part("Replay list", menu, default);
                screen = part.gameObject;
                screen.SetActive(false);
                UiKit.Fill(part);
                Transform above = menu.Find(AboveUs);
                if (above != null)
                    part.SetSiblingIndex(above.GetSiblingIndex());
                screen.AddComponent<ReplayListScreen>().Begin(message, isBack);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The replay list can't be shown ({MessageTally.Causes(e)}).\n{e.StackTrace}");
                Notices.Show(message ?? Failure);
                Remove(screen);
            }
        }

        /// <summary>Goes at once for everybody who looks, though the engine takes it away only later.</summary>
        private static void Remove(GameObject screen)
        {
            LetGo();
            if (screen == null)
                return;
            screen.SetActive(false);
            Destroy(screen);
        }

        /// <summary>The menu is as it was before the list came.</summary>
        private static void LetGo()
        {
            // Its object may be gone already, and what it has changed isn't.
            if (_open is object)
                _open._menuBehind.PutBack();
            WarningLetters.PutBack();
            _open = null;
        }

        private void Begin(string message, bool isBack)
        {
            _pictures = new GuardedStep(GameAccess.ListPictures, FindPicture);
            _holes = GameHoles.ById();
            if (_gameVersion == null)
                new GuardedStep("reading the game's version", () => _gameVersion = GameVersionLabel.GetVersion()).Run();
            _view = new ReplayListView(transform, ListPalette.Of(Settings.ReplayListColors.Value), Filter, Choose, Press, row =>
            {
                row.Clicked = Click;
                row.Submitted = Watch;
                GameParts.WhenReached(row, () => Reach(row));
            });
            _view.Bar.onValueChanged.AddListener(Drag);
            _view.Wheel.Turned = Turn;
            _view.Line = message;
            _note = new NoteField(transform);
            _menuBehind = new HiddenMenu(transform);
            _hiding = new GuardedStep("showing the main menu's scenery behind the replay list", _menuBehind.Look, _menuBehind.PutBack);
            _menu = gameObject.AddComponent<MenuNavigation>();
            _menu.OnExitEvent += Back;
            // The button that opened it may still be pressed.
            _steps.Block(Time.frameCount);
            // Before anything is awake: what wakes up has its colours at once, and doesn't fade to them.
            Paint();
            gameObject.SetActive(true);
            _open = this;

            // From here on the menu is put back whatever happens.
            LookBehind();
            Lay();
            if (!isBack)
                _list.Reveal();
            _isFollowing = !isBack;
            _hasList = _list.Lines.Count > 0;
            Show(true);
            BeginAtSelected();
            Scan();
        }

        /// <summary>The menu's scene goes, or the list was closed.</summary>
        private void OnDestroy()
        {
            if (ReferenceEquals(_open, this))
                LetGo();
        }

        private void Close()
        {
            bool asks = _question != null;
            SaveTyped();
            Remove(gameObject);
            // Nobody is left to hear the answer. The game can have put a message of its own there.
            if (asks && FullScreenMessage.IsDisplayingAnyMessage && IsOurs())
                FullScreenMessage.Hide();
        }

        /// <summary>The list goes, and can be opened again.</summary>
        private static void Fail(Exception e)
        {
            Plugin.Log.LogError($"The replay list failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            Notices.Show(Failed);
            if (IsOpen)
                Remove(_open.gameObject);
        }

        private void Update()
        {
            try
            {
                Step();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void Step()
        {
            if (!IsOpen)
                return;
            // Somebody else is taking the player somewhere: an invite, or a match that starts.
            if (InMatch || LoadingScreen.IsVisible && !(ViewerSession.Current is object))
            {
                Close();
                return;
            }
            if (((RectTransform)transform).rect.size != _size)
            {
                Lay();
                // The row whose note is typed stays in view.
                if (_typing != null)
                    _list.Reveal();
                Show(true);
            }
            // Another mod can change it while the list is open, and so can its file when that is read again.
            if (Settings.ReplayListColors.Value != _preset || Settings.ViewerColors.Value != _viewers)
            {
                Paint();
                ShowColours();
            }
            LookBehind();
            LookAtQuestion();
            if (_typing != null)
                LookAtNote();
            else
                LetGoOfClicked();
            if (_list.Step(Time.unscaledDeltaTime))
                Show(false);

            double now = Time.realtimeSinceStartupAsDouble;
            bool isSlow = now - _scanning > Moment && !_hasList || now - _changing > Moment;
            if (isSlow != _isSlow)
            {
                _isSlow = isSlow;
                Show(false);
            }
        }

        /// <summary>What was clicked last would be pressed again by Enter. What isn't ours is left alone.</summary>
        private void LetGoOfClicked()
        {
            GameObject clicked = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            if (clicked != null && clicked.transform.IsChildOf(transform))
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void Lay()
        {
            _size = ((RectTransform)transform).rect.size;
            _list.Room = _view.Lay(_size.x, _size.y);
            _view.ShowFilter(_list.Filter);
        }

        /// <summary>Gives everything the colours of the setting. The buttons and filters get them when they are shown next.</summary>
        private void Paint()
        {
            _preset = Settings.ReplayListColors.Value;
            _viewers = Settings.ViewerColors.Value;
            _palette = ListPalette.Of(_preset);
            _view.Paint(_palette, ListPalette.Of(_viewers));
            _note.Paint(_palette);
        }

        private void ShowColours()
        {
            _view.ShowFilter(_list.Filter);
            Show(false);
        }

        /// <summary>Where the menu's scenery is seen, nothing else of the menu is. When that can't be done there is one colour instead.</summary>
        private void LookBehind()
        {
            if (!_palette.HasScenery)
                _menuBehind.PutBack();
            _view.ShowsScenery = _palette.HasScenery && _hiding.Run();
        }

        /// <param name="anew">What the replays say can have changed.</param>
        private void Show(bool anew)
        {
            if (anew)
                _look = null;
            _view.ShowLines(_list, LookOf, anew);
            _view.Empty = _list.Empty == null ? null : _hasList ? _list.Empty : _isSlow ? Looking : null;
            foreach (ListButton button in ButtonsInOrder)
                _view.ShowButton(button, Works(button));
            _view.Buttons[(int)ListButton.Pin].Text = _list.Selected?.Info?.Pinned == true ? "Unpin" : "Pin";
            if (_typing == null)
                return;
            ReplayRow row = _list.Selected?.Path == _typing ? _view.RowOf(_list.Selected) : null;
            if (row == null)
                StopTyping();
            else
                _note.MoveTo(row);
        }

        private static readonly ListButton[] ButtonsInOrder = (ListButton[])Enum.GetValues(typeof(ListButton));

        private (RowLook, Sprite) LookOf(ReplayEntry entry)
        {
            RowLook look = RowOf(entry);
            _picture = null;
            _pictured = look.Hole == null ? null : _holes[look.Hole];
            if (_pictured != null && GameAccess.Works(GameAccess.ListPictures))
                _pictures.Run();
            return (look, _picture);
        }

        /// <summary>Null when none is selected.</summary>
        private RowLook LookOfSelected()
        {
            ReplayEntry selected = _list.Selected;
            if (_look == null || !ReferenceEquals(_lookOf, selected))
            {
                _lookOf = selected;
                _look = selected == null ? null : RowOf(selected);
            }
            return _look;
        }

        private RowLook RowOf(ReplayEntry entry) => RowLook.Of(entry, DateTime.UtcNow, _gameVersion, _holes.ContainsKey);

        /// <summary>They come with the game's list of holes, so they are there as long as that is.</summary>
        private void FindPicture() => _picture = _pictured.ScreenshotsThumbnail?.Count > 0 ? _pictured.ScreenshotsThumbnail[0] : null;

        // ---- what the player does ----

        private bool Works(ListButton button)
        {
            ReplayEntry selected = _list.Selected;
            switch (button)
            {
                case ListButton.Watch:
                    return !_isSlow && LookOfSelected()?.CanWatch == true;
                case ListButton.Pin:
                case ListButton.EditNote:
                    return selected?.Info != null && !_isSlow;
                case ListButton.Delete:
                    return selected != null && !_isSlow;
                default:
                    return true;
            }
        }

        private void Press(ListButton button)
        {
            if (IsWatching || !Works(button))
                return;
            ReplayEntry selected = _list.Selected;
            switch (button)
            {
                case ListButton.Watch:
                    ViewerSession.Open(selected.Path);
                    break;
                case ListButton.Pin:
                    bool pin = !selected.Info.Pinned;
                    Change(selected, library => library.SetPinned(selected, pin), _list.Changed);
                    break;
                case ListButton.EditNote:
                    Type(selected);
                    break;
                case ListButton.Delete:
                    Ask(selected);
                    break;
                case ListButton.OpenFolder:
                    OpenFolder();
                    break;
                default:
                    Close();
                    break;
            }
        }

        /// <summary>One step back: the note, then the list. A question is the game's, and it closes that itself.</summary>
        private void Back()
        {
            if (!_steps.Take(Time.frameCount) || IsWatching || !IsOpen)
                return;
            if (_typing == null)
                Close();
            else if (!_isSavingNote)
                StopTyping();
        }

        private void Filter(ListFilter filter)
        {
            if (IsWatching)
                return;
            _list.Show(filter);
            _view.ShowFilter(filter);
            Show(false);
        }

        /// <summary>
        /// Other colours for the list or the viewer. All else stays as it is: what is selected, how far the list is scrolled and
        /// a note that is typed.
        /// </summary>
        private void Choose(ColourChoice of, ListPreset preset)
        {
            if (IsWatching)
                return;
            try
            {
                (of == ColourChoice.List ? Settings.ReplayListColors : Settings.ViewerColors).Value = preset;
            }
            catch (Exception e)
            {
                // The setting has changed, and only its file hasn't.
                Plugin.Log.LogWarning("The colors couldn't be saved: " + MessageTally.Causes(e));
            }
            Paint();
            LookBehind();
            ShowColours();
        }

        private void Click(ReplayRow row)
        {
            if (IsWatching || row.Entry == null)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool isSecond = _clicked == row.Entry.Path && now - _clickedAt < DoubleClick;
            _clicked = isSecond ? null : row.Entry.Path;
            _clickedAt = now;
            Select(row.Entry);
            // While a note is typed that one stays selected, and it isn't what was clicked.
            if (isSecond && ReferenceEquals(row.Entry, _list.Selected))
                Press(ListButton.Watch);
        }

        /// <summary>A controller's button was pressed on it.</summary>
        private void Watch(ReplayRow row)
        {
            // While a note is typed it is another row that would be watched.
            if (IsWatching || _typing != null || row.Entry == null)
                return;
            Select(row.Entry);
            Press(ListButton.Watch);
        }

        /// <summary>A controller has come to it.</summary>
        private void Reach(ReplayRow row)
        {
            if (IsWatching || row.Entry == null || ReferenceEquals(row.Entry, _list.Selected))
                return;
            if (_typing != null)
            {
                // It ends the note, which is for the row that is still selected. This one is next.
                Select(row.Entry);
                return;
            }
            _list.Select(row.Entry);
            _list.Reveal();
            _isFollowing = true;
            Say(null);
            Show(false);
        }

        private void Select(ReplayEntry entry)
        {
            if (_typing != null)
            {
                _next = entry.Path;
                return;
            }
            _list.Select(entry);
            Say(null);
            Show(false);
        }

        private void Turn(float notches)
        {
            if (IsWatching || _typing != null)
                return;
            // Some mice and drivers count a notch as more than one.
            _list.Roll(-Mathf.Clamp(notches, -1, 1) * RowsPerNotch * ListLook.RowStep);
            _isFollowing = false;
        }

        private void Drag(float value)
        {
            if (!IsWatching && _typing == null)
                _list.ScrollTo((1 - value) * _list.MostScroll);
            _isFollowing = false;
            Show(false);
        }

        private void BeginAtSelected()
        {
            ReplayRow row = _view.RowOf(_list.Selected);
            GameParts.BeginAt(_menu, row != null ? row : _view.Buttons[(int)ListButton.Back].Button);
        }

        // ---- the note ----

        private void Type(ReplayEntry entry)
        {
            if (_typing != null)
                return;
            _list.Reveal();
            Show(false);
            ReplayRow row = _view.RowOf(entry);
            if (row == null)
                return;
            _typing = entry.Path;
            _isSavingNote = false;
            _next = null;
            // Its row has to stay in view, also when the folder is read again meanwhile.
            _isFollowing = true;
            _note.Open(row, entry.Info.Note ?? "");
        }

        private void LookAtNote()
        {
            ReplayEntry entry = _list.Selected;
            // It has gone from the folder meanwhile.
            if (entry?.Info == null || entry.Path != _typing)
            {
                StopTyping();
                return;
            }
            if (_isSavingNote)
                return;
            switch (_note.Look())
            {
                case NoteField.Answer.Cancelled:
                    // The same press reaches the menu as well.
                    _steps.Block(Time.frameCount);
                    StopTyping();
                    break;
                case NoteField.Answer.Done:
                    // The field stays until it is saved, so that the old note doesn't show again in between.
                    if (!SaveTyped())
                        StopTyping();
                    break;
            }
        }

        /// <summary>Saves the note that is typed, also when that hasn't ended yet. False when there is nothing to save.</summary>
        private bool SaveTyped()
        {
            ReplayEntry entry = _list.Selected;
            if (_typing == null || _isSavingNote || entry?.Info == null || entry.Path != _typing)
                return false;
            _note.Stop();
            string typed = _note.Text;
            if (_note.Look() != NoteField.Answer.Done || typed == (entry.Info.Note ?? ""))
                return false;
            _isSavingNote = true;
            Change(entry, library => library.SetNote(entry, typed), _list.Changed, isNote: true);
            return true;
        }

        private void EndTyping()
        {
            _typing = null;
            _isSavingNote = false;
            _note.Close();
            if (_next != null)
                _list.SelectIfThere(_next);
            _next = null;
        }

        private void StopTyping()
        {
            EndTyping();
            Show(false);
        }

        // ---- deleting ----

        private void Ask(ReplayEntry entry)
        {
            _question = string.Format(Question, GameManager.RichTextNoParse(RowOf(entry).Deleting));
            _askedAt = Time.frameCount;
            // The first is the one that a controller begins on.
            FullScreenMessage.Show(new FullScreenMessage.MessageOptions(_question), new FullScreenMessage.ButtonEntry(KeepText, Keep, cancel: true),
                new FullScreenMessage.ButtonEntry(DeleteText, () => Delete(entry), useWarningColor: true));
            _lettering.Run();
        }

        private void Keep()
        {
            FullScreenMessage.Hide();
            WarningLetters.PutBack();
            _question = null;
            _steps.Block(Time.frameCount);
        }

        private void Delete(ReplayEntry entry)
        {
            Keep();
            if (this != null && IsOpen && !IsWatching)
                Change(entry, library => library.Delete(entry), () => _list.Remove(entry));
        }

        private void LookAtQuestion()
        {
            _letters.Run();
            // A press of Esc is for the message, whoever has put it there.
            if (FullScreenMessage.IsDisplayingAnyMessage)
            {
                _steps.Block(Time.frameCount);
                // The next keys are for the message, too.
                if (_typing != null)
                    _note.Stop();
            }
            else
                _question = null;
            Keyboard keys = Keyboard.current;
            if (_question != null && keys != null && Time.frameCount > _askedAt + 1 && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && IsOurs())
                Keep();
        }

        /// <summary>The game can have put another message in its place.</summary>
        private bool IsOurs()
        {
            foreach (TMPro.TMP_Text text in FullScreenMessage.Instance.GetComponentsInChildren<TMPro.TMP_Text>())
                if (text.text == _question)
                    return true;
            return false;
        }

        // ---- the files ----

        private static void OpenFolder() =>
            _work.Do(() => Directory.CreateDirectory(Recorder.Folder).FullName, (folder, problem) =>
            {
                if (problem != null)
                    Tell(problem, ReplayFormatException.NoFolder);
                else
                    Application.OpenURL(folder);
            });

        private static void Scan()
        {
            if (_scanning != null)
                return;
            _scanning = Time.realtimeSinceStartupAsDouble;
            _work.Do(() => new ReplayLibrary(Recorder.Folder).Scan(), (all, problem) =>
            {
                _scanning = null;
                if (!IsOpen)
                    return;
                bool isFirst = !_open._hasList;
                if (problem == null)
                    _list.Fill(all);
                else
                {
                    Tell(problem, ReplayFormatException.NoFolder);
                    _list.CantBeRead();
                }
                _open._hasList = true;
                Refresh(isFirst);
            });
        }

        /// <summary>
        /// Changes a file, once the changes before it are done. What the list says of it comes from the file then.
        /// </summary>
        private static void Change(ReplayEntry entry, Action<ReplayLibrary> work, Action done, bool isNote = false)
        {
            _changes.Enqueue(() => _work.Do(() =>
            {
                work(new ReplayLibrary(Recorder.Folder));
                return true;
            }, (_, problem) => Changed(entry, done, isNote, problem)));
            if (_changing == null)
                ChangeNext();
        }

        private static void ChangeNext()
        {
            _changing = _changes.Count > 0 ? Time.realtimeSinceStartupAsDouble : (double?)null;
            if (_changing != null)
                _changes.Dequeue()();
        }

        private static void Changed(ReplayEntry entry, Action done, bool isNote, Exception problem)
        {
            if (problem == null)
                Say(null);
            else
                Tell(problem, ReplayFormatException.CantChange);
            // It went wrong because the folder isn't as it was, or it was read again meanwhile.
            bool isOther = problem is ReplayFormatException known && (known.Message == ReplayFormatException.Readable || known.Message == ReplayFormatException.Replaced || known.Message == ReplayFormatException.Gone);
            bool isListed = _list.Has(entry);
            try
            {
                if (problem == null)
                    done();
                else
                    _list.Changed();
            }
            finally
            {
                // Only now, as the list goes by what the entries say, and those are changed in the background.
                ChangeNext();
            }
            if (!IsOpen)
                return;
            if (isNote && _open._isSavingNote)
                _open.EndTyping();
            _open._isFollowing = true;
            Refresh();
            if (isOther || !isListed)
                Scan();
        }

        /// <param name="isFirst">There were no rows before, so a controller had to begin elsewhere.</param>
        private static void Refresh(bool isFirst = false)
        {
            ReplayListView view = _open._view;
            if (_open._isFollowing)
                _list.Reveal();
            _open.Show(true);
            GameParts.Follow(_open._menu, part => part is ReplayRow || isFirst && ReferenceEquals(part, view.Buttons[(int)ListButton.Back].Button), view.RowOf(_list.Selected));
            _open.BeginAtSelected();
        }

        private static void Tell(Exception problem, string otherwise)
        {
            Plugin.Log.LogWarning("Replay list: " + MessageTally.Causes(problem));
            string line = ReplayReader.InWords(problem, otherwise).Message;
            if (IsOpen)
                Say(line);
            else
                Notices.Show(line);
        }

        /// <summary>One sentence at the bottom of the list, until something else happens there.</summary>
        private static void Say(string line)
        {
            if (IsOpen)
                _open._view.Line = line;
        }
    }
}
