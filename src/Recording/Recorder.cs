using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Records every match you play. Once a frame, after everything else has moved, it works out whether a hole is on and
    /// lets the captures add what changed to <see cref="Out"/>, which goes to the writing thread every 2 seconds. It only
    /// reads the game.
    /// </summary>
    internal sealed class Recorder : IPostPostLateBUpdateCallback, IDisposable
    {
        internal const int PlayerRate = 30, CameraRate = 60;
        private const int SegmentTicks = 2 * Ticks.PerSecond;
        /// <summary>How long quitting waits for the disk, for everything together, in milliseconds.</summary>
        private const int ClosingWait = 2000;

        /// <summary>What the game has just announced, while that is dealt with.</summary>
        private enum Notice { None, SceneChange, Exit, LostLogin }

        internal static Recorder Current;

        /// <summary>Where the replays are.</summary>
        internal static string Folder => Path.Combine(BepInEx.Paths.BepInExRootPath, "Replays");

        /// <summary>Kept, as making it anew every frame would leave garbage.</summary>
        private static readonly Action<string> OnScreen = Notices.Show;

        /// <summary>Ticks since the hole started, by the game's own clock.</summary>
        internal int Now;
        /// <summary>What this hole's captures add to.</summary>
        internal SegmentData Out;

        private readonly MatchPhase _phase = new MatchPhase();
        private readonly ArrivalWait _wait = new ArrivalWait();
        private readonly RecordedThings _things;

        private readonly HoleReader _reader = new HoleReader();
        private readonly PlayerCapture _players;
        private readonly AnimationCapture _animations;
        private readonly BallCapture _balls;
        private readonly CameraCapture _camera;

        private readonly GuardedStep _everything, _writing, _menu;
        private readonly GuardedStep _who, _bodies, _scores, _outfits, _records, _ball, _view, _screen, _exitCause;
        private readonly List<GuardedStep> _steps = new List<GuardedStep>();

        private readonly string _folder = Folder;
        private readonly Reports _reports;
        /// <summary>The match being recorded, and earlier ones that are still being written.</summary>
        private MatchFile _match;
        private readonly List<MatchFile> _closing = new List<MatchFile>();
        /// <summary>What was noted before any match, for every match's report.</summary>
        private readonly List<string> _early = new List<string>();
        /// <summary>What the practice runs since the last match cost, for the next one's report.</summary>
        private readonly List<string> _practices = new List<string>();

        private TickClock _playerClock, _cameraClock;
        private HoleStats _stats;
        /// <summary>How the last hole that ended left you.</summary>
        private string _result = "";
        private double _start;
        /// <summary>When this frame's work began, and when the first frame's last part ended.</summary>
        private long _from, _lap;
        private Notice _notice;
        private bool _listening, _ready, _practised, _inMatch, _wanted, _onHole, _disposed, _loginLost;

        internal Recorder()
        {
            Current = this;
            _reports = new Reports(Path.Combine(_folder, "reports"));
            _things = new RecordedThings(this);
            _players = new PlayerCapture(this);
            _animations = new AnimationCapture(this, _players);
            _balls = new BallCapture(this, _players);
            _camera = new CameraCapture(this);

            _everything = new GuardedStep(GameAccess.Matches, Step, GiveUp);
            _writing = new GuardedStep("reporting on saved replays", LookAtFiles);
            _menu = GameAccess.Works(GameAccess.MenuReport) ? new GuardedStep(GameAccess.MenuReport, new MenuReport(_reports).Step) : null;
            _who = Part(GameAccess.Players, _players.Follow);
            _bodies = Part(GameAccess.Animation, _animations.Save);
            _scores = Part(GameAccess.Scores, _players.SaveScores);
            _outfits = Part(GameAccess.Outfits, _players.ReadOutfits);
            _records = Part(GameAccess.Players, _players.SaveRecords);
            _ball = Part(GameAccess.Balls, _balls.Save);
            _view = Part(GameAccess.View, _camera.SaveView);
            _screen = Part(GameAccess.ScreenEffects, _camera.SaveScreen);
            _exitCause = Part(GameAccess.ExitCause, SeeWhyExiting);

            Application.quitting += Dispose;
        }

        /// <summary>Whether this frame saves players and balls, and whether it saves your view.</summary>
        internal bool PlayerTick { get; private set; }
        internal bool CameraTick { get; private set; }

        public void OnPostPostLateBUpdate()
        {
            if (!_listening)
            {
                Listen();
                if (Settings.RecordMatches.Value)
                    new GuardedStep("practising at the game's start", PractiseAtStart).Try();
            }
            _everything.Run();
            _writing.Run();
            if (!_inMatch)
                Run(_menu);
        }

        /// <summary>When the game quits or the plugin goes: ends the match as left and gives the disk 2 seconds in all.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Announce(Notice.Exit);
            Application.quitting -= Dispose;
            new GuardedStep("letting go of the game", LetGo).Run();
            var spent = Stopwatch.StartNew();
            int Remaining() => (int)Math.Max(0, ClosingWait - spent.ElapsedMilliseconds);
            foreach (MatchFile file in _closing)
                file.Close(Remaining());
            _closing.Clear();
            _reports.Flush(Remaining());
            Current = null;
        }

        /// <summary>
        /// Waits for the first frame, so that nothing of the game's is set up earlier than it would be without the mod.
        /// </summary>
        private void Listen()
        {
            _listening = true;
            // Each on its own: without one, the end of a hole is noticed a frame later, once the scene is already going.
            new GuardedStep("noticing a change of hole", () => BNetworkManager.WillChangeScene += OnWillChangeScene).Run();
            new GuardedStep("noticing an exit to the main menu", () => GameManager.WillExitToMainMenu += OnWillExit).Run();
        }

        private void LetGo()
        {
            BUpdate.DeregisterCallback(this);
            BNetworkManager.WillChangeScene -= OnWillChangeScene;
            GameManager.WillExitToMainMenu -= OnWillExit;
        }

        private void OnWillChangeScene() => Announce(Notice.SceneChange);

        private void OnWillExit()
        {
            _loginLost = false;
            Run(_exitCause);
            Announce(_loginLost ? Notice.LostLogin : Notice.Exit);
        }

        /// <summary>
        /// Losing the online login makes the game exit to the main menu by itself (BNetworkManager.UpdateConnectionStatus),
        /// and that is a lost connection, not you leaving.
        /// </summary>
        private void SeeWhyExiting() =>
            _loginLost = BNetworkManager.IsOfflineOrLoggedOut && !BNetworkManager.CurrentlyPlayingOffline;

        /// <summary>
        /// These come from inside the game's own code before anything is destroyed, so the hole is closed right here.
        /// </summary>
        private void Announce(Notice notice)
        {
            _notice = notice;
            _everything.Run();
            _notice = Notice.None;
        }

        private void Step()
        {
            _from = Stopwatch.GetTimestamp();
            MatchInputs now = Read();
            bool started = false;
            for (Signal signal = _phase.Step(now); signal != Signal.None; signal = _phase.Step(now))
                switch (signal)
                {
                    case Signal.StartHole:
                        StartHole();
                        started = true;
                        break;
                    case Signal.EndHole:
                        _wait.HoleEnded();
                        EndHole();
                        break;
                    case Signal.EndMatch:
                        EndMatch();
                        break;
                }
            if (now.ChangingScene || !now.InCourse)
                _practised = false;
            else if (!_onHole && !_practised && _notice == Notice.None && Settings.RecordMatches.Value && AmHere())
                Practise();
            if (!_onHole || _notice != Notice.None)
                return;
            if (_match.Failed)
            {
                // The disk is full or gone: the rest of the match costs nothing more.
                _onHole = false;
                Out = null;
                StartOver();
                return;
            }
            if (!started)
            {
                MoveClock();
                Capture(_playerClock.Step(Now), _cameraClock.Step(Now));
                if (Now - Out.Start >= SegmentTicks)
                {
                    Send();
                    Out = _match.Rent();
                    Out.Start = Now;
                }
            }
            _stats.Add(Stopwatch.GetTimestamp() - _from, Now);
        }

        private MatchInputs Read()
        {
            var now = new MatchInputs
            {
                InCourse = SingletonNetworkBehaviour<CourseManager>.HasInstance,
                DrivingRange = SingletonBehaviour<DrivingRangeManager>.HasInstance,
                ChangingScene = BNetworkManager.IsChangingScene || _notice == Notice.SceneChange,
                Connected = NetworkClient.isConnected,
                Leaving = _notice == Notice.Exit,
                LoginLost = _notice == Notice.LostLogin,
            };
            int scene = 0;
            bool arrived = false;
            if (now.InCourse)
            {
                now.State = (int)CourseManager.MatchState;
                now.CourseHole = CourseManager.CurrentHoleCourseIndex;
                CourseData course = GameManager.CurrentCourse;
                now.LastHole = course != null && course.Holes != null && now.CourseHole == course.Holes.Length - 1;
                if (!_onHole)
                {
                    scene = SingletonNetworkBehaviour<CourseManager>.Instance.GetInstanceID();
                    arrived = GameManager.LocalPlayerInfo != null;
                }
            }
            // Until the wait is over, a hole that isn't recorded yet looks like one that hasn't begun.
            if (!_onHole && !_wait.Step(now, _phase.Exiting, scene, arrived, Time.realtimeSinceStartup) && now.State >= MatchPhase.TeeOff)
                now.State = MatchPhase.Initializing;
            return now;
        }

        private static bool AmHere()
        {
            PlayerInfo me = GameManager.LocalPlayerInfo;
            return me != null && me.PlayerId.Guid != 0;
        }

        /// <summary>
        /// Goes through writing a match and compiles the methods here, once, while the game starts: the first time takes
        /// far longer than any other, and at a tee-off that would be seen. This is the part that needs no scene. A failure
        /// means nothing here: if it is real, a hole will show it.
        /// </summary>
        private void PractiseWithoutScene()
        {
            _ready = true;
            new GuardedStep("practising to write", () => MatchFile.Practise()).Try();
            // The methods that can't be practised, as they would start a match.
            new GuardedStep("practising to start",
                () => Compile(typeof(Recorder).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))).Try();
        }

        private void PractiseAtStart()
        {
            long from = Stopwatch.GetTimestamp();
            PractiseWithoutScene();
            SayPractice(from, null);
        }

        /// <summary>
        /// The part that needs you: reading the players and the hole, as soon as a scene has you in it, usually behind its
        /// loading screen.
        /// </summary>
        private void Practise()
        {
            long from = Stopwatch.GetTimestamp();
            _practised = true;
            // Recording was turned on after the game's start.
            if (!_ready)
                PractiseWithoutScene();
            StartOver();
            Out = new SegmentData();
            PlayerTick = CameraTick = true;
            foreach (GuardedStep step in _steps)
                step.Try();
            Out = null;
            StartOver();
            _reader.Practise();
            SayPractice(from, SceneManager.GetActiveScene().name);
        }

        /// <param name="scene">The scene that was entered, or null at the game's start.</param>
        private void SayPractice(long from, string scene)
        {
            if (!Settings.ReportsOn)
                return;
            string line = HoleStats.Practice(Stopwatch.GetTimestamp() - from, scene);
            Plugin.Log.LogInfo(line);
            if (_match == null)
                _practices.Add(line);
            else
                _match.Report?.Say(line);
        }

        /// <summary>
        /// Asking where a method's code is makes Mono compile it. Each on its own: one that can't be, for a member the
        /// game no longer has, leaves the others. Says how many could.
        /// </summary>
        private static int Compile(MethodInfo[] methods)
        {
            int done = 0;
            foreach (MethodInfo method in methods)
                try
                {
                    method.MethodHandle.GetFunctionPointer();
                    done++;
                }
                catch (Exception)
                {
                    // It fails again where it is used, and is told about there.
                }
            return done;
        }

        /// <summary>Forgets the last hole.</summary>
        private void StartOver()
        {
            Now = 0;
            _things.NewHole();
            _players.NewHole();
            _balls.NewHole();
            _camera.NewHole();
        }

        private void StartHole()
        {
            if (!_inMatch)
            {
                _inMatch = true;
                // Asked once, so that switching it off doesn't cut a match short.
                _wanted = Settings.RecordMatches.Value;
                if (!_wanted)
                    Plugin.Log.LogInfo("This match isn't recorded: the setting RecordMatches is off.");
            }
            if (!_wanted || _match != null && _match.Failed)
                return;

            _practised = true;
            _start = Time.timeAsDouble;
            _stats = new HoleStats(_phase.HoleNumber);
            _lap = _from;
            HoleInfo info = _reader.Read(_phase.HoleNumber);
            Spent(FirstFrame.Reading);
            if (_match == null)
                StartMatch(info);
            foreach (string note in _reader.Notes)
                _match.Report?.Note(note);
            if (GameManager.LocalPlayerInfo == null)
                Note($"You weren't in hole {info.Number} yet {ArrivalWait.Longest} seconds after it began, so its recording started without you.");

            StartOver();
            _playerClock = new TickClock(PlayerRate);
            _cameraClock = new TickClock(CameraRate);

            Out = _match.Rent();
            _lap = Stopwatch.GetTimestamp();
            Capture(_playerClock.Step(0), _cameraClock.Step(0));
            Spent(FirstFrame.Captures);
            _stats.Count(Out);
            info.Players.AddRange(Out.Players);
            Out.Players.Clear();
            _match.StartHole(info, Out);
            Out = _match.Rent();
            _onHole = true;
        }

        private void StartMatch(HoleInfo info)
        {
            var description = new MatchDescription { ModVersion = Plugin.Version, StartedUtc = DateTime.UtcNow };
            _reader.Describe(description, info);
            Spent(FirstFrame.Reading);
            _match = new MatchFile(_folder, description, Settings.ReportsOn ? _reports : null);
            Spent(FirstFrame.File);
            _stats.AddFirst(FirstFrame.File, -_match.ThreadCost);
            _stats.AddFirst(FirstFrame.Thread, _match.ThreadCost);
            Plugin.Log.LogInfo($"Recording this match: {description.Course}, hole {info.Number} of {description.CourseHoles}.");
            if (_match.Report == null)
                return;
            _match.Report.TurnedOff = TurnedOff;
            foreach (string line in _practices)
                _match.Report.Say(line);
            _practices.Clear();
            foreach (string note in _early)
                _match.Report.Note(note);
            Application.logMessageReceived += OnUnityMessage;
        }

        /// <summary>The time since the last part ended went to this one.</summary>
        private void Spent(FirstFrame part)
        {
            long now = Stopwatch.GetTimestamp();
            _stats.AddFirst(part, now - _lap);
            _lap = now;
        }

        /// <summary>
        /// When it was announced, everything is still there, and where things are and how they move is saved once more.
        /// After a lost connection the players are gone already, and the last frame has to do.
        /// </summary>
        private void EndHole()
        {
            if (!_onHole)
                return;
            _onHole = false;
            MoveClock();
            if (_notice != Notice.None && NetworkClient.isConnected)
                Capture(true, true);
            Send();
            Out = null;
            _stats.Length = Now;
            _things.Count(_stats);
            _result = _players.Result;
            _stats.Add(Stopwatch.GetTimestamp() - _from, Now);
            _match.EndHole(_stats);
            // What the captures hold is destroyed with the scene, and mustn't be kept until the next hole.
            StartOver();
        }

        private void EndMatch()
        {
            _inMatch = false;
            if (_match == null)
                return;
            _match.Description.Result = _phase.SeenToTheEnd ? _result : "";
            CloseMatch(_phase.PartialReason);
        }

        private void CloseMatch(string partial)
        {
            Application.logMessageReceived -= OnUnityMessage;
            _match.Finish(partial);
            _closing.Add(_match);
            _match = null;
        }

        /// <summary>Recording itself failed. What was saved so far is kept.</summary>
        private void GiveUp()
        {
            _onHole = false;
            Out = null;
            if (_match != null)
            {
                CloseMatch("recording stopped on hole " + _phase.HoleNumber);
                // When the game quits there is nobody left to read it.
                if (!_disposed)
                    Notices.Show("Recording stopped because of an error. Details are in the log.");
            }
            StartOver();
        }

        private void MoveClock() => Now = Math.Max(Now, Ticks.From(Time.timeAsDouble - _start));

        private void Capture(bool playerTick, bool cameraTick)
        {
            PlayerTick = playerTick;
            CameraTick = cameraTick;
            Run(_who);
            if (playerTick)
            {
                Run(_bodies);
                // When a course ends, the host clears everyone's score just before it announces the change of scene.
                if (_notice == Notice.None)
                    Run(_scores);
                Run(_outfits);
                Run(_records);
            }
            Run(_ball);
            if (cameraTick)
            {
                Run(_view);
                Run(_screen);
            }
        }

        private void Send()
        {
            Out.End = Now;
            _stats.Count(Out);
            _match.Send(Out);
        }

        private void LookAtFiles()
        {
            _match?.Look(OnScreen);
            for (int i = _closing.Count - 1; i >= 0; i--)
                if (!_closing[i].Look(OnScreen))
                    _closing.RemoveAt(i);
            _reports.Look();
        }

        /// <summary>A step for a feature; null when this version of the game lacks something for it.</summary>
        private GuardedStep Part(string feature, Action body)
        {
            if (!GameAccess.Works(feature))
                return null;
            var step = new GuardedStep(feature, body);
            _steps.Add(step);
            return step;
        }

        private static void Run(GuardedStep step) => step?.Run();

        private IEnumerable<string> TurnedOff()
        {
            foreach (string feature in GameAccess.BrokenFeatures)
                yield return feature + " (not in this version of the game)";
            foreach (GuardedStep step in _steps)
                if (step.Off)
                    yield return $"{step.Name} ({step.Problem})";
        }

        private void OnUnityMessage(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _match?.Report?.Errors.Add(message, stackTrace);
        }

        // For the captures.

        /// <summary>Logs something odd that harms little, and puts it in the match's report.</summary>
        internal void Note(string text)
        {
            Plugin.Log.LogWarning(text);
            if (_match == null)
                _early.Add(text);
            else
                _match.Report?.Note(text);
        }

        /// <summary>Tells the replay's description of a person. The guid goes no further.</summary>
        internal void Met(ulong guid, string name, bool played) => _match?.Description.Met(guid, name, played);

        /// <summary>
        /// A thing's id in this hole. The first time, and when a player comes back, it is entered as being here.
        /// </summary>
        /// <param name="thing">The component or transform whose place is saved, for <see cref="EntityOf"/>.</param>
        /// <param name="key">Names its model.</param>
        /// <param name="owner">The id of the player it belongs to, or 0.</param>
        internal int IdOf(Object thing, EntityKind kind, string key, int owner) => _things.IdOf(thing, kind, key, owner);

        /// <summary>A thing is gone.</summary>
        internal void Left(int id) => _things.Left(id);

        /// <summary>The recorded thing whose place this transform is, or 0.</summary>
        internal int EntityOf(Transform place) => _things.EntityOf(place);

        /// <summary>Takes a thing's place this frame and saves it when its gate says so.</summary>
        /// <param name="carrier">What the place is relative to, or 0 for the world.</param>
        /// <param name="mark">Added to the sample's own.</param>
        internal void SavePlace(ref SampleGate gate, int id, Vector3 p, Quaternion r, int carrier = 0, Mark mark = Mark.None)
        {
            if (!gate.Step(Now, p, r, PlayerTick, out bool alsoPrevious, out Mark previousMark, out Mark own))
                return;
            if (alsoPrevious)
                Out.Poses.Add(new PoseSample { Id = id, Time = gate.PreviousTime, P = gate.PreviousP, R = gate.PreviousR, Mark = previousMark, Carrier = carrier });
            Out.Poses.Add(new PoseSample { Id = id, Time = Now, P = p, R = r, Mark = own | mark, Carrier = carrier });
        }

        /// <summary>
        /// Saves a value that changes at once, when it did. Not at an announced end: a host who ends a course has cleared
        /// the scores and hidden the players just before.
        /// </summary>
        internal void SaveStep(int id, StepKind kind, ref int last, int value, uint node = 0)
        {
            if (value == last || _notice != Notice.None)
                return;
            last = value;
            Out.Steps.Add(new StepSample { Id = id, Time = Now, Kind = kind, Node = node, Value = value });
        }

        /// <summary>The same for a text. <paramref name="last"/> is null when none was saved yet.</summary>
        internal void SaveStep(int id, StepKind kind, ref string last, string text)
        {
            if (text == last || _notice != Notice.None)
                return;
            last = text;
            Out.Steps.Add(new StepSample { Id = id, Time = Now, Kind = kind, Text = text });
        }
    }
}
