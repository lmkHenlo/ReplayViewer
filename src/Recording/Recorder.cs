using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Mirror;
using UnityEngine;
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
        /// <summary>How long a hole's start waits for you to be in it, in seconds.</summary>
        private const float LongestWait = 10;

        /// <summary>What the game has just announced, while that is dealt with.</summary>
        private enum Notice { None, SceneChange, Exit }

        private struct Thing
        {
            internal EntityKind Kind;
            internal ulong Key;
            /// <summary>Its transform's instance id.</summary>
            internal int Place;
        }

        internal static Recorder Current;

        /// <summary>Ticks since the hole started, by the game's own clock.</summary>
        internal int Now;
        /// <summary>What this hole's captures add to.</summary>
        internal SegmentData Out;

        private readonly MatchPhase _phase = new MatchPhase();
        private readonly EntityIds _ids = new EntityIds();
        /// <summary>The hole's things: the one with id 1 is the first.</summary>
        private readonly List<Thing> _things = new List<Thing>();
        private readonly Dictionary<int, int> _byPlace = new Dictionary<int, int>();

        private readonly HoleReader _reader = new HoleReader();
        private readonly PlayerCapture _players;
        private readonly AnimationCapture _animations;
        private readonly BallCapture _balls;
        private readonly CameraCapture _camera;

        private readonly GuardedStep _everything, _writing, _menu;
        private readonly GuardedStep _who, _bodies, _scores, _outfits, _records, _ball, _view, _screen;
        private readonly List<GuardedStep> _steps = new List<GuardedStep>();

        private readonly string _folder = Path.Combine(BepInEx.Paths.BepInExRootPath, "Replays");
        private readonly Reports _reports;
        /// <summary>The match being recorded, and earlier ones that are still being written.</summary>
        private MatchFile _match;
        private readonly List<MatchFile> _closing = new List<MatchFile>();
        /// <summary>What was noted before any match, for every match's report.</summary>
        private readonly List<string> _early = new List<string>();

        private TickClock _playerClock, _cameraClock;
        private HoleStats _stats;
        /// <summary>How the last hole that ended left you.</summary>
        private string _result = "";
        private double _start;
        private long _from;
        private float _waiting = -1;
        private Notice _notice;
        private bool _listening, _practised, _inMatch, _wanted, _onHole, _disposed;

        internal Recorder()
        {
            Current = this;
            _reports = new Reports(Path.Combine(_folder, "reports"));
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

            Application.quitting += Dispose;
        }

        /// <summary>Whether this frame saves players and balls, and whether it saves your view.</summary>
        internal bool PlayerTick { get; private set; }
        internal bool CameraTick { get; private set; }

        public void OnPostPostLateBUpdate()
        {
            if (!_listening)
                Listen();
            _everything.Run();
            _writing.Run();
            if (!_inMatch)
                Run(_menu);
        }

        /// <summary>When the game quits or the plugin goes: ends the match as left and gives the disk 2 seconds.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Announce(Notice.Exit);
            Application.quitting -= Dispose;
            new GuardedStep("letting go of the game", LetGo).Run();
            foreach (MatchFile file in _closing)
                file.Close();
            _closing.Clear();
            _reports.Flush(1000);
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

        private void OnWillExit() => Announce(Notice.Exit);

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
            };
            if (!now.InCourse)
                return now;
            now.State = (int)CourseManager.MatchState;
            if (now.State >= MatchPhase.TeeOff && !_onHole && !HasArrived())
                now.State = MatchPhase.Initializing;
            now.CourseHole = CourseManager.CurrentHoleCourseIndex;
            CourseData course = GameManager.CurrentCourse;
            now.LastHole = course != null && course.Holes != null && now.CourseHole == course.Holes.Length - 1;
            return now;
        }

        /// <summary>
        /// A hole reaches a client one object at a time, your own player last. Only then are the wind, the rules and the
        /// scenery's numbers sure to be there.
        /// </summary>
        private bool HasArrived()
        {
            if (GameManager.LocalPlayerInfo != null)
            {
                _waiting = -1;
                return true;
            }
            if (_waiting < 0)
                _waiting = Time.realtimeSinceStartup;
            return Time.realtimeSinceStartup - _waiting > LongestWait;
        }

        private static bool AmHere()
        {
            PlayerInfo me = GameManager.LocalPlayerInfo;
            return me != null && me.PlayerId.Guid != 0;
        }

        /// <summary>
        /// Goes through the captures once for nothing, as soon as a scene has you in it, usually behind its loading
        /// screen. The first time takes far longer than any other, because all the code is compiled then, and at a
        /// tee-off that would be seen. A failure means nothing here: if it is real, the hole will show it.
        /// </summary>
        private void Practise()
        {
            _practised = true;
            StartOver();
            Out = new SegmentData();
            PlayerTick = CameraTick = true;
            foreach (GuardedStep step in _steps)
                step.Try();
            Out = null;
            StartOver();
            _reader.Practise();
            ReplayNames.For(DateTime.UtcNow.ToLocalTime(), "");
            new HoleStats(1).Line(0);
            MessageTally.WithoutIds("");
        }

        /// <summary>Forgets the last hole.</summary>
        private void StartOver()
        {
            Now = 0;
            _ids.NewHole();
            _things.Clear();
            _byPlace.Clear();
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
            HoleInfo info = _reader.Read(_phase.HoleNumber);
            if (_match == null)
                StartMatch(info);
            foreach (string note in _reader.Notes)
                _match.Report?.Note(note);
            if (GameManager.LocalPlayerInfo == null)
                Note($"You weren't in hole {info.Number} yet {LongestWait} seconds after it began, so its recording started without you.");

            StartOver();
            _stats = new HoleStats(info.Number);
            _playerClock = new TickClock(PlayerRate);
            _cameraClock = new TickClock(CameraRate);

            Out = _match.Rent();
            Capture(_playerClock.Step(0), _cameraClock.Step(0));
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
            _match = new MatchFile(_folder, description, Settings.ReportsOn ? _reports : null);
            Plugin.Log.LogInfo($"Recording this match: {description.Course}, hole {info.Number} of {description.CourseHoles}.");
            if (_match.Report == null)
                return;
            _match.Report.TurnedOff = TurnedOff;
            foreach (string note in _early)
                _match.Report.Note(note);
            Application.logMessageReceived += OnUnityMessage;
        }

        /// <summary>
        /// When it was announced, everything is still there and is saved once more. After a lost connection the players are
        /// gone already, and the last frame has to do.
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
            foreach (Thing thing in _things)
                if (thing.Kind == EntityKind.Player)
                    _stats.Players++;
                else
                    _stats.Things++;
            _result = _players.Result;
            _stats.Add(Stopwatch.GetTimestamp() - _from, Now);
            _match.EndHole(_stats);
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
                CloseMatch("recording stopped on hole " + _phase.HoleNumber);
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
            _match?.Look();
            for (int i = _closing.Count - 1; i >= 0; i--)
                if (!_closing[i].Look())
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
        internal int IdOf(Object thing, EntityKind kind, string key, int owner)
        {
            ulong number = kind == EntityKind.Player ? ((PlayerInfo)thing).PlayerId.Guid : unchecked((uint)thing.GetInstanceID());
            int id = _ids.Of(kind, number, out bool isNew);
            if (!isNew)
                return id;
            int place = thing is Component part ? part.transform.GetInstanceID() : 0;
            // Ids count up from 1, so only someone who comes back is in the list already.
            if (id > _things.Count)
                _things.Add(default);
            _things[id - 1] = new Thing { Kind = kind, Key = number, Place = place };
            if (place != 0)
                _byPlace[place] = id;
            Out.Entities.Add(new EntitySample { Id = id, Time = Now, Kind = kind, Here = true, Key = key, Owner = owner });
            return id;
        }

        /// <summary>A thing is gone.</summary>
        internal void Left(int id)
        {
            Thing thing = _things[id - 1];
            _ids.Gone(thing.Kind, thing.Key);
            if (_byPlace.TryGetValue(thing.Place, out int there) && there == id)
                _byPlace.Remove(thing.Place);
            Out.Entities.Add(new EntitySample { Id = id, Time = Now, Kind = thing.Kind, Key = "" });
        }

        /// <summary>The recorded thing whose place this transform is, or 0.</summary>
        internal int EntityOf(Transform place) =>
            place != null && _byPlace.TryGetValue(place.GetInstanceID(), out int id) ? id : 0;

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

        /// <summary>Saves a value that changes at once, when it did.</summary>
        internal void SaveStep(int id, StepKind kind, ref int last, int value, uint node = 0)
        {
            if (value == last)
                return;
            last = value;
            Out.Steps.Add(new StepSample { Id = id, Time = Now, Kind = kind, Node = node, Value = value });
        }
    }
}
