using System;
using System.Collections.Generic;
using System.Threading;
using FMOD;
using FMOD.Studio;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
using Thread = System.Threading.Thread;
using ThreadPriority = System.Threading.ThreadPriority;

namespace ReplayViewer
{
    /// <summary>
    /// Plays what goes on behind a hole, such as wind and music, a little ahead of when it's heard, on a thread and in an engine
    /// of its own. That engine's time only goes by when more is needed. So these sounds go on evenly, whatever is copied at the
    /// same time, and stand still when the replay does.
    /// </summary>
    internal sealed class BackdropMaker : IDisposable
    {
        /// <summary>In samples: how much is ready.</summary>
        private const int Ahead = SoundClip.Rate / 4;
        /// <summary>In samples: more than the engine ever makes at once.</summary>
        private const int MostAtOnce = 8192;
        /// <summary>In milliseconds of real time.</summary>
        private const int Rest = 4, MostToBegin = 10000, MostInAStep = 50;
        private const string Panning = "Panning", HurryUp = "Hurry Up", Wind = "Wind Speed";

        private sealed class Playing
        {
            internal Backdrop Of;
            internal SoundAbout About;
            internal EventInstance Instance;
            internal ChannelGroup Group;
            internal SoundTap Tap;
            /// <summary>Null until it can be listened to.</summary>
            internal BackdropFeed.Track Track;
            internal float[] Values;
            internal float Panned = float.NaN;
            internal bool IsLeaving;
            /// <summary>In milliseconds, while the engine's time went by.</summary>
            internal double Waited;
        }

        private readonly SecondEngine _engine;
        private readonly BackdropFeed _feed;
        private readonly SoundReport _report;
        private readonly Thread _thread;
        private readonly object _lock = new object();
        // What the other threads have said.
        private HoleTimeline _nextHole;
        private SoundPlan _nextPlan;
        private bool _isOther, _hasMusic;
        private int _time;
        private Vector3 _right = Vector3.right;
        private volatile bool _stop;
        private volatile Exception _problem;

        // Only for the thread.
        private readonly List<Playing> _all = new List<Playing>();
        private readonly Dictionary<Sound, SoundAbout> _known = new Dictionary<Sound, SoundAbout>();
        private HoleTimeline _hole;
        private SoundPlan _plan;
        /// <summary>The engine's clock at the beginning of the feed.</summary>
        private long _base;
        /// <summary>When the engine's time went by last, by the Stopwatch.</summary>
        private long _stepped;

        /// <summary>On the game's thread, as everything but its work.</summary>
        internal BackdropMaker(FMOD.System game, BackdropFeed feed, SoundReport report)
        {
            _engine = new SecondEngine(game, () => _stop);
            _feed = feed;
            _report = report;
            _thread = new Thread(Work) { IsBackground = true, Name = "ReplayViewer backdrop", Priority = ThreadPriority.Normal };
        }

        internal FMOD.System Core => _engine.Core;

        /// <summary>What ended the work before its time.</summary>
        internal Exception Problem => _problem;

        /// <summary>One of the game's files with sounds. Before it starts.</summary>
        internal void Load(string file) => _engine.Load(file);

        internal void Start() => _thread.Start();

        /// <summary>Another hole and what is played in it, or none. From any thread. What was there is silent at once.</summary>
        internal void Want(HoleTimeline hole, SoundPlan plan)
        {
            lock (_lock)
            {
                (_nextHole, _nextPlan, _isOther) = (hole, plan, true);
                _feed.Tracks = Array.Empty<BackdropFeed.Track>();
            }
        }

        /// <summary>Once a frame.</summary>
        /// <param name="time">The replay's, in ticks.</param>
        /// <param name="right">Where the camera's right is, as wind comes from a side.</param>
        internal void Follow(int time, Vector3 right, bool hasMusic)
        {
            lock (_lock)
                (_time, _right, _hasMusic) = (time, right, hasMusic);
        }

        /// <summary>The next hole begins there. Until it's shown nobody says where the camera is.</summary>
        internal void GoTo(int time, bool hasMusic)
        {
            lock (_lock)
                (_time, _hasMusic) = (time, hasMusic);
        }

        /// <summary>It should end, and nobody waits for that yet.</summary>
        internal void StopSoon() => _stop = true;

        /// <summary>False when it doesn't end in time. Its engine must stay then.</summary>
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
                while (!_stop)
                {
                    Look();
                    Go();
                    Thread.Sleep(Rest);
                }
            }
            catch (OperationCanceledException)
            {
                // It was told to stop.
            }
            catch (Exception e)
            {
                _problem = e;
            }
            finally
            {
                // After an error what is ready is still heard, and its end fades out.
                if (_problem == null)
                    lock (_lock)
                        _feed.Tracks = Array.Empty<BackdropFeed.Track>();
                foreach (Playing one in _all)
                    LetGo(one);
                _all.Clear();
            }
        }

        /// <summary>Begins what should be there by now, sets it as it was then, and ends the rest.</summary>
        private void Look()
        {
            int time;
            Vector3 right;
            bool hasMusic;
            bool isOther;
            lock (_lock)
            {
                (time, right, hasMusic, isOther) = (_time, _right, _hasMusic, _isOther);
                if (isOther)
                {
                    (_hole, _plan, _isOther) = (_nextHole, _nextPlan, false);
                    (_nextHole, _nextPlan) = (null, null);
                }
            }
            // Not in the lock, as the game's thread can wait for that.
            if (isOther)
            {
                _known.Clear();
                foreach (Playing one in _all)
                    LetGo(one);
                _all.Clear();
            }
            if (_plan != null)
                foreach (Backdrop one in _plan.Backdrops)
                {
                    bool isWanted = one.IsThere(time, _plan.Length) && (hasMusic || one.Group != SoundGroup.Music);
                    Playing playing = PlayingOf(one);
                    if (isWanted && playing == null)
                        Begin(one, time);
                    else if (!isWanted && playing != null)
                        playing.IsLeaving = true;
                }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                Playing one = _all[i];
                // It fades out first, unless the replay stands still and nobody hears it anyway.
                if (one.IsLeaving && (one.Track == null || one.Track.Now == 0))
                {
                    LetGo(one);
                    _all.RemoveAt(i);
                    Tell();
                    continue;
                }
                if (one.Track != null)
                    one.Track.Volume = one.IsLeaving ? 0 : one.Of.Volume(time);
                if (!one.IsLeaving)
                    Set(one, time, right);
            }
        }

        private Playing PlayingOf(Backdrop of)
        {
            foreach (Playing one in _all)
                if (one.Of == of && !one.IsLeaving)
                    return one;
            return null;
        }

        private void Begin(Backdrop of, int time)
        {
            if (!_known.TryGetValue(of.Of, out SoundAbout about))
            {
                _hole.Sounds.TryGetNumber(of.Of.Key, out SoundNameSample number);
                _known.Add(of.Of, about = _engine.About(of.Of.Key, number));
            }
            // It couldn't be played before.
            if (about == null)
                return;
            try
            {
                // Music that hurries already has no need for the way there.
                float[] values = Array.ConvertAll(about.Settings, setting => of.ValueAt(setting, time) is float value && value > 0 && setting.Name == HurryUp ? setting.Most : of.ValueAt(setting, time));
                _all.Add(new Playing { Of = of, About = about, Values = values, Instance = _engine.Make(about, values) });
            }
            catch (FmodException e)
            {
                GiveUp(of, e);
            }
        }

        private void GiveUp(Backdrop of, Exception e)
        {
            _known[of.Of] = null;
            _report.Failed(of.Of.Key, MessageTally.Causes(e));
        }

        private void Set(Playing one, int time, Vector3 right)
        {
            SoundAbout.Setting[] settings = one.About.Settings;
            for (int i = 0; i < settings.Length; i++)
            {
                float value = one.Of.ValueAt(settings[i], time);
                if (settings[i].Name == HurryUp)
                {
                    // It can't be calmed down again, so then it begins anew.
                    if (value <= 0 && one.Values[i] > 0)
                        one.IsLeaving = true;
                    if (value <= one.Values[i])
                        continue;
                }
                if (Math.Abs(value - one.Values[i]) > 1e-4f)
                    Direct.Set(one.Instance, settings[i].Name, one.Values[i] = value, false);
            }
            // As the game does it in every frame.
            if (one.Of.Group != SoundGroup.Ambience)
                return;
            double angle = Array.Exists(settings, setting => setting.Name == Wind) ? _hole.Info.WindAngle * Math.PI / 180 : 0;
            var from = new Vector3((float)Math.Sin(angle), 0, (float)Math.Cos(angle));
            float panned = 1 - Vector3.Dot(from, right);
            if (!(Math.Abs(panned - one.Panned) > 1e-3f) && !float.IsNaN(one.Panned))
                return;
            one.Panned = panned;
            // Lava has no such setting, and says so.
            Direct.Set(one.Instance, Panning, panned, false);
        }

        /// <summary>Makes what is needed by now.</summary>
        private void Go()
        {
            while (!_stop)
            {
                bool isBeginning = false, isUp = false;
                for (int i = _all.Count - 1; i >= 0; i--)
                {
                    Playing one = _all[i];
                    if (one.Track == null && !TryListen(one))
                        isBeginning |= _all.Contains(one);
                    isUp |= one.Track != null;
                }
                if (isUp ? _feed.Written - _feed.Read >= Ahead : !isBeginning)
                    return;
                Step(isUp);
                if (isBeginning)
                    Thread.Sleep(1);
                lock (_lock)
                    if (_isOther)
                        return;
            }
        }

        private void Step(bool isUp)
        {
            long clock = (long)_engine.Clock();
            // Nothing is heard of what goes by before there is a sound.
            if (!isUp)
                _base = clock - _feed.Written;
            long place = clock - _base;
            foreach (Playing one in _all)
                if (one.Track != null)
                {
                    // The engine skips what is silent.
                    Clear(one.Track.Left, place);
                    Clear(one.Track.Right, place);
                    one.Tap.At((ulong)clock);
                }
            long now = Stopwatch.GetTimestamp();
            // While enough is ready nothing goes by, and a sound can't come up either.
            double passed = Math.Min((now - _stepped) * 1000.0 / Stopwatch.Frequency, MostInAStep);
            _stepped = now;
            foreach (Playing one in _all)
                if (one.Track == null)
                    one.Waited += passed;
            _engine.Step();
            foreach (Playing one in _all)
                if (one.Tap?.Problem != null)
                    throw new EngineStoppedException("Listening in failed.", one.Tap.Problem);
            long after = (long)_engine.Clock();
            if (isUp)
                _feed.Written = after - _base;
        }

        private static void Clear(float[] side, long place)
        {
            int from = (int)(place % BackdropFeed.Room), first = Math.Min(MostAtOnce, BackdropFeed.Room - from);
            Array.Clear(side, from, first);
            Array.Clear(side, 0, MostAtOnce - first);
        }

        /// <summary>Once the engine has set it up, it is listened to and let go of.</summary>
        private bool TryListen(Playing one)
        {
            if (!one.Instance.getChannelGroup(out one.Group).Ok())
            {
                if (one.Waited < MostToBegin)
                    return false;
                GiveUp(one.Of, new TimeoutException("It never came up."));
                LetGo(one);
                _all.Remove(one);
                return false;
            }
            try
            {
                one.Tap = new SoundTap(_engine.Core, null);
                one.Group.addDSP(CHANNELCONTROL_DSP_INDEX.HEAD, one.Tap.Dsp).Must("listening in on it");
                var track = new BackdropFeed.Track(one.Of.Group);
                one.Tap.Passes = (samples, length, channels, at) => Keep(track, samples, length, channels, at - _base);
                one.Instance.setPaused(false).Must("letting go of it");
                one.Track = track;
                Tell();
                return true;
            }
            catch (FmodException e)
            {
                GiveUp(one.Of, e);
                LetGo(one);
                _all.Remove(one);
                return false;
            }
        }

        private static void Keep(BackdropFeed.Track track, float[] samples, int length, int channels, long place)
        {
            int second = channels > 1 ? 1 : 0;
            bool isNew = track.Begins == long.MaxValue;
            if (place < 0)
                return;
            for (int i = 0; i < Math.Min(length, MostAtOnce); i++)
            {
                int at = (int)((place + i) % BackdropFeed.Room);
                track.Left[at] = samples[i * channels];
                track.Right[at] = samples[i * channels + second];
                if (isNew && (Math.Abs(track.Left[at]) > SoundTap.Quiet || Math.Abs(track.Right[at]) > SoundTap.Quiet))
                {
                    track.Begins = place + i;
                    isNew = false;
                }
            }
        }

        /// <summary>Says which there are, unless somebody has asked for another hole.</summary>
        private void Tell()
        {
            lock (_lock)
                if (!_isOther)
                    _feed.Tracks = _all.FindAll(one => one.Track != null).ConvertAll(one => one.Track).ToArray();
        }

        private static void LetGo(Playing one)
        {
            SecondEngine.LetGo(ref one.Tap, one.Instance, one.Group);
            SecondEngine.End(one.Instance);
        }
    }
}
