using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ReplayViewer
{
    /// <summary>
    /// Makes the copies that a replay needs, on a thread of its own: the only one that uses the second engine from when it
    /// starts until it has ended. What comes next in the replay is copied first.
    /// </summary>
    internal sealed class SoundMaker : IDisposable
    {
        /// <summary>In milliseconds.</summary>
        private const int Rest = 15;
        /// <summary>When so many in a row can't be copied, the others can't either.</summary>
        private const int MostFailures = 25;
        /// <summary>What the report calls a hole's first seconds. In ticks.</summary>
        private const int First = 5 * Ticks.PerSecond;

        private readonly SecondEngine _engine;
        private readonly ClipShelf _shelf;
        private readonly SoundMixer _mixer;
        private readonly SoundReport _report;
        private readonly Thread _thread;
        private readonly object _lock = new object();
        private HoleTimeline _hole;
        private HoleSounds _about;
        private bool _isOther;
        /// <summary>Where the replay is, and whether it goes back from there.</summary>
        private (int At, bool Backward) _time;
        private volatile bool _stop;
        private volatile Exception _problem;

        // Only for the thread.
        private readonly Dictionary<string, SoundAbout> _known = new Dictionary<string, SoundAbout>(FileText.Keys);
        /// <summary>For each sound of the hole that has several takes: the first of them that was made, and how many were the same as that, or below 0 when one wasn't.</summary>
        private readonly Dictionary<CopyKey, (SoundClip Clip, int Same)> _takes = new Dictionary<CopyKey, (SoundClip, int)>();
        /// <summary>Sounds of which a take couldn't be copied, so nobody tries the others.</summary>
        private readonly HashSet<CopyKey> _bad = new HashSet<CopyKey>();
        /// <summary>The copies for the first seconds that aren't there yet.</summary>
        private readonly HashSet<CopyKey> _first = new HashSet<CopyKey>();
        private HoleSounds _current;
        private long _wanted;
        private int _failures;

        /// <summary>On the game's thread, as everything but its work.</summary>
        internal SoundMaker(FMOD.System game, ClipShelf shelf, SoundMixer mixer, SoundReport report)
        {
            _engine = new SecondEngine(game, () => _stop);
            _shelf = shelf;
            _mixer = mixer;
            _report = report;
            _thread = new Thread(Work) { IsBackground = true, Name = "ReplayViewer copies", Priority = ThreadPriority.BelowNormal };
        }

        internal FMOD.System Core => _engine.Core;

        /// <summary>Told what is played in a hole as soon as it's known, on the thread that makes the copies. Before it starts.</summary>
        internal Action<HoleTimeline, SoundPlan> Planned;

        /// <summary>What ended the work before its time.</summary>
        internal Exception Problem => _problem;

        /// <summary>One of the game's files with sounds. Before it starts.</summary>
        internal void Load(string file) => _engine.Load(file);

        internal void Start() => _thread.Start();

        /// <summary>Another hole, or none. Its sounds are played as soon as it is known what they are.</summary>
        /// <param name="about">For the report.</param>
        internal void Want(HoleTimeline hole, HoleSounds about)
        {
            lock (_lock)
            {
                (_hole, _about, _isOther) = (hole, about, true);
                // Not in its own time, as nothing of the hole before may be heard.
                _mixer.Play(null, null, null);
                Planned?.Invoke(null, null);
            }
        }

        /// <summary>Where the replay is, in ticks, and which way it goes from there.</summary>
        internal void GoTo(int time, bool backward)
        {
            // Both at once, or the shelf could be told an older time after this one.
            lock (_lock)
            {
                _time = (time, backward);
                _shelf.GoTo(time, backward);
            }
        }

        /// <summary>It should end, and nobody waits for that yet.</summary>
        internal void StopSoon() => _stop = true;

        /// <summary>False when it doesn't end in time. The second engine must stay then.</summary>
        internal bool Stop(int milliseconds)
        {
            StopSoon();
            return !_thread.IsAlive || _thread.Join(milliseconds);
        }

        /// <summary>Only after it has stopped.</summary>
        public void Dispose() => _engine.Dispose();

        private void Work()
        {
            try
            {
                _engine.Prepare();
                Measure();
                while (!_stop)
                {
                    TakeHole();
                    CopyKey next = _shelf.Next();
                    if (next != null)
                        Make(next);
                    else
                    {
                        if (_current != null && _current.AllReady < 0)
                            (_current.AllReady, _current.WasFull) = (Since(_wanted), _shelf.IsFull);
                        Thread.Sleep(Rest);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // It was told to stop.
            }
            catch (Exception e)
            {
                _problem = e;
                PlayOn();
            }
        }

        /// <summary>Without the engine: what there are copies of already is still played, in the other holes, too.</summary>
        private void PlayOn()
        {
            try
            {
                while (!_stop)
                {
                    TakeHole();
                    Thread.Sleep(Rest);
                }
            }
            catch (Exception e)
            {
                _report.Note($"No other hole's sounds can be played: {MessageTally.Causes(e)}");
            }
        }

        private static double Since(long stamp) => (Stopwatch.GetTimestamp() - stamp) * 1000.0 / Stopwatch.Frequency;

        /// <summary>Without it the sides are a good guess.</summary>
        private void Measure()
        {
            long from = Stopwatch.GetTimestamp();
            try
            {
                var lines = new List<string>();
                _mixer.Law = PanMeter.Measure(_engine, lines);
                _report.Note(FormattableString.Invariant($"Sides and distance measured in {Since(from):N0} ms: {string.Join("; ", lines)}."));
            }
            catch (Exception e) when (!(e is OperationCanceledException || e is EngineStoppedException))
            {
                _report.Note($"Sides and distance couldn't be measured, so they are a guess: {MessageTally.Causes(e)}");
            }
        }

        private void TakeHole()
        {
            HoleTimeline hole;
            lock (_lock)
            {
                if (!_isOther)
                    return;
                (hole, _current, _isOther) = (_hole, _about, false);
                _hole = null;
            }
            _wanted = Stopwatch.GetTimestamp();
            _takes.Clear();
            _first.Clear();
            if (hole == null)
            {
                _shelf.Want(null);
                return;
            }
            SoundPlan plan = SoundPlan.Of(hole.Sounds, hole.Length, About);
            (_current.All, _current.Playable, _current.Copies, _current.Kept, _current.Unknown) = (hole.Sounds.Count, plan.Playable, plan.Copies, plan.Kept, plan.Unknown);
            _shelf.Want(plan);
            (int time, bool backward) at;
            lock (_lock)
            {
                at = _time;
                _shelf.GoTo(at.time, at.backward);
            }
            int from = at.backward ? at.time - First : at.time;
            foreach (PlannedSound sound in plan.All)
                if (sound.From >= from && sound.From < from + First)
                    _first.Add(sound.Copy);
            _first.RemoveWhere(_shelf.IsDone);
            if (_first.Count == 0)
                _current.FirstReady = Since(_wanted);
            lock (_lock)
                if (!_isOther)
                {
                    _mixer.Play(hole, plan, _current.Counts);
                    Planned?.Invoke(hole, plan);
                }
        }

        private SoundAbout About(string name, SoundNameSample number)
        {
            if (!_known.TryGetValue(name, out SoundAbout about) && _problem == null)
                _known.Add(name, about = _engine.About(name, number));
            return about;
        }

        private void Make(CopyKey key)
        {
            CopyKey any = key.With(0);
            bool hasOther = _takes.TryGetValue(any, out (SoundClip Clip, int Same) other);
            // It has been the same twice, so there is only the one.
            if (hasOther && other.Same >= 2)
                _shelf.Put(key, other.Clip);
            else if (_bad.Contains(any))
                GiveUp(key, other.Clip);
            else
                try
                {
                    long from = Stopwatch.GetTimestamp();
                    SoundClip clip = _engine.Copy(key);
                    _report.Copied(clip.Seconds, Since(from) / 1000);
                    bool isSame = hasOther && AreSame(clip, other.Clip);
                    _shelf.Put(key, isSame ? other.Clip : clip);
                    // One that goes on has no takes, and its copy can be big.
                    if (key.Script == null)
                        _takes[any] = !hasOther ? (clip, 0) : (other.Clip, isSame && other.Same >= 0 ? other.Same + 1 : -1);
                    _failures = 0;
                }
                catch (Exception e) when (!(e is OperationCanceledException || e is EngineStoppedException))
                {
                    _bad.Add(any);
                    GiveUp(key, other.Clip);
                    _report.Failed(key.About.Name, MessageTally.Causes(e));
                    // The settings that one had in the match can make it silent, which says nothing about the others.
                    if (!(e is SilentException && key.Script?.Of != null) && ++_failures == MostFailures)
                        throw new EngineStoppedException($"{MostFailures} sounds in a row couldn't be copied.", e);
                }
            if (_first.Remove(key) && _first.Count == 0)
                _current.FirstReady = Since(_wanted);
        }

        /// <summary>Another take of the same sound will do when there is one.</summary>
        private void GiveUp(CopyKey key, SoundClip other)
        {
            if (other != null)
                _shelf.Put(key, other);
            else
                _shelf.Fail(key);
        }

        private static bool AreSame(SoundClip a, SoundClip b) => a.Length == b.Length && a.Gain == b.Gain && a.Left.AsSpan().SequenceEqual(b.Left);
    }
}
