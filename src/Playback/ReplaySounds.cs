using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FMOD.Studio;
using FMODUnity;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ReplayViewer
{
    /// <summary>
    /// The sound of an open replay, for the session. Nothing is made until a hole has sounds. Whatever goes wrong ends only the
    /// sound, and is said once. All of it is for the game's thread; the copies and the sound itself are made on two others.
    /// </summary>
    internal sealed class ReplaySounds : IDisposable
    {
        private const string Failure = "Sounds can't be played in this replay.", SomeFailed = "Some sounds can't be played in this replay.";
        /// <summary>In milliseconds. Making a few milliseconds of a sound takes far less.</summary>
        private const int Patience = 2000;
        /// <summary>In ticks at normal speed. Going on by more than this in one frame is a jump.</summary>
        private const int Jump = Ticks.PerSecond / 2;

        private static readonly string[] Buses = { "bus:/", "bus:/SFX", "bus:/Announcer", "bus:/Music", "bus:/UI", "bus:/Voice", "bus:/Ambience" };
        private static readonly GuardedStep _patches = new GuardedStep(GameAccess.PlaySounds, Patch);
        private static bool _patched;
        /// <summary>The one that uses the game's sound engine now.</summary>
        private static ReplaySounds _open;

        private readonly SoundReport _report = new SoundReport();
        private readonly Action<string> _off;
        private readonly Action _step, _follow;
        /// <summary>Both go when the sound ends, as they can hold a lot.</summary>
        private ClipShelf _shelf = new ClipShelf();
        private SoundMixer _mixer;
        private SoundMaker _maker;
        private SoundOut _out;
        /// <summary>Null when it couldn't be made. Then only wind, music and the like are missing.</summary>
        private BackdropMaker _backdrop;
        /// <summary>The game's files with sounds that the second engine hasn't got yet.</summary>
        private Queue<Action> _files;
        private bool _isOver, _isGone, _makerIsOver, _backdropIsOver, _knowsListener;
        /// <summary>The game's, before the replay and after it.</summary>
        private string _before, _after;
        private int _time;
        private bool _backward;
        /// <summary>What <see cref="Follow"/> was told, and when this frame began, by the <see cref="Stopwatch"/>.</summary>
        private (int Time, float Rate, Camera Camera, bool IsOwn) _shown;
        private long _frame;
        /// <summary>The report's lines, once the sound has ended.</summary>
        private string[] _lines;

        /// <param name="off">For the check report: what doesn't work, and why.</param>
        internal ReplaySounds(Action<string> off)
        {
            _off = off;
            _step = StepOn;
            _follow = FollowOn;
            _mixer = new SoundMixer(_shelf);
        }

        /// <summary>A hole is about to be put up. Its copies are made from now on, behind the loading screen.</summary>
        /// <param name="time">Where it will begin.</param>
        /// <param name="backward">It will go back from there.</param>
        /// <param name="about">For the report.</param>
        internal void Begin(HoleTimeline hole, double time, bool backward, HoleSounds about) => Guard(() =>
        {
            if (hole.Sounds.Count == 0)
                return;
            if (_maker == null)
                Open();
            _time = (int)Math.Min(Math.Max(time, 0), hole.Length);
            _maker.GoTo(_time, _backward = backward);
            _backdrop?.GoTo(_time, Settings.PlayMusic.Value);
            _maker.Want(hole, about);
        });

        /// <summary>The hole goes. Nothing of it is heard any more.</summary>
        internal void Leave() => Guard(() => _maker?.Want(null, null));

        /// <summary>Once a frame, also while something is loading.</summary>
        internal void Step()
        {
            _frame = Stopwatch.GetTimestamp();
            if (_maker != null)
                Guard(_step);
        }

        private void StepOn()
        {
            if (_files.Count > 0)
            {
                // One takes a few milliseconds.
                _files.Dequeue()();
                if (_files.Count > 0)
                    return;
                _maker.Start();
                _backdrop?.Start();
                _out = new SoundOut(RuntimeManager.CoreSystem, _mixer);
            }
            if (_out?.Problem is Exception problem)
                throw new InvalidOperationException("Making the sound stopped.", problem);
            if (!_backdropIsOver && _backdrop?.Problem is Exception behind)
            {
                _backdropIsOver = true;
                Say(SomeFailed, behind);
            }
            if (_makerIsOver || _maker.Problem == null)
                return;
            // What is there already is still played.
            _makerIsOver = true;
            Say(_shelf.Count > 0 ? SomeFailed : Failure, _maker.Problem);
        }

        /// <summary>Once a frame, when the camera is where it is in it.</summary>
        /// <param name="time">What the frame shows, in ticks.</param>
        /// <param name="rate">How fast time goes on from here, below 0 in reverse, and 0 when it stands still.</param>
        /// <param name="isOwn">It is the view of the player who recorded the replay.</param>
        internal void Follow(int time, float rate, Camera camera, bool isOwn)
        {
            if (_maker == null)
                return;
            _shown = (time, rate, camera, isOwn);
            Guard(_follow);
        }

        private void FollowOn()
        {
            (int time, float rate, Camera camera, bool isOwn) = _shown;
            if (!_knowsListener)
                LookAtListener(camera);
            Transform ear = camera.transform;
            _mixer.Ear(ear.position, ear.rotation, isOwn);
            SoundLevels levels = ViewerSession.IsMuted ? default : Settings.SoundLevels;
            _mixer.Levels = levels;
            _backdrop?.Follow(time, ear.right, Settings.PlayMusic.Value);
            // The time goes by how long the last frame took, so it is the one of this frame's beginning.
            _mixer.Clock.Post(_frame, time, rate);
            // While it stands still it stays as it was.
            bool backward = rate == 0 ? _backward : rate < 0;
            int passed = backward ? _time - time : time - _time;
            if (backward != _backward || passed < 0 || passed > Jump * Math.Max(1, Math.Abs(rate)))
                _maker.GoTo(time, backward);
            else
                _shelf.At(time);
            _time = time;
            _backward = backward;
        }

        /// <summary>For the check report.</summary>
        internal IEnumerable<string> Lines() => _lines ?? MakeLines();

        private IEnumerable<string> MakeLines()
        {
            foreach (string line in _report.Lines())
                yield return line;
            if (_shelf.Count > 0)
                yield return FormattableString.Invariant($"{_shelf.Count} copies are kept, {_shelf.Size / 1e6:0.0} MB.");
            if (_out != null)
                yield return FormattableString.Invariant($"On the way to the speakers: at least {_out.Least:0.0} ms ready, {_out.Gaps} gaps, 10 ms made in {_out.Slowest:0.00} ms at most, begun anew {_mixer.Clock.Starts} times. {_mixer.Backdrops.Gaps} gaps in wind, music and the like.");
            if (Fmod.Kept > 0)
                yield return $"The sound engine kept {Fmod.Kept} effects.";
            if (Direct.Problem != null)
                yield return $"Not called directly: {Direct.Problem}";
            if (_before != null)
                yield return $"The game's own volumes: {_before} before, {_after ?? "unknown"} after.";
        }

        /// <summary>The replay closes, or the game's sound engine does.</summary>
        public void Dispose()
        {
            if (_isGone)
                return;
            _isGone = _isOver = true;
            if (ReferenceEquals(_open, this))
                _open = null;
            SoundMaker maker = _maker;
            BackdropMaker backdrop = _backdrop;
            try
            {
                _out?.Dispose();
                if (_before != null)
                    _after = Volumes();
            }
            finally
            {
                _maker = null;
                _backdrop = null;
                maker?.StopSoon();
                backdrop?.StopSoon();
                // An engine that is still used must not be let go of, nor one while another is used.
                bool isStill = maker == null || maker.Stop(Patience);
                isStill &= backdrop == null || backdrop.Stop(Patience);
                if (!isStill)
                    throw new TimeoutException("A thread that makes sounds didn't end, so the engines stay.");
                maker?.Dispose();
                backdrop?.Dispose();
                _lines = MakeLines().ToArray();
                // All of them hold the copies.
                _shelf = null;
                _mixer = null;
                _out = null;
            }
        }

        private void Open()
        {
            if (!GameAccess.Works(GameAccess.PlaySounds))
                throw new NotSupportedException("This version of the game doesn't have all that it needs.");
            if (!_patched)
                _patched = _patches.Run();
            if (!_patched)
                throw new NotSupportedException(_patches.Problem);
            _open?.Dispose();
            _before = Volumes();
            // From here on it has to be let go of before the game's own engine.
            _open = this;
            _maker = new SoundMaker(RuntimeManager.CoreSystem, _shelf, _mixer, _report);
            LoadPlugins(_maker.Core);
            string[] files = BankFiles().ToArray();
            if (files.Length == 0)
                throw new FileNotFoundException("The game's files with sounds weren't found.");
            _files = new Queue<Action>(files.Select(file => (Action)(() => _maker.Load(file))));
            try
            {
                _backdrop = new BackdropMaker(RuntimeManager.CoreSystem, _mixer.Backdrops, _report);
                _maker.Planned = _backdrop.Want;
                LoadPlugins(_backdrop.Core);
                foreach (string file in files)
                    _files.Enqueue(() => LoadBehind(file));
            }
            catch (Exception e)
            {
                GiveUpBehind(e);
            }
        }

        private void LoadBehind(string file)
        {
            try
            {
                _backdrop?.Load(file);
            }
            catch (Exception e)
            {
                GiveUpBehind(e);
            }
        }

        /// <summary>Before it has started. All other sounds are played without it.</summary>
        private void GiveUpBehind(Exception e)
        {
            BackdropMaker backdrop = _backdrop;
            _backdrop = null;
            _maker.Planned = null;
            Say(SomeFailed, e);
            backdrop?.Dispose();
        }

        /// <summary>Most sounds need none of them, and one that does can't be copied without.</summary>
        private void LoadPlugins(FMOD.System core)
        {
            try
            {
                GameAccess.SoundFields.LoadPlugins(core);
            }
            catch (Exception e)
            {
                _report.Note($"The sound engine's plug-ins can't be loaded: {MessageTally.Causes(e)}");
            }
        }

        /// <summary>Those that the game uses now, as there can be several languages: first the one with the names, then the one with the buses.</summary>
        private static IEnumerable<string> BankFiles()
        {
            string[] all = Directory.Exists(Application.streamingAssetsPath) ? Directory.GetFiles(Application.streamingAssetsPath, "*.bank", SearchOption.AllDirectories) : Array.Empty<string>();
            string[] used = Array.FindAll(all, file => RuntimeManager.HasBankLoaded(Path.GetFileNameWithoutExtension(file)));
            List<string> masters = FMODUnity.Settings.Instance.MasterBanks;
            return (used.Length > 0 ? used : all)
                .OrderBy(file => file.EndsWith(".strings.bank", StringComparison.OrdinalIgnoreCase) ? 0 : masters.Contains(Path.GetFileNameWithoutExtension(file)) ? 1 : 2)
                .ThenBy(file => file, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Only looked at, so that the report shows that nothing changed them.</summary>
        private static string Volumes()
        {
            var found = new List<string>();
            foreach (string name in Buses)
                found.Add(RuntimeManager.StudioSystem.getBus(name, out Bus bus).Ok() && bus.getVolume(out float volume).Ok() ? FormattableString.Invariant($"{volume:0.###}") : "none");
            return string.Join(" ", found);
        }

        /// <summary>The game can go by another thing than its camera for how far away a sound is. For now the report only says so.</summary>
        private void LookAtListener(Camera camera)
        {
            _knowsListener = true;
            var listener = camera.GetComponentInChildren<StudioListener>(true);
            if (listener == null)
                _report.Note("The hole's camera isn't where the game listens.");
            else if (listener.AttenuationObject != null)
                _report.Note($"The game goes by {listener.AttenuationObject.name} for how far away a sound is, {Vector3.Distance(listener.AttenuationObject.transform.position, camera.transform.position):0.0} m from the camera.");
        }

        private void Guard(Action step)
        {
            if (_isOver)
                return;
            try
            {
                step();
            }
            catch (Exception e)
            {
                _isOver = true;
                Say(Failure, e);
                try
                {
                    Dispose();
                }
                catch (Exception closing)
                {
                    Plugin.Log?.LogError($"Letting go of the sounds failed ({MessageTally.Causes(closing)}).\n{closing.StackTrace}");
                }
            }
        }

        private void Say(string what, Exception e)
        {
            Plugin.Log?.LogError($"Failed: {GameAccess.PlaySounds} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _off?.Invoke($"{GameAccess.PlaySounds} ({MessageTally.Causes(e)})");
            Notices.Show(what);
        }

        private static void Patch()
        {
            Plugin.Harmony.Patch(AccessTools.Method(typeof(RuntimeManager), "OnDestroy"), prefix: new HarmonyMethod(typeof(ReplaySounds), nameof(BeforeEngineCloses)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(RuntimeManager), "OnApplicationPause"),
                new HarmonyMethod(typeof(ReplaySounds), nameof(BeforeEnginePauses)), new HarmonyMethod(typeof(ReplaySounds), nameof(AfterEngineGoesOn)));
        }

        private static void BeforeEngineCloses()
        {
            try
            {
                _open?.Dispose();
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"Letting go of the sounds failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            }
        }

        // By position: the name of the game's parameter may change.

        private static void BeforeEnginePauses(bool __0)
        {
            if (__0)
                _open?._out?.Pause(true);
        }

        private static void AfterEngineGoesOn(bool __0)
        {
            if (!__0)
                _open?._out?.Pause(false);
        }
    }
}
