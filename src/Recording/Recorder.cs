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
        /// <summary>
        /// How many matches something may fail in before it isn't tried again. What is really broken fails in the first frame of
        /// each, and costs no more than that.
        /// </summary>
        private const int Chances = 3;
        /// <summary>How long a hole waits for your number, in seconds.</summary>
        private const double LongestUnknown = 2;
        /// <summary>How much of a frame goes to getting the level's things ready before a hole, by the <see cref="Stopwatch"/>: 0.3 ms.</summary>
        internal static readonly long PrepareTime = Stopwatch.Frequency * 3 / 10000;
        /// <summary>Their methods are compiled at the game's start: some are first used in the middle of a hole.</summary>
        private static readonly Type[] _usedLater =
        {
            typeof(Recorder), typeof(RigShape), typeof(RigScripts), typeof(RigCapture), typeof(ShaderCapture), typeof(RigShare), typeof(Newcomers), typeof(DrawnPlace), typeof(ThingGroup),
            typeof(LevelGroup), typeof(LevelShapes), typeof(ObjectCapture), typeof(ThrownCapture), typeof(PooledGroup), typeof(TakenThings), typeof(TeeCapture), typeof(IceCapture),
            typeof(HeldCapture), typeof(ExtrasCapture), typeof(EffectCapture), typeof(StormCapture), typeof(ParticleReader),
            typeof(CallLog), typeof(CelebrationCapture), typeof(ScreenCapture), typeof(ItemCapture), typeof(LockOnCapture), typeof(PictureCapture), typeof(PictureReader), typeof(PictureTurn), typeof(MeterLog), typeof(EventLog), typeof(EventCapture), typeof(FinishDetails), typeof(ItemSlot), typeof(GroundMark), typeof(SeenThing), typeof(EffectTraits), typeof(ParticleState), typeof(NodePath), typeof(HoleReader), typeof(HoleStats), typeof(MatchPhase),
            typeof(MatchFile), typeof(ReplayNames), typeof(HeldReplays), typeof(Cleanup),
        };

        /// <summary>What the game has just announced, while that is dealt with.</summary>
        private enum Notice { None, SceneChange, Exit, LostLogin }

        internal static Recorder Current;

        /// <summary>Where the replays are.</summary>
        internal static string Folder => Path.Combine(BepInEx.Paths.BepInExRootPath, "Replays");

        private const string Details = " Details are in the log.";

        /// <summary>Kept, as making it anew every frame would leave garbage.</summary>
        private static readonly Action<string> OnScreen = Notices.Show;

        /// <summary>Ticks since the hole started, by the game's own clock.</summary>
        internal int Now;
        /// <summary>What this hole's captures add to.</summary>
        internal SegmentData Out;

        private MatchPhase _phase = new MatchPhase();
        private ArrivalWait _wait = new ArrivalWait();
        private readonly RecordedThings _things;

        private readonly HoleReader _reader = new HoleReader();
        private readonly PlayerCapture _players;
        private readonly AnimationCapture _animations;
        private readonly ItemCapture _items;
        private readonly BallCapture _balls;
        private readonly CameraCapture _camera;
        private readonly ScreenCapture _display;
        private readonly LockOnCapture _lockOns;
        private readonly PictureCapture _pictures;
        private readonly EventCapture _events;
        /// <summary>Null when this version of the game lacks something for it. Then nothing of the sound engine is touched.</summary>
        private readonly SoundCapture _sounds;
        private readonly Newcomers _newcomers;
        private readonly RigShare _share;
        private readonly LevelGroup _objects, _hazards;
        private readonly ThingGroup _thrown, _tees, _ice, _held, _extras, _storms;
        private readonly CelebrationCapture _celebrations;
        private readonly EffectCapture _effects;
        private readonly ThingGroup[] _groups;

        private readonly GuardedStep _everything, _writing, _waiting;
        private readonly GuardedStep _who, _bodies, _slots, _scores, _outfits, _records, _icons, _happened, _ball, _view, _heard, _exitCause;
        /// <summary>What listens in the game's own methods can't stop anything there, so what went wrong comes out here.</summary>
        private readonly GuardedStep[] _listeners;
        /// <summary>What was on your screen, each kind of thing on its own.</summary>
        private readonly GuardedStep[] _screen;
        private readonly List<GuardedStep> _steps = new List<GuardedStep>();

        private readonly string _folder = Folder;
        private readonly Reports _reports;
        private readonly Cleanup _cleanup;
        /// <summary>The match being recorded, and earlier ones that are still being written.</summary>
        private MatchFile _match;
        private readonly List<MatchFile> _closing = new List<MatchFile>();
        /// <summary>What was said to be left out of this match: the thing's name and the failure.</summary>
        private readonly HashSet<(string, Type)> _saidLeftOut = new HashSet<(string, Type)>();
        /// <summary>What was noted before any match, for every match's report.</summary>
        private readonly List<string> _early = new List<string>();
        /// <summary>What the practice runs since the last match cost, for the next one's report.</summary>
        private readonly List<string> _practices = new List<string>();

        private TickClock _playerClock, _cameraClock, _slowClock;
        private HoleStats _stats;
        /// <summary>How the last hole that ended left you.</summary>
        private string _result = "";
        private double _start;
        /// <summary>When this frame's work began, and when the first frame's last part ended.</summary>
        private long _from, _lap;
        private Notice _notice;
        /// <summary>What this frame's work on things cost so far.</summary>
        private long _thingsCost;
        /// <summary>The practice run that needs you was done in this scene, and in any since the game started.</summary>
        private bool _practised, _everPractised;
        /// <summary>When you were there without a number, before the first practice run. 0 when that hasn't happened.</summary>
        private double _unknownSince;
        /// <summary>The frame in which it was last called, and how many it was called late for in this match.</summary>
        private int _lastFrame, _late;
        /// <summary>Since recording failed, the match it failed in was seen to be over.</summary>
        private bool _isOut;
        private bool _listening, _ready, _inMatch, _wanted, _onHole, _disposed, _loginLost;

        internal Recorder()
        {
            Current = this;
            _reports = new Reports(Path.Combine(_folder, Reports.FolderName));
            _cleanup = new Cleanup(_folder);
            _things = new RecordedThings(this);
            _players = new PlayerCapture(this);
            _animations = new AnimationCapture(this, _players);
            _items = new ItemCapture(this, _players);
            _newcomers = new Newcomers(this);
            _balls = new BallCapture(this, _players, _newcomers);
            _camera = new CameraCapture(this);
            _display = new ScreenCapture(this, _players);
            _lockOns = new LockOnCapture(this);
            _pictures = new PictureCapture(this, _players);
            _events = new EventCapture(this, _players);
            if (GameAccess.Works(GameAccess.Sounds))
                _sounds = new SoundCapture(this);

            _everything = new GuardedStep(GameAccess.Matches, Step, GiveUp, Chances);
            _waiting = new GuardedStep("waiting for the next match", WaitForNext);
            _writing = new GuardedStep("reporting on saved replays", LookAtFiles, null, Chances);
            _who = Part(GameAccess.Players, _players.Follow);
            _bodies = Part(GameAccess.Animation, _animations.Save);
            _slots = Part(GameAccess.Items, _items.Save);
            _scores = Part(GameAccess.Scores, _players.SaveScores);
            _outfits = Part(GameAccess.Outfits, _players.ReadOutfits);
            _records = Part(GameAccess.Players, _players.SaveRecords);
            _icons = Part(GameAccess.Pictures, _pictures.Save);
            _happened = Part(GameAccess.Events, _events.Save);
            _ball = Part(GameAccess.Balls, _balls.Save);
            _view = Part(GameAccess.View, _camera.SaveView);
            _screen = new[]
            {
                Part(GameAccess.ScreenEffects, _display.SaveEffects), Part(GameAccess.FlashTeams, _display.SaveFlashTeam), Part(GameAccess.Crosshairs, _display.SaveCrosshair),
                Part(GameAccess.Meter, _display.SaveMeter), Part(GameAccess.Slots, _display.SaveSlots), Part(GameAccess.Preview, _display.SavePreview), Part(GameAccess.Countdown, _display.SaveCountdown), Part(GameAccess.LockOns, _lockOns.Save),
            };
            _heard = _sounds == null ? null : Part(GameAccess.Sounds, _sounds.Save, _sounds.Quit, _sounds.Resume);
            _listeners = new[]
            {
                Part(GameAccess.Marks, MeterLog.Check, null, MeterLog.Resume), ListensFor(GameAccess.Feed), ListensFor(GameAccess.QuickChats), ListensFor(GameAccess.Overhead),
            };
            _exitCause = Part(GameAccess.ExitCause, SeeWhyExiting);

            _share = new RigShare(this);
            _objects = new ObjectCapture(this, _share, _newcomers);
            _hazards = new LevelGroup(this, _share, GameAccess.Hazards, _ => LevelObjects.Made());
            _thrown = new ThrownCapture(this, _share);
            _tees = new TeeCapture(this, _share);
            _ice = new IceCapture(this, _share);
            _held = new HeldCapture(this, _share, _players);
            _extras = new ExtrasCapture(this, _share, _players);
            _storms = new StormCapture(this, _share);
            _celebrations = new CelebrationCapture(this, _share, _players);
            _effects = new EffectCapture(this, _share);
            _groups = new[] { _objects, _hazards, _thrown, _tees, _ice, _held, _extras, _storms, _celebrations, _effects };

            Application.quitting += Dispose;
        }

        /// <summary>Whether this frame saves players and balls, and whether it saves your view.</summary>
        internal bool PlayerTick { get; private set; }
        internal bool CameraTick { get; private set; }
        /// <summary>
        /// Whether this is also one of the frames, as many as there are for players, for what of your screen needn't be saved more
        /// often. Players have a clock of their own, and in a fast game its frames are seldom those of your view.
        /// </summary>
        internal bool SlowScreenTick { get; private set; }
        /// <summary>Whether the end of the hole was announced: the game may have hidden or cleared things already.</summary>
        internal bool Ending => _notice != Notice.None;
        /// <summary>Whether this is only a practice run, whose failures mean nothing.</summary>
        internal bool Practising { get; private set; }

        public void OnPostPostLateBUpdate()
        {
            _lastFrame = Time.frameCount;
            if (!_listening)
            {
                Listen();
                if (Settings.RecordMatches.Value)
                    new GuardedStep("practising at the game's start", PractiseAtStart).Try();
            }
            if (_everything.Off && !_everything.IsOver)
                _waiting.Run();
            _everything.Run();
            _writing.Run();
        }

        /// <summary>
        /// The game calls its parts one after another, this one last, and when one of them fails it calls none of the rest. To be
        /// called at the end of every frame, when everything is still where it was drawn.
        /// </summary>
        internal void CatchUp()
        {
            if (!_listening || _disposed || Time.frameCount == _lastFrame)
                return;
            if (_onHole && _late++ == 0)
                Note("Another part of the game failed just before recording. What it missed is recorded at the end of the frame.");
            OnPostPostLateBUpdate();
        }

        /// <summary>
        /// Recording failed. When the next match comes, it may be recorded again. Between two holes of this one there is no course
        /// either, so the match is over only at the driving range or when nobody is connected.
        /// </summary>
        private void WaitForNext()
        {
            if (!NetworkClient.isConnected || SingletonBehaviour<DrivingRangeManager>.HasInstance)
                _isOut = true;
            else if (_isOut && SingletonNetworkBehaviour<CourseManager>.HasInstance)
                _everything.Again();
        }

        /// <summary>When the game quits or the plugin goes: ends the match as left and gives the disk 2 seconds in all.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _cleanup.Stop();
            Announce(Notice.Exit);
            Application.quitting -= Dispose;
            new GuardedStep("letting go of the game", LetGo).Run();
            var spent = Stopwatch.StartNew();
            int Remaining() => (int)Math.Max(0, ClosingWait - spent.ElapsedMilliseconds);
            foreach (MatchFile file in _closing)
                file.Close(Remaining());
            _closing.Clear();
            _reports.Flush(Remaining());
            // Once more, for the file it was at.
            _cleanup.Stop();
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
            {
                _practised = false;
                _objects.LetGoOfScene();
                _hazards.LetGoOfScene();
            }
            else if (!_onHole && _notice == Notice.None && Settings.RecordMatches.Value)
            {
                if (!_practised && AmHere())
                    Practise();
                else if (!now.DrivingRange)
                    Prepare();
            }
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
                    _sounds?.NewBlock();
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
            if (!_onHole && (!_wait.Step(now, _phase.Exiting, scene, arrived, Time.realtimeSinceStartup) || MustPractise()) && now.State >= MatchPhase.TeeOff)
                now.State = MatchPhase.Initializing;
            return now;
        }

        /// <summary>
        /// The first scene of a session can be a hole that is going on already. That starts a frame later then, as the practice
        /// run comes first: all of it at once would take longer than any other frame.
        /// </summary>
        /// <remarks>
        /// When you join a hole that is going on, your number comes some frames after you, and without it there is nobody to practise on.
        /// </remarks>
        private bool MustPractise()
        {
            if (_everPractised || !Settings.RecordMatches.Value || GameManager.LocalPlayerInfo == null)
                return false;
            if (AmHere())
                return true;
            double now = Time.realtimeSinceStartup;
            if (_unknownSince == 0)
                _unknownSince = now;
            return now - _unknownSince < LongestUnknown;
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
            // What can't be practised, as it would start a match or needs things that may not be there.
            foreach (Type type in _usedLater)
                CompileAll(type);
            foreach (Type type in EventLog.Listeners())
                CompileAll(type);
            if (_sounds != null)
                foreach (Type type in SoundCapture.UsedLater())
                    CompileAll(type);
        }

        private static void CompileAll(Type type) =>
            new GuardedStep("practising to start",
                () => Compile(type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))).Try();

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
            _practised = _everPractised = true;
            if (_match == null)
                StartAfresh();
            // Recording was turned on after the game's start.
            if (!_ready)
                PractiseWithoutScene();
            StartOver();
            Out = new SegmentData();
            PlayerTick = CameraTick = SlowScreenTick = Practising = true;
            foreach (GuardedStep step in _steps)
                step.Try();
            _share.Step(true);
            Practising = false;
            Out = null;
            StartOver();
            _reader.Practise();
            SayPractice(from, SceneManager.GetActiveScene().name);
        }

        /// <summary>Gets some of the level's things ready while the hole hasn't started.</summary>
        private void Prepare()
        {
            long until = Stopwatch.GetTimestamp() + PrepareTime;
            if (_objects.Prepare(until))
                _hazards.Prepare(until);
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
            {
                // Mono ends the whole game when it is asked for the code of a method whose types are still open.
                if (method.ContainsGenericParameters)
                    continue;
                try
                {
                    method.MethodHandle.GetFunctionPointer();
                    done++;
                }
                catch (Exception)
                {
                    // It fails again where it is used, and is told about there.
                }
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
            _display.NewHole();
            _lockOns.NewHole();
            _pictures.NewHole();
            _events.NewHole();
            _sounds?.NewHole();
            _newcomers.NewHole();
            _share.NewHole();
            foreach (ThingGroup group in _groups)
                group.NewHole();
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
            {
                // Which hole it is can't be found out later, and without that nobody can ever watch it.
                if (string.IsNullOrEmpty(info.Guid))
                    throw new InvalidOperationException("the hole can't be told");
                StartAfresh();
                StartMatch(info);
            }
            foreach (string note in _reader.Notes)
                _match.Report?.Note(note);
            if (GameManager.LocalPlayerInfo == null)
                Note($"You weren't in hole {info.Number} yet {ArrivalWait.Longest} seconds after it began, so its recording started without you.");

            StartOver();
            _playerClock = new TickClock(PlayerRate);
            _cameraClock = new TickClock(CameraRate);
            _slowClock = new TickClock(PlayerRate);

            Out = _match.Rent();
            _lap = Stopwatch.GetTimestamp();
            Capture(_playerClock.Step(0), _cameraClock.Step(0));
            Spent(FirstFrame.Captures);
            _stats.Count(Out);
            info.Players.AddRange(Out.Players);
            Out.Players.Clear();
            _match.StartHole(info, Out);
            Out = _match.Rent();
            _sounds?.NewBlock();
            _onHole = true;
        }

        private void StartMatch(HoleInfo info)
        {
            var description = new MatchDescription { ModVersion = Plugin.Release, StartedUtc = DateTime.UtcNow };
            foreach (string feature in GameAccess.BrokenFeatures)
                description.Lacks(feature);
            foreach (GuardedStep step in _steps)
                if (step.Off)
                    description.Lacks(step.Name);
            _pictures.NewMatch();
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
            _match.Report.ChangedSettings = Settings.Changed;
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
            else
                // What was told since the last frame was still in this hole.
                Run(_happened);
            _share.Finish();
            Send();
            Out = null;
            _stats.Length = Now;
            _things.Count(_stats);
            _effects.Count(_stats);
            _celebrations.Count(_stats);
            _sounds?.Count(_stats);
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
            if (_match.Report != null)
            {
                // It is written once the file is, and by then all of it may be on again.
                var off = new List<string>(TurnedOff());
                _match.Report.TurnedOff = () => off;
            }
            if (_late > 0)
                _match.Report?.Say($"{_late} frames were recorded at their end, as another part of the game failed in them.");
            _late = 0;
            _match.Finish(partial);
            _closing.Add(_match);
            _match = null;
            _saidLeftOut.Clear();
            // Already now: the sounds listen from here on for what goes on when the next hole begins.
            StartAfresh();
        }

        /// <summary>What failed in the last match may run again, and what failed since costs the next one nothing.</summary>
        private void StartAfresh()
        {
            _writing.Again();
            foreach (GuardedStep step in _steps)
                step.Again();
        }

        /// <summary>Recording itself failed. What was saved so far is kept.</summary>
        private void GiveUp()
        {
            bool isInCourse = IsInCourse(), isBefore = !_inMatch && !isInCourse, isLeft = _phase.Exiting;
            _onHole = false;
            // While the first hole loads, or before, no match is lost yet.
            _isOut = isBefore;
            Out = null;
            string said = null;
            if (_match != null)
            {
                _match.IsBroken = true;
                CloseMatch("recording stopped on hole " + _phase.HoleNumber);
                said = "Recording stopped because of an error.";
            }
            else if (isInCourse && !isLeft && (_inMatch ? _wanted : Settings.RecordMatches.Value))
                said = "This match isn't recorded because of an error.";
            else if (isBefore && _everything.IsOver)
                said = "Matches can't be recorded because of an error.";
            // When the game quits there is nobody left to read it.
            if (said != null && !_disposed)
                Notices.Show(said + (_everything.IsOver ? " Nothing more is recorded until you restart the game." : Details));
            _inMatch = false;
            // The next match isn't a part of this one.
            _phase = new MatchPhase();
            _wait = new ArrivalWait();
            StartOver();
        }

        /// <summary>In a hole or before its tee-off. False when that can't be told: it may be what failed.</summary>
        private static bool IsInCourse()
        {
            bool isIn = false;
            new GuardedStep("looking for a course", () => isIn = SingletonNetworkBehaviour<CourseManager>.HasInstance && !SingletonBehaviour<DrivingRangeManager>.HasInstance).Try();
            return isIn;
        }

        private void MoveClock() => Now = Math.Max(Now, Ticks.From(Time.timeAsDouble - _start));

        private void Capture(bool playerTick, bool cameraTick)
        {
            PlayerTick = playerTick;
            CameraTick = cameraTick;
            SlowScreenTick = cameraTick && _slowClock.Step(Now);
            // Before the players: the place of one who rides is saved from the cart's.
            long from = Stopwatch.GetTimestamp();
            _objects.Follow();
            _hazards.Follow();
            _thingsCost = Stopwatch.GetTimestamp() - from;
            Run(_who);
            Run(_happened);
            if (playerTick)
            {
                Run(_bodies);
                Run(_slots);
                // When a course ends, the host clears everyone's score just before it announces the change of scene.
                if (_notice == Notice.None)
                    Run(_scores);
                Run(_outfits);
                Run(_records);
                Run(_icons);
            }
            Run(_ball);
            CaptureThings();
            if (cameraTick)
            {
                Run(_view);
                foreach (GuardedStep part in _screen)
                    Run(part);
            }
            foreach (GuardedStep listener in _listeners)
                Run(listener);
            if (_heard != null && _heard.Run())
                _stats?.AddSounds(_sounds.Cost, Now);
        }

        /// <summary>What hangs on players and balls, and the turns of all things.</summary>
        private void CaptureThings()
        {
            long from = Stopwatch.GetTimestamp();
            _thrown.Follow();
            _tees.Follow();
            _ice.Follow();
            _held.Follow();
            _extras.Follow();
            // Last: they hang on all of the others.
            long effects = Stopwatch.GetTimestamp();
            _storms.Follow();
            _celebrations.Follow();
            _effects.Follow();
            _share.EffectsCost = Stopwatch.GetTimestamp() - effects;
            if (Ending)
                _share.StepAll();
            else
                _share.Step();
            _stats.AddThings(_thingsCost + Stopwatch.GetTimestamp() - from, Now);
            _stats.AddEffects(_share.EffectsCost, Now);
        }

        private void Send()
        {
            Out.End = Now;
            _stats.Count(Out);
            _match.Send(Out);
        }

        /// <summary>It is in no segment: it goes to the file on its own.</summary>
        internal void Save(PictureSample picture)
        {
            _stats.Pictures++;
            _match.Send(picture);
        }

        private void LookAtFiles()
        {
            _match?.Look(OnScreen);
            for (int i = _closing.Count - 1; i >= 0; i--)
            {
                MatchFile file = _closing[i];
                if (file.Look(OnScreen))
                    continue;
                _closing.RemoveAt(i);
                // Not after recording itself failed either: then nobody knows what is worth keeping.
                if (file.IsSaved && !file.IsBroken && !_everything.Off)
                    _cleanup.Start(Settings.ReplaysToKeep.Value);
            }
            _cleanup.Look();
            _reports.Look();
        }

        /// <summary>A step for a feature; null when this version of the game lacks something for it.</summary>
        internal GuardedStep Part(string feature, Action body, Action onFail = null, Action onAgain = null)
        {
            if (!GameAccess.Works(feature))
                return null;
            GuardedStep step = null;
            step = new GuardedStep(feature, body, () =>
            {
                Tell(step);
                onFail?.Invoke();
            }, Chances, onAgain);
            _steps.Add(step);
            return step;
        }

        private GuardedStep ListensFor(string feature) => Part(feature, () => EventLog.Check(feature), null, () => EventLog.Resume(feature));

        /// <summary>A replay that lacks something says so, and so does the screen: nobody reads the log of a match that seems fine.</summary>
        private void Tell(GuardedStep step)
        {
            _match?.Description.Lacks(step.Name);
            if (!_disposed && MatchDescription.What(step.Name) != null)
                Notices.Show($"{char.ToUpperInvariant(step.Name[0])}{step.Name.Substring(1)} stopped because of an error{(step.IsOver ? " until you restart the game" : "")}.{Details}");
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

        /// <summary>Says that one thing couldn't be recorded: once a match for each name and kind of failure.</summary>
        internal void SayLeftOut(Object thing, Exception e)
        {
            // What fails in a practice run means nothing.
            if (Practising)
                return;
            string name = NameOf(thing);
            if (_saidLeftOut.Add((name, e.GetType())))
                Note($"Couldn't record {("AEIOUaeiou".IndexOf(name[0]) < 0 ? "a" : "an")} {name} ({MessageTally.Causes(e)}). It is left out.");
        }

        private static string NameOf(Object thing)
        {
            try
            {
                string name = NodePath.Plain(thing.name);
                return name == "" ? "thing without a name" : name;
            }
            catch (Exception)
            {
                return "thing that is gone";
            }
        }

        /// <summary>Tells the replay's description of a person. The guid goes no further.</summary>
        internal void Met(ulong guid, string name, bool played) => _match?.Description.Met(guid, name, played);

        /// <summary>
        /// A thing's id in this hole. The first time, and when a player comes back, it is entered as being here.
        /// </summary>
        /// <param name="thing">The component or transform whose place is saved, for <see cref="EntityOf"/>.</param>
        /// <param name="key">Names its model.</param>
        /// <param name="owner">The id of the player it belongs to, or 0.</param>
        /// <param name="also">Another transform that is it, too.</param>
        internal int IdOf(Object thing, EntityKind kind, string key, int owner, Transform also = null) => _things.IdOf(thing, kind, key, owner, also);

        /// <summary>A thing is gone.</summary>
        internal void Left(int id) => _things.Left(id);

        /// <summary>The recorded thing whose place this transform is, or 0.</summary>
        internal int EntityOf(Transform place) => _things.EntityOf(place);

        /// <summary>Takes a thing's place this frame and saves it when its gate says so.</summary>
        /// <param name="carrier">What the place is relative to, or 0 for the world.</param>
        /// <param name="mark">Added to the sample's own.</param>
        /// <param name="tick">For what is looked at only now and then: this is a time to save it, whatever the frame is for.</param>
        internal void SavePlace(ref SampleGate gate, int id, Vector3 p, Quaternion r, int carrier = 0, Mark mark = Mark.None, bool tick = false)
        {
            if (!gate.Step(Now, p, r, PlayerTick || tick, out bool alsoPrevious, out Mark previousMark, out Mark own))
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
