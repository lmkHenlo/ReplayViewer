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
        private static ReplayListScreen _open;
        private static string _gameVersion;

        /// <summary>Since when the folder is being read, and since when a file is being changed. Null when none is.</summary>
        private static double? _scanning, _changing;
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
        private Dictionary<string, HoleData> _holes;
        private Vector2 _size;
        private bool _hasList, _isSlow, _isFollowing;
        /// <summary>The path of the replay whose note is typed. Null when none is.</summary>
        private string _typing;
        private bool _isSavingNote;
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
            if (!isLost && (LoadingScreen.IsVisible || !MenuButton.IsMenuOnTop))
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
            _open = null;
            if (screen == null)
                return;
            screen.SetActive(false);
            Destroy(screen);
        }

        private void Begin(string message, bool isBack)
        {
            _pictures = new GuardedStep(GameAccess.ListPictures, FindPicture);
            _holes = GameHoles.ById();
            _gameVersion ??= GameVersionLabel.GetVersion();
            _view = new ReplayListView(transform, Filter, Press, row =>
            {
                row.Clicked = Click;
                row.Submitted = Watch;
                GameParts.WhenReached(row, () => Reach(row));
            });
            _view.Bar.onValueChanged.AddListener(Drag);
            _view.Wheel.Turned = Turn;
            _view.Kept = RowLook.Kept(Settings.ReplaysToKeep.Value);
            _view.Line = message;
            _note = new NoteField(transform);
            _menu = gameObject.AddComponent<MenuNavigation>();
            _menu.OnExitEvent += Back;
            // The button that opened it may still be pressed.
            _steps.Block(Time.frameCount);
            gameObject.SetActive(true);
            _open = this;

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
                _open = null;
        }

        private void Close() => Remove(gameObject);

        /// <summary>The list goes, and can be opened again.</summary>
        private static void Fail(Exception e)
        {
            Plugin.Log.LogError($"The replay list failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            Notices.Show(Failed);
            if (IsOpen)
                _open.Close();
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
                Show(true);
            }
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

        /// <param name="anew">What the replays say can have changed.</param>
        private void Show(bool anew)
        {
            _view.ShowLines(_list, LookOf, anew);
            _view.Empty = _list.Empty == null ? null : _hasList ? _list.Empty : _isSlow ? Looking : null;
            foreach (ListButton button in ButtonsInOrder)
                _view.ShowButton(button, Works(button));
            _view.Buttons[(int)ListButton.Pin].Text = _list.Selected?.Info?.Pinned == true ? "Unpin" : "Pin";
            if (_typing != null)
                _note.MoveTo(_view.RowOf(_list.Selected));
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
                    return selected != null && !_isSlow && RowOf(selected).CanWatch;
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
                EndTyping();
        }

        private void Filter(ListFilter filter)
        {
            if (IsWatching)
                return;
            _list.Show(filter);
            _view.ShowFilter(filter);
            Show(false);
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
            if (isSecond)
                Press(ListButton.Watch);
        }

        /// <summary>A controller's button was pressed on it.</summary>
        private void Watch(ReplayRow row)
        {
            if (IsWatching || row.Entry == null)
                return;
            Select(row.Entry);
            Press(ListButton.Watch);
        }

        /// <summary>A controller has come to it.</summary>
        private void Reach(ReplayRow row)
        {
            if (IsWatching || row.Entry == null || ReferenceEquals(row.Entry, _list.Selected))
                return;
            _list.Select(row.Entry);
            _list.Reveal();
            _isFollowing = true;
            Say(null);
            Show(false);
        }

        private void Select(ReplayEntry entry)
        {
            if (_typing != null)
                return;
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
            _note.Open(row, entry.Info.Note ?? "");
        }

        private void LookAtNote()
        {
            ReplayEntry entry = _list.Selected;
            // It has gone from the folder meanwhile.
            if (entry?.Info == null || entry.Path != _typing)
            {
                EndTyping();
                return;
            }
            if (_isSavingNote)
                return;
            switch (_note.Look())
            {
                case NoteField.Answer.Cancelled:
                    // The same press reaches the menu as well.
                    _steps.Block(Time.frameCount);
                    EndTyping();
                    break;
                case NoteField.Answer.Done:
                    string typed = _note.Text;
                    if (typed == (entry.Info.Note ?? ""))
                        EndTyping();
                    else
                        // The field stays until it is saved, so that the old note doesn't show again in between.
                        _isSavingNote = Change(entry, library => library.SetNote(entry, typed), _list.Changed);
                    break;
            }
        }

        private void EndTyping()
        {
            _typing = null;
            _isSavingNote = false;
            _note.Close();
        }

        // ---- deleting ----

        private void Ask(ReplayEntry entry)
        {
            _question = string.Format(Question, GameManager.RichTextNoParse(RowOf(entry).Deleting));
            _askedAt = Time.frameCount;
            // The first is the one that a controller begins on.
            FullScreenMessage.Show(new FullScreenMessage.MessageOptions(_question), new FullScreenMessage.ButtonEntry(KeepText, Keep, cancel: true),
                new FullScreenMessage.ButtonEntry(DeleteText, () => Delete(entry), useWarningColor: true));
        }

        private void Keep()
        {
            FullScreenMessage.Hide();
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
            // A press of Esc is for the message, whoever has put it there.
            if (FullScreenMessage.IsDisplayingAnyMessage)
                _steps.Block(Time.frameCount);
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
                if (problem != null)
                    Tell(problem, ReplayFormatException.NoFolder);
                _list.Fill(all ?? new List<ReplayEntry>());
                _open._hasList = true;
                Refresh();
            });
        }

        /// <summary>Changes a file, unless another is being changed still. What the list says of it comes from the file then.</summary>
        private static bool Change(ReplayEntry entry, Action<ReplayLibrary> work, Action done)
        {
            if (_changing != null)
                return false;
            _changing = Time.realtimeSinceStartupAsDouble;
            _work.Do(() =>
            {
                work(new ReplayLibrary(Recorder.Folder));
                return true;
            }, (_, problem) =>
            {
                _changing = null;
                if (problem == null)
                    Say(null);
                else
                    Tell(problem, ReplayFormatException.CantChange);
                // It went wrong because the folder isn't as it was, or it was read again meanwhile.
                bool isOther = problem is ReplayFormatException known && (known.Message == ReplayFormatException.Readable || known.Message == ReplayFormatException.Replaced || known.Message == ReplayFormatException.Gone);
                bool isListed = _list.Has(entry);
                if (problem == null)
                    done();
                else
                    _list.Changed();
                if (_open != null && _open._isSavingNote)
                    _open.EndTyping();
                if (IsOpen)
                {
                    _open._isFollowing = true;
                    Refresh();
                }
                if (IsOpen && (isOther || !isListed))
                    Scan();
            });
            return true;
        }

        private static void Refresh()
        {
            if (_open._isFollowing)
                _list.Reveal();
            _open.Show(true);
            GameParts.Follow(_open._menu, part => part is ReplayRow, _open._view.RowOf(_list.Selected));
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
