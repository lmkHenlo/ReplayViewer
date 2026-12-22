using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ReplayViewer
{
    /// <summary>
    /// A replay that is open: it goes from the main menu into a recorded hole with no match running, plays it and the
    /// ones after it, and goes back to the menu. It exists only while a replay is open.
    /// <para>All that takes longer than a frame is stepped here, once per <see cref="Update"/> and inside a try, so that
    /// nothing can go wrong unnoticed and leave the player behind the loading screen.</para>
    /// </summary>
    internal sealed class ViewerSession : MonoBehaviour
    {
        // In seconds. The first is several times what the loading screen takes.
        private const float LongestFade = 5, LongestMenuLoad = 60, LongestMenuStart = 20;
        /// <summary>The most a frame moves the replay on, so that a hitch doesn't skip anything.</summary>
        private const float LongestFrame = 0.1f;

        private const string NotHere = "Replays can't be played in this version of the game.";
        private const string InAMatch = "Leave the match first.";
        private const string NotNow = "Try again in a moment.";
        private const string NoHoles = "None of this replay's holes are in this version of the game.";
        private const string NoSuchHole = "This hole isn't in this version of the game.";
        private const string PartsLost = "Parts of this hole are damaged and can't be shown.";
        private const string EndsEarly = "This replay ends early: the file wasn't finished.";
        private const string MatchBegan = "This replay was closed because a match began.";
        private const string Failed = "This replay was closed because of an error. Details are in the log.";
        private const string NoMenu = "The main menu didn't come back. Please restart the game.";

        /// <summary>Null when no replay is open.</summary>
        internal static ViewerSession Current { get; private set; }

        /// <summary>One for all holes, so that how it plays carries over from one to the next.</summary>
        internal readonly Transport Clock = new Transport();

        private readonly SessionFlow _flow = new SessionFlow();
        private readonly HoleStage _stage = new HoleStage();
        private OpenReplay _replay;
        private SteppedWork _work;
        private string _name, _menuScene;
        /// <summary>For each hole of the replay. Null until the file is open.</summary>
        private bool[] _playable;
        /// <summary>Holes this version of the game doesn't have.</summary>
        private int _missing;
        /// <summary>What to tell the player once the menu is back.</summary>
        private string _message;
        private bool _leftMenu, _leaving, _invited, _hasShown;

        /// <summary>The hole that is shown, or null.</summary>
        internal HoleTimeline Hole { get; private set; }

        /// <summary>The replay's number of that hole, from 0.</summary>
        internal int HoleNumber { get; private set; }

        /// <summary>A hole is up and its clock is set. The loading screen is still there.</summary>
        internal event Action HoleShown;

        /// <summary>The menu is up again, or still, and what happens there is the game's business.</summary>
        internal bool IsBackInMenu => _flow.State == State.Closing && SingletonBehaviour<MainMenu>.HasInstance;

        private static bool InMatch => NetworkClient.active || NetworkServer.active;

        /// <summary>Opens a replay from the main menu, or says why not.</summary>
        internal static void Open(string path)
        {
            if (Current is object)
                return;
            string refusal = GameAccess.Works(GameAccess.Playback) ? Refusal() : NotHere;
            if (refusal == null)
                Plugin.Home.AddComponent<ViewerSession>().Begin(path);
            else if (refusal != "")
                Notices.Say(refusal);
        }

        /// <summary>
        /// Why no replay can be opened now. Null when one can, and empty when the player sees why: this isn't the menu, or
        /// there is a message to answer first.
        /// </summary>
        private static string Refusal()
        {
            if (InMatch)
                return InAMatch;
            InputMode input = InputManager.CurrentModeMask;
            if (!SingletonBehaviour<MainMenu>.HasInstance || (input & InputMode.FullScreenMessage) != 0)
                return "";
            if ((input & InputMode.ForceDisabled) != 0 || LoadingScreen.IsVisible || LoadingScreen.IsFadingScreenIn || LoadingScreen.IsFadingScreenOut)
                return NotNow;
            if (GameManager.AllCourses == null || GameManager.AllCourses.allHoles.Count == 0)
                return NotNow;
            // Without the menu's scene there would be no way back.
            if (NetworkManager.singleton == null || string.IsNullOrWhiteSpace(NetworkManager.singleton.offlineScene))
                return NotNow;
            return null;
        }

        private void Begin(string path)
        {
            Current = this;
            _replay = new OpenReplay(path);
            _name = Path.GetFileName(path);
            _menuScene = NetworkManager.singleton.offlineScene;
            // Which hole is first is known once the file is open.
            _flow.Open(0, 0);
            GamePatches.Watch();
        }

        /// <summary>
        /// Goes to a time, in ticks, of another hole of the replay; one that can't be played is left alone. While
        /// something is loading, the last request wins.
        /// </summary>
        internal void GoTo(int hole, double time)
        {
            if (_playable != null && hole >= 0 && hole < _playable.Length && _playable[hole])
                _flow.GoTo(hole, time);
        }

        /// <summary>Goes back to the menu, as soon as what is loading has ended.</summary>
        /// <param name="message">Shown there. The first one wins.</param>
        internal void Close(string message = null)
        {
            if (message != null && _message == null)
            {
                Plugin.Log.LogInfo($"{_name}: {message}");
                _message = message;
            }
            _flow.Close();
        }

        /// <summary>Closes the replay so that the game can join a lobby, whose address waits for the menu.</summary>
        internal void CloseForInvite()
        {
            _invited = true;
            Close();
        }

        /// <summary>For stepped work: waits until something is so, but no longer than this many seconds of real time.</summary>
        internal static IEnumerator Until(Func<bool> done, float seconds)
        {
            double end = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < end)
                yield return null;
        }

        private void Update()
        {
            try
            {
                if (!_leaving && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    Close();
                _work ??= NextWork();
                if (_work != null)
                {
                    if (!_work.Step())
                        _work = null;
                }
                else if (_flow.State == State.Showing)
                    Play();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void LateUpdate()
        {
            if (_flow.State != State.Showing)
                return;
            try
            {
                MoveCamera();
                _stage.MoveWind();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>The plugin goes while a replay is open, or the session has ended already.</summary>
        private void OnDestroy()
        {
            _work?.Dispose();
            LetGoOfFile();
        }

        private SteppedWork NextWork()
        {
            switch (_flow.State)
            {
                case State.Loading:
                    return new SteppedWork(_playable == null ? OpenFile() : LoadWanted());
                case State.Closing:
                    _leaving = true;
                    return new SteppedWork(Leave());
                default:
                    return null;
            }
        }

        private void Play()
        {
            if (InMatch)
            {
                Close(MatchBegan);
                return;
            }
            // Not ours: the game is on its way somewhere else, and without a match it may get no further than its loading
            // screen.
            if (LoadingScreen.IsVisible)
            {
                Close();
                return;
            }
            if (Clock.Advance(Math.Min(Time.unscaledDeltaTime, LongestFrame)) == Edge.None)
                return;
            int? next = HoleOrder.Next(HoleNumber, Clock.Reverse, _playable);
            if (next == null)
                Clock.Playing = false;
            else
                GoTo(next.Value, Clock.Reverse ? double.MaxValue : 0);
        }

        /// <summary>Your view as it was recorded. With nothing recorded, the camera stays where it is.</summary>
        private void MoveCamera()
        {
            if (Hole.Camera.Count == 0)
                return;
            Hole.Camera.At((int)Clock.Time, out CameraPose view);
            _stage.Camera.transform.SetPositionAndRotation(view.P, view.R);
            // The file can say anything.
            _stage.Camera.fieldOfView = Mathf.Clamp(view.Fov, 1, 179);
        }

        private IEnumerator OpenFile()
        {
            LoadingScreen.Show();
            Task opening = _replay.Open();
            while (!opening.IsCompleted && !_flow.Stale)
                yield return null;
            if (_flow.Stale)
            {
                _flow.Loaded();
                yield break;
            }
            try
            {
                opening.GetAwaiter().GetResult();
                FindHoles();
            }
            catch (ReplayFormatException e)
            {
                _message ??= Why(e);
                _flow.Missed();
            }
        }

        /// <summary>Works out which holes can be played and asks for the first.</summary>
        private void FindHoles()
        {
            var holes = _replay.Info.Holes;
            _playable = new bool[holes.Count];
            for (int i = 0; i < holes.Count; i++)
            {
                if (GameHoles.Find(holes[i].Guid) == null)
                    _missing++;
                else
                    _playable[i] = _replay.Holes.Exists(h => h.Hole == i && h.Chunks.Exists(c => c.Type == ChunkType.HoleStart));
            }
            int first = Array.IndexOf(_playable, true);
            if (first < 0)
                throw new ReplayFormatException(holes.Count > 0 && _missing == holes.Count ? NoHoles : ReplayFormatException.Damaged);
            _flow.GoTo(first, 0);
        }

        /// <summary>
        /// Loads the hole that is wanted until there is one to show or the replay closes. A hole is unpacked before
        /// anything is taken down for it, so one that can't be costs nothing.
        /// </summary>
        private IEnumerator LoadWanted()
        {
            LoadingScreen.Show();
            // The hole whose scene was put up last, until it is shown.
            HoleTimeline up = null;
            int number = 0;
            double time = 0;
            bool missed = false;
            while (_flow.State == State.Loading)
            {
                int wanted = _flow.Wanted.Value.Hole;
                Task<HoleTimeline> unpacking = null;
                while (!_flow.Stale && (unpacking == null || !unpacking.IsCompleted))
                    // One that isn't wanted any more can still be unpacking.
                    if (unpacking == null && !_replay.Busy)
                        unpacking = _replay.Unpack(wanted);
                    else
                        yield return null;
                yield return Until(() => _flow.Stale || !LoadingScreen.IsFadingScreenIn, LongestFade);
                if (_flow.Stale)
                {
                    _flow.Loaded();
                    continue;
                }

                HoleTimeline hole;
                try
                {
                    hole = unpacking.GetAwaiter().GetResult();
                    if (GameHoles.Find(hole.Info.Guid) == null)
                        throw new ReplayFormatException(NoSuchHole);
                }
                catch (ReplayFormatException e)
                {
                    missed = true;
                    _playable[wanted] = false;
                    // With no hole to go back to, the next one is tried, unless another has been asked for.
                    int? next = _hasShown || _flow.Stale ? null : HoleOrder.Next(wanted, false, _playable);
                    if (next != null)
                        _flow.GoTo(next.Value, 0);
                    _flow.Missed();
                    if (_flow.State == State.Closing)
                        _message ??= Why(e);
                    else
                        Notices.Show(Why(e));
                    continue;
                }
                if (InMatch)
                {
                    Close(MatchBegan);
                    _flow.Missed();
                    continue;
                }

                LetGo();
                _leftMenu = true;
                missed = false;
                yield return _stage.Load(hole.Info);
                up = hole;
                number = wanted;
                // The time that is wanted now can be one in another hole.
                time = _flow.Stale ? 0 : _flow.Wanted.Value.Time;
                _flow.Loaded();
            }
            if (_flow.State != State.Showing)
                yield break;
            if (up != null)
                Show(up, number, time);
            if (missed)
                Clock.Playing = false;
            LoadingScreen.Hide();
        }

        private void Show(HoleTimeline hole, int number, double time)
        {
            Hole = hole;
            HoleNumber = number;
            Clock.Length = hole.Length;
            Clock.Seek(time);
            HoleShown?.Invoke();
            if (hole.LostBlocks > 0)
                Notices.Say(PartsLost);
            if (_hasShown)
                return;
            _hasShown = true;
            if (_missing > 0)
                Notices.Say(_missing == 1 ? "1 hole of this replay isn't in this version of the game." : _missing + " holes of this replay aren't in this version of the game.");
            if (_replay.CutOff)
                Notices.Say(EndsEarly);
        }

        private void LetGo()
        {
            Hole = null;
            _stage.Unload();
        }

        /// <summary>
        /// Goes back to the menu. Each step is on its own: whatever goes wrong, nobody is left behind the loading screen.
        /// </summary>
        private IEnumerator Leave()
        {
            if (_leftMenu && !InMatch)
            {
                LoadingScreen.Show();
                yield return Until(() => !LoadingScreen.IsFadingScreenIn, LongestFade);
            }
            Try("letting go of the hole", LetGo);
            // A match that has begun loads a scene of its own, and takes the loading screen away when that is there.
            if (InMatch)
            {
                End();
                yield break;
            }
            if (_leftMenu)
                yield return LoadMenu();
            LoadingScreen.Hide();
            // When the menu joins a lobby right away, the loading screen can come back before it has gone.
            yield return Until(() => LoadingScreen.IsVisible || !LoadingScreen.IsFadingScreenOut, LongestFade);
            End();
        }

        private IEnumerator LoadMenu()
        {
            AsyncOperation loading = null;
            Try("loading the main menu", () => loading = SceneManager.LoadSceneAsync(_menuScene));
            if (loading != null)
                yield return Until(() => loading.isDone && SingletonBehaviour<MainMenu>.HasInstance, LongestMenuLoad);
            if (!SingletonBehaviour<MainMenu>.HasInstance)
            {
                Plugin.Log.LogError("The main menu didn't load. Trying another way.");
                Try("loading the main menu at once", LoadMenuAtOnce);
                yield return Until(() => SingletonBehaviour<MainMenu>.HasInstance, LongestMenuLoad);
            }
            if (SingletonBehaviour<MainMenu>.HasInstance)
                // The menu does this itself once it is ready.
                yield return Until(() => !LoadingScreen.IsVisible, LongestMenuStart);
            else
                Notices.Say(NoMenu);
        }

        private void LoadMenuAtOnce() => SceneManager.LoadScene(_menuScene);

        private void End()
        {
            LetGoOfFile();
            _flow.Gone();
            Destroy(this);
            if (_message != null)
                Notices.Show(_message);
            if (_invited && !_leftMenu)
                Try("joining from the invite", GamePatches.Join);
        }

        private void LetGoOfFile()
        {
            // By now another replay can be open.
            if (ReferenceEquals(Current, this))
                Current = null;
            _replay?.Dispose();
        }

        private void Fail(Exception e)
        {
            Plugin.Log.LogError($"{_name} was closed because of an error ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _work = null;
            _message ??= Failed;
            if (_leaving)
            {
                // Closing itself failed. This is all that is left to try.
                if (_leftMenu && !InMatch && !SingletonBehaviour<MainMenu>.HasInstance)
                    Try("loading the main menu at once", LoadMenuAtOnce);
                // In a match the loading screen is the game's.
                if (!InMatch)
                    LoadingScreen.Hide();
                End();
                return;
            }
            _flow.Close();
            // What was being loaded won't come any more.
            _flow.Missed();
        }

        /// <summary>One step of closing: when it fails, the next ones are still taken.</summary>
        private static void Try(string what, Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Closing a replay: {what} failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            }
        }

        /// <summary>What to tell the player about a file. The log gets the cause as well.</summary>
        private string Why(ReplayFormatException e)
        {
            Plugin.Log.LogWarning($"{_name}: {e.Message}" + (e.InnerException == null ? "" : $" ({e.InnerException.GetType().Name}: {e.InnerException.Message})"));
            return e.Message;
        }
    }
}
