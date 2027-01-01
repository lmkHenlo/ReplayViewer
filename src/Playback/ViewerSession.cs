using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Mirror;
using UnityEngine;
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
        internal const string NotNow = "Try again in a moment.";
        private const string NoHoles = "None of this replay's holes are in this version of the game.";
        private const string NoSuchHole = "This hole isn't in this version of the game.";
        private const string EndsBefore = "This hole is too long to show all of it, so its end is missing here.";
        private const string PartsLost = "Parts of this hole are damaged and can't be shown.";
        private const string NoSounds = "No sound was saved with this replay.";
        private const string EndsEarly = "This replay ends early: the file wasn't finished.";
        private const string MatchBegan = "This replay was closed because a match began.";
        private const string Failed = "This replay was closed because of an error. Details are in the log.";
        private const string NoPlayers = "Players and balls can't be shown in this hole.";
        private const string NoThings = "The other objects of this hole can't be shown.";
        private const string NoMoreEvents = "No more events in this hole.", NoEvents = "This hole has no saved events.";
        // In the list of events, beside the name of a hole.
        private const string NotInThisVersion = "Not in this game version", NotReadable = "Damaged";
        private const string NoMenu = "The main menu didn't come back. Please restart the game.";

        /// <summary>One of the kinds of things that are put on a hole. One that fails doesn't take another along.</summary>
        private sealed class OnStage
        {
            /// <summary>What the log and the report call it, and what the player is told when it fails.</summary>
            internal string Feature, Failure;
            internal Func<HoleTimeline, StagePart> Make;
            /// <summary>The one on the hole whose scene is up. Null when it can't be shown.</summary>
            internal StagePart Now;
        }

        /// <summary>Null when no replay is open.</summary>
        internal static ViewerSession Current { get; private set; }

        /// <summary>One for all holes, so that how it plays carries over from one to the next.</summary>
        internal readonly Transport Clock = new Transport();

        private readonly SessionFlow _flow = new SessionFlow();
        private readonly HoleStage _stage = new HoleStage();
        /// <summary>In the order they are made and moved.</summary>
        private OnStage[] _onStage;
        /// <summary>What the particles of all of them share. Null while no hole is there.</summary>
        private EffectPlayer _effects;
        /// <summary>What is on the display. Null while no hole is shown.</summary>
        private ScreenView _screen;
        /// <summary>What the parts on the hole know of <see cref="View"/>.</summary>
        private readonly ShownView _shownView = new ShownView();
        /// <summary>What it looks like under water. Null when this version of the game can't show it.</summary>
        private GuardedStep _surface;
        /// <summary>One for all holes, so that the next one's copies are there sooner. It goes on without sound when that fails.</summary>
        private ReplaySounds _sounds;
        /// <summary>What happened in the hole that is shown.</summary>
        private EventList _events;
        /// <summary>What was said last about going to an event.</summary>
        private string _eventLine;
        /// <summary>Another hole was asked for before all of them were there.</summary>
        private bool _cutShort;
        private OpenReplay _replay;
        private SteppedWork _work;
        private ViewerPanels _panels;
        /// <summary>
        /// The time that this frame shows. Everything goes by this one, as the clock can be moved in the middle of a frame.
        /// </summary>
        private int _time;
        /// <summary>For the check report: what this mod did in this frame, by the <see cref="Stopwatch"/>, and whether it played.</summary>
        private long _moving, _finishing, _all;
        private bool _played;
        private string _name, _menuScene;
        /// <summary>For each hole of the replay. Null until the file is open.</summary>
        private bool[] _playable;
        /// <summary>Holes this version of the game doesn't have.</summary>
        private int _missing;
        /// <summary>What to tell the player once the menu is back.</summary>
        private string _message;
        private bool _leftMenu, _leaving, _invited, _hasShown;
        /// <summary>Finishing a frame of the hole has failed, and the replay is closing for it.</summary>
        private bool _cantFinish;
        /// <summary>The report's part about the hole that was loaded last. Null when reports are off.</summary>
        private WatchedHole _watched;

        /// <summary>The hole that is shown, or null.</summary>
        internal HoleTimeline Hole { get; private set; }

        /// <summary>The camera of that hole, and whose view it shows.</summary>
        internal ViewerCamera View { get; private set; }

        /// <summary>That of the hole before, which goes on in the next. Null in the first.</summary>
        private LastView _before;

        internal ViewerKeys Keys { get; private set; }

        /// <summary>The players' portraits. One for all holes, so that the next doesn't make them again.</summary>
        internal GolferPictures Golfers { get; private set; }

        /// <summary>One for all holes, like the clock.</summary>
        internal readonly WhatShows Shows = new WhatShows();

        /// <summary>The replay's number of that hole, from 0.</summary>
        internal int HoleNumber { get; private set; }

        /// <summary>The time that this frame shows, in ticks.</summary>
        internal int ShownTime => _time;

        /// <summary>What happened in that hole.</summary>
        internal EventList Events => _events;

        /// <summary>All holes of the replay, and what is known of the events of each. Null until the file is open.</summary>
        internal List<HoleSummary> Holes => _replay.Info.Holes;
        internal EventBook Book { get; private set; }

        /// <summary>In a few words why a hole can't be played. Null when it can.</summary>
        internal string WhyNot(int hole) => _playable[hole] ? null : GameHoles.Find(Holes[hole].Guid) == null ? NotInThisVersion : NotReadable;

        /// <summary>Writes the check report. Null when reports are off.</summary>
        internal WatchReporter Reporter { get; private set; }

        /// <summary>A hole is there to be watched, and nothing is loading.</summary>
        internal bool IsShowing => _flow.State == State.Showing && Hole != null;

        /// <summary>The clock stands still, whatever it says itself: its time is being picked by hand.</summary>
        internal bool ClockHeld;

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
        internal static string Refusal()
        {
            if (InMatch)
                return InAMatch;
            InputMode input = InputManager.CurrentModeMask;
            if (!SingletonBehaviour<MainMenu>.HasInstance || (input & InputMode.FullScreenMessage) != 0)
                return "";
            if ((input & InputMode.ForceDisabled) != 0 || LoadingScreen.IsVisible || LoadingScreen.IsFadingScreenIn || LoadingScreen.IsFadingScreenOut)
                return NotNow;
            if (!GameHoles.AreKnown)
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
            Notices.NewReplay();
            Shows.Begin(Settings.StartWithEventList.Value);
            Reporter = WatchReporter.Begin(_name);
            Golfers = new GolferPictures(Reporter?.Report);
            _sounds = new ReplaySounds(Reporter == null ? null : (Action<string>)Reporter.Report.Off);
            if (Reporter != null)
                Reporter.Report.Sound = _sounds.Lines;
            _onStage = new[]
            {
                new OnStage { Feature = GameAccess.ShowPlayers, Failure = NoPlayers, Make = hole => new Cast(hole, _effects, _shownView, () => _flow.Stale, Reporter, _watched, Golfers, () => _stage.Camera) },
                new OnStage { Feature = GameAccess.ShowObjects, Failure = NoThings, Make = hole => new Things(hole, _effects, _shownView, ChestOf, () => _flow.Stale, Reporter, _watched) },
            };
            _panels = new ViewerPanels(this);
            Keys = new ViewerKeys(this, _panels);
            // Which hole is first is known once the file is open.
            _flow.Open(0, 0);
            GamePatches.Watch();
        }

        /// <summary>
        /// Goes to a time, in ticks, of another hole of the replay; one that can't be played is left alone. While
        /// something is loading, the last request wins.
        /// </summary>
        /// <param name="player">The id of who is to be watched there, if they show at that time. 0 for whoever is watched now.</param>
        internal void GoTo(int hole, double time, int player = 0)
        {
            if (_playable != null && hole >= 0 && hole < _playable.Length && _playable[hole])
                _flow.GoTo(hole, time, player);
        }

        /// <summary>
        /// Goes to one event of any hole, early enough to see it coming in the direction it plays, and watches who did it.
        /// </summary>
        /// <param name="events">The hole's.</param>
        internal void GoToEvent(int hole, EventList events, int number) => GoToAny(hole, events.Landing(events.All[number], Clock), EventView.WhoOf(events.All[number]));

        /// <summary>Goes to where a hole starts. Playing backward, that is a little later, or it would be left again at once.</summary>
        internal void GoToStart(int hole) => GoToAny(hole, Clock.Reverse && Clock.Playing ? EventList.Early : 0);

        private void GoToAny(int hole, int time, int player = 0)
        {
            if (hole == HoleNumber && IsShowing)
            {
                Clock.Seek(time);
                View.WatchNext(player);
            }
            else
                GoTo(hole, time, player);
        }

        /// <summary>
        /// Goes to the next event of this hole, or to the one before, early enough to see it coming in the direction it plays,
        /// watches who did it and says what it is. It goes on playing or waiting as it did. For while a hole is showing.
        /// </summary>
        internal void GoToEvent(bool before)
        {
            EventPlace place = before ? _events.Previous(Clock) : _events.Next(Clock);
            if (place != null)
                GoToAny(HoleNumber, place.Landing, EventView.WhoOf(place.First));
            string line = place != null ? EventWords.Line(place, NameOf) : _events.IsBare ? NoEvents : NoMoreEvents;
            Notices.ShowInstead(_eventLine, line);
            _eventLine = line;
        }

        private string NameOf(int player) => Hole.Info.Players.Find(record => record.Id == player)?.Name;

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
            _played = false;
            long from = Now();
            try
            {
                if (ViewerKeys.IsElsewhere)
                    Shows.Block(Time.frameCount);
                _sounds.Step();
                ViewerKeys.Follow();
                // A key that is pressed for an action in the options doesn't lead back, whatever it does otherwise.
                if (!_leaving && !(IsShowing && _panels.IsWaiting) && ViewerKeys.IsBackPressed(IsShowing && Shows.HasOptions))
                    StepBack();
                _work ??= NextWork();
                if (_work != null)
                {
                    if (!_work.Step())
                        _work = null;
                }
                else if (_flow.State == State.Showing)
                    Play();
                if (!IsShowing)
                {
                    // A match that begins needs the pointer now, not once the hole has loaded.
                    Keys.Rest(_flow.IsChangingHole && !InMatch);
                    _panels.Rest();
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
            _all = Now() - from;
        }

        /// <summary>One step back: out of a menu or a question, the clean view or the options, to panels that have no key, or to the list of replays.</summary>
        internal void StepBack()
        {
            // Behind the loading screen, or once they have failed, nobody would see that they are back.
            bool canShow = IsShowing && _panels.CanShow;
            BackStep step = Shows.Back(_panels.HasSomethingOpen, Settings.Panels.HasKey || !canShow, Time.frameCount, canShow);
            if (step != BackStep.None)
                ViewerKeys.UseUpBack();
            switch (step)
            {
                case BackStep.Menu:
                    _panels.CloseWhatIsOpen();
                    break;
                case BackStep.CleanView:
                    Notices.Release();
                    break;
                case BackStep.Panels:
                    Keys.PanelsAreBack();
                    break;
                case BackStep.Replay:
                    Close();
                    break;
            }
        }

        /// <summary>No sound is played, in any replay, until somebody turns it on again or the game closes.</summary>
        internal static bool IsMuted { get; private set; }

        /// <summary>The hole that is shown has sounds. True as long as none is.</summary>
        internal bool HasSounds { get; private set; } = true;

        /// <summary>
        /// Not in a replay without sounds, where nobody would see it. The speaker in the bar shows which it is. Without the bar a line
        /// says so, in the clean view at its end, or a video could end up silent without anybody noticing.
        /// </summary>
        internal void ToggleMute()
        {
            if (!HasSounds)
                return;
            IsMuted = !IsMuted;
            if (Shows.HasPanels)
                return;
            string key = Settings.Mute.Hint, off = key == "" ? "The sound is off." : $"The sound is off. {key} brings it back.";
            const string On = "The sound is on.";
            Notices.ShowInstead(IsMuted ? On : off, IsMuted ? off : On);
        }

        /// <summary>Begins the clean recording view or ends it. Lines that come up during it wait for its end.</summary>
        internal void ToggleClean()
        {
            if (!Shows.ToggleClean(Time.frameCount))
                return;
            if (Shows.IsClean)
                Notices.Hold();
            else
                Notices.Release();
        }

        /// <summary>Opens the options window or closes it.</summary>
        internal void ToggleOptions() => _panels.ToggleOptions();

        /// <summary>The replay is over, however it came to that. What was held back can be read in the menu.</summary>
        private void EndClean()
        {
            Shows.End();
            Notices.Release();
        }

        /// <summary>
        /// For as long as a hole is up, whatever happens next: it stays on screen while the loading screen comes in, and its
        /// animators go on moving what is put right here.
        /// </summary>
        private void LateUpdate()
        {
            if (Hole == null || _cantFinish)
                return;
            // Without its camera the scene is gone, and the game has put another in its place.
            if (_stage.Camera == null)
            {
                LetGoOfScreen();
                return;
            }
            long from = Now();
            try
            {
                FinishAll();
                long filming = Now();
                float seconds = Math.Min(Time.unscaledDeltaTime, LongestFrame);
                View.Move(Keys.Flying, Clock.Playing ? Clock.Speed : 1, seconds);
                _surface?.Run();
                Reporter?.Report.Camera(Now() - filming);
                FilmAll();
                View.Check(seconds);
                _sounds.Follow(_time, !_played || !IsShowing ? 0 : Clock.Reverse ? -Clock.Speed : Clock.Speed, _stage.Camera, View.IsOwn);
                _stage.MoveWind();
                if (IsShowing)
                    _panels.Show();
                _screen?.Move(_time, _flow.State == State.Showing ? View : null, Shows, _panels.Room);
            }
            catch (Exception e)
            {
                _cantFinish = true;
                LetGoOfScreen();
                // Closing goes on as it is.
                if (_leaving)
                    Plugin.Log.LogError($"Failed while closing {_name} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
                else
                    Fail(e);
            }
            _all += Now() - from;
            if (_played && Reporter is object)
                Reporter.Report.Frame(_moving, _finishing, _all - _moving - _finishing, Time.unscaledDeltaTime);
        }

        /// <summary>The plugin goes while a replay is open, or the session has ended already.</summary>
        private void OnDestroy()
        {
            Try("the pointer", GiveBackPointer);
            _work?.Dispose();
            // The game holds on to some of it, and goes on without the plugin.
            Try("letting go of the hole", LetGo);
            Try("the portraits", LetGoOfGolfers);
            Try("the sounds", LetGoOfSounds);
            EndClean();
            LetGoOfFile();
        }

        /// <summary>0 when nobody wants to know.</summary>
        private long Now() => Reporter is object ? Stopwatch.GetTimestamp() : 0;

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
            float passed = Math.Min(Time.unscaledDeltaTime, LongestFrame);
            View.Pass(passed);
            Clock.HasFinerSpeeds = Settings.FinerSpeeds.Value;
            _panels.ReadMouse(ViewerKeys.IsElsewhere);
            // A click can lead to another hole.
            if (!IsShowing)
                return;
            Keys.Read();
            Edge edge = ClockHeld ? Edge.None : Clock.Advance(passed);
            _played = Clock.Playing && !ClockHeld;
            MoveAll(passed);
            if (edge == Edge.None)
                return;
            int? next = HoleOrder.Next(HoleNumber, Clock.Reverse, _playable);
            if (next == null)
                Clock.Playing = false;
            else
                GoTo(next.Value, Clock.Reverse ? double.MaxValue : 0);
        }

        /// <param name="passed">How long the clock has run since it was last called, in seconds of real time.</param>
        private void MoveAll(float passed)
        {
            _time = (int)Clock.Time;
            View.Follow(_time);
            Tell();
            long from = Now();
            _effects.Begin(Clock, _time, _played, passed);
            foreach (OnStage one in _onStage)
                try
                {
                    one.Now?.Move(_time);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            _effects.Step();
            _moving = Now() - from;
        }

        /// <summary>What the parts on the hole have to know of the view.</summary>
        private void Tell()
        {
            _shownView.IsOwn = View.IsOwn;
            _shownView.Of = View.Of;
            _shownView.EyesOf = View.EyesOf;
            _shownView.ScopeOf = View.ScopeOf;
            _shownView.ScopeTo = View.ScopeTo;
            _shownView.ScopeLeft = View.ScopeLeft;
            _shownView.To = View.Near.To;
            _shownView.Left = View.Near.Left;
        }

        private void FinishAll()
        {
            long from = Now();
            foreach (OnStage one in _onStage)
                try
                {
                    one.Now?.Finish(_time);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            _finishing = Now() - from;
        }

        /// <summary>Once the camera is there. It can have found out only now that it can't be.</summary>
        private void FilmAll()
        {
            long from = Now();
            Tell();
            foreach (OnStage one in _onStage)
                try
                {
                    one.Now?.Film(_time);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            _finishing += Now() - from;
        }

        /// <summary>The hole plays on without it.</summary>
        private void Drop(OnStage one, Exception e)
        {
            Plugin.Log.LogError($"Failed: {one.Feature} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            Reporter?.Report.Off($"{one.Feature} ({MessageTally.Causes(e)})");
            Notices.Show(one.Failure);
            LetGo(one);
        }

        private static void LetGo(OnStage one)
        {
            StagePart part = one.Now;
            one.Now = null;
            part?.LetGo();
        }

        private Transform ChestOf(int player)
        {
            foreach (OnStage one in _onStage)
            {
                Transform chest = one.Now?.ChestOf(player);
                if (chest != null)
                    return chest;
            }
            return null;
        }

        private void LetGoOfScreen()
        {
            ScreenView screen = _screen;
            _screen = null;
            screen?.LetGo();
        }

        private void LetGoOfView()
        {
            _surface = null;
            if (GameAccess.Works(GameAccess.ShowSurface))
                Try("the look under water", ComeUp);
            if (View == null)
                return;
            ViewerCamera view = View;
            View = null;
            _before = view.Last;
            Try("the camera", view.End);
            if (_watched != null)
                Try("comparing cameras", () => Compare(view.People.All[Watchables.Me].Track));
        }

        private static void ComeUp() => SurfaceLook.End();

        private static GuardedStep LookUnderWater(Camera camera)
        {
            SurfaceLook look = null;
            return new GuardedStep(GameAccess.ShowSurface, () => (look ??= new SurfaceLook(camera)).Show(), () =>
            {
                // Without the match nothing else would take it away again.
                Try("the look under water", ComeUp);
                Notices.ShowMissing(GameAccess.ShowSurface);
            });
        }

        /// <summary>For the check report: your own camera is the only one that is known, so it says how good the rebuilt ones are.</summary>
        private void Compare(EntityTrack me)
        {
            if (me != null)
                _watched.Rebuilt = ViewAccuracy.Measure(new[] { (Hole, me, RebuiltAim.Build(Hole, me, Orbit.UsualPitch)) });
        }

        private void LetGoOfStage()
        {
            foreach (OnStage one in _onStage)
                LetGo(one);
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
            Book = new EventBook(holes.Count, _replay);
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
        /// anything is taken down for it, so one that can't be costs nothing: the one before is shown again.
        /// </summary>
        private IEnumerator LoadWanted()
        {
            LoadingScreen.Show();
            // The hole whose scene was put up last, until it is shown.
            HoleTimeline up = null;
            int number = 0, player = 0;
            double time = 0;
            // Missed: the hole that was wanted can't be shown, so the one that is shown instead waits at its start. Going
            // back: that is the one that is up.
            bool missed = false, goingBack = false;
            while (_flow.State == State.Loading)
            {
                int wanted = _flow.Wanted.Value.Hole;
                if (up != null && wanted == number)
                {
                    // Its scene is still there. All that is missing is who wasn't there yet when another hole was asked for.
                    missed &= goingBack;
                    goingBack = false;
                    yield return PutOn(up);
                    (time, player) = Arrive();
                    continue;
                }
                long from = Now();
                Task<HoleTimeline> unpacking = null;
                yield return Unpack(wanted, started => unpacking = started);
                double unpacked = WatchReport.Milliseconds(Now() - from);
                yield return Until(() => _flow.Stale || !LoadingScreen.IsFadingScreenIn, LongestFade);
                if (_flow.Stale)
                {
                    _flow.Loaded();
                    continue;
                }

                HoleTimeline hole;
                try
                {
                    hole = Unpacked(unpacking);
                }
                catch (ReplayFormatException e)
                {
                    missed = true;
                    Miss(wanted, e);
                    if (_flow.State == State.Showing && _cutShort)
                    {
                        goingBack = true;
                        _flow.GoTo(number, 0);
                    }
                    continue;
                }
                if (InMatch)
                {
                    Close(MatchBegan);
                    _flow.Missed();
                    continue;
                }

                missed = false;
                yield return PutUp(hole, unpacked);
                up = hole;
                number = wanted;
                (time, player) = Arrive();
            }
            if (_flow.State != State.Showing)
                yield break;
            if (up != null)
                Show(up, number, time, player);
            if (missed)
                Clock.Playing = false;
            LoadingScreen.Hide();
        }

        /// <summary>For stepped work: unpacks a hole, unless it isn't wanted any more before that can start.</summary>
        private IEnumerator Unpack(int hole, Action<Task<HoleTimeline>> started)
        {
            Task<HoleTimeline> unpacking = null;
            while (!_flow.Stale && (unpacking == null || !unpacking.IsCompleted))
                // One that isn't wanted any more can still be unpacking.
                if (unpacking == null && !_replay.Busy)
                    started(unpacking = _replay.Unpack(hole));
                else
                    yield return null;
        }

        /// <summary>What was unpacked, if this version of the game can show it.</summary>
        private static HoleTimeline Unpacked(Task<HoleTimeline> unpacking)
        {
            HoleTimeline hole = unpacking.GetAwaiter().GetResult();
            if (GameHoles.Find(hole.Info.Guid) == null)
                throw new ReplayFormatException(NoSuchHole);
            return hole;
        }

        /// <summary>A hole that was wanted can't be shown: says so, and asks for another or closes.</summary>
        private void Miss(int hole, ReplayFormatException e)
        {
            _playable[hole] = false;
            // With no hole to go back to, the next one is tried, unless another has been asked for.
            int? next = _hasShown || _flow.Stale ? null : HoleOrder.Next(hole, false, _playable);
            if (next != null)
                _flow.GoTo(next.Value, 0);
            _flow.Missed();
            if (_flow.State == State.Closing)
                _message ??= Why(e);
            else
                Notices.Show(Why(e));
        }

        /// <summary>For stepped work: takes down what is there, and puts up a hole's scene with everyone on it.</summary>
        private IEnumerator PutUp(HoleTimeline hole, double unpacked)
        {
            LetGo();
            _leftMenu = true;
            _watched = Reporter?.Report.Begin(hole.Info);
            _sounds.Begin(hole, _flow.Stale ? 0 : _flow.Wanted.Value.Time, Clock.Reverse, _watched?.Sounds ?? new HoleSounds());
            long from = Now();
            yield return _stage.Load(hole.Info);
            if (_watched != null)
            {
                _watched.Unpacking = unpacked;
                _watched.Scene = WatchReport.Milliseconds(Now() - from);
            }
            yield return PutOn(hole);
        }

        /// <summary>
        /// The hole that was loaded for is up. The time that is wanted by now can be one in another hole, which is loaded
        /// next.
        /// </summary>
        private (double Time, int Player) Arrive()
        {
            (double, int) there = _flow.Stale ? (0, 0) : (_flow.Wanted.Value.Time, _flow.WantedPlayer);
            _flow.Loaded();
            return there;
        }

        /// <summary>
        /// Puts everyone and everything on a hole, or as much as there is time for until it isn't wanted any more. Without
        /// them it still plays.
        /// </summary>
        private IEnumerator PutOn(HoleTimeline hole)
        {
            LetGoOfStage();
            _effects = new EffectPlayer(hole, new Gaps(Reporter?.Report), _watched?.Effects);
            _cutShort = true;
            foreach (OnStage one in _onStage)
            {
                if (_flow.Stale)
                    yield break;
                yield return SteppedWork.Apart(PutOn(one, hole), e => Drop(one, e));
            }
            _cutShort = Array.Exists(_onStage, one => one.Now != null && !one.Now.IsBuilt);
        }

        private static IEnumerator PutOn(OnStage one, HoleTimeline hole)
        {
            one.Now = one.Make(hole);
            yield return one.Now.Build();
        }

        /// <param name="player">The id of who is to be watched, or 0.</param>
        private void Show(HoleTimeline hole, int number, double time, int player)
        {
            Hole = hole;
            HoleNumber = number;
            _events = new EventList(hole.Events, hole.Length);
            Clock.Length = hole.Length;
            Clock.Seek(time);
            View = new ViewerCamera(hole, _stage.Camera, _stage.Cup, (int)Clock.Time, _before, Reporter?.Report, ChestOf);
            View.WatchNext(player);
            _surface = GameAccess.Works(GameAccess.ShowSurface) ? LookUnderWater(_stage.Camera) : null;
            MoveAll(0);
            if (_screen?.Hole != hole)
            {
                LetGoOfScreen();
                _screen = new ScreenView(hole, _stage.Camera, _stage.Cup, ChestOf, Reporter?.Report, _watched);
            }
            Book.Keep(number, new HoleEvents(_events, hole.Info.Players, hole.LostBlocks > 0));
            _panels.Begin();
            HoleShown?.Invoke();
            HasSounds = hole.Sounds.Count > 0;
            if (hole.LostBlocks > 0)
                Notices.Say(PartsLost);
            if (hole.IsCut)
                Notices.Say(EndsBefore);
            if (hole.HasMore)
                Notices.SayTooMany();
            if (_hasShown)
                return;
            _hasShown = true;
            foreach (KeySetting setting in Settings.AllKeys)
                if (setting.Problem != null)
                    Notices.Show(setting.Problem);
            if (!HasSounds && hole.LostBlocks == 0)
                Notices.Say(NoSounds);
            if (_missing > 0)
                Notices.Say(_missing == 1 ? "1 hole of this replay isn't in this version of the game." : _missing + " holes of this replay aren't in this version of the game.");
            if (_replay.CutOff)
                Notices.Say(EndsEarly);
        }

        /// <summary>Not of the pointer: in the clean view it stays away until the next hole is there.</summary>
        private void LetGo()
        {
            _sounds?.Leave();
            Try("the panels", LetGoOfPanels);
            Golfers?.Leave();
            LetGoOfView();
            Hole = null;
            _events = null;
            _cutShort = false;
            // First: it hangs on the others, and the game has to have its own settings back whatever happens.
            LetGoOfScreen();
            LetGoOfStage();
            _effects = null;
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
            Try("going back to the list", ShowList);
            // When the menu joins a lobby right away, the loading screen can come back before it has gone.
            yield return Until(() => LoadingScreen.IsVisible || !LoadingScreen.IsFadingScreenOut, LongestFade);
            End();
        }

        /// <summary>The list of replays is there again when the loading screen goes, and says why the replay was closed.</summary>
        private void ShowList()
        {
            if (!_invited && !InMatch && SingletonBehaviour<MainMenu>.HasInstance && ReplayListScreen.Return(_message))
                _message = null;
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
            Try("the pointer", GiveBackPointer);
            Try("the panels", LetGoOfPanels);
            Try("the portraits", LetGoOfGolfers);
            Try("the sounds", LetGoOfSounds);
            Try("the clean view", EndClean);
            Try("the file", LetGoOfFile);
            _flow.Gone();
            Destroy(this);
            if (Reporter != null)
                Try("the report", () => Reporter.Close(_invited));
            if (_message != null)
                Try("its message", () => Notices.Show(_message));
            if (_invited && !_leftMenu)
                Try("joining from the invite", GamePatches.Join);
        }

        private static void HideLoading() => LoadingScreen.Hide();

        private void GiveBackPointer() => Keys?.Rest();

        private void LetGoOfPanels() => _panels?.LetGo();

        /// <summary>The cards that showed them have to be gone by then.</summary>
        private void LetGoOfGolfers() => Golfers?.LetGo();

        private void LetGoOfSounds() => _sounds?.Dispose();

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
            // What it had for a while only is let go of.
            Try("the work that was left", () => _work?.Dispose());
            _work = null;
            _message ??= Failed;
            Try("the pointer", GiveBackPointer);
            if (_leaving)
            {
                // Closing itself failed. This is all that is left to try.
                if (_leftMenu && !InMatch && !SingletonBehaviour<MainMenu>.HasInstance)
                    Try("loading the main menu at once", LoadMenuAtOnce);
                // In a match the loading screen is the game's.
                if (!InMatch)
                    Try("the loading screen", HideLoading);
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
            Plugin.Log.LogWarning($"{_name}: {MessageTally.Causes(e)}");
            return e.Message;
        }
    }
}
