using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Makes the particles of one model look as they did at any moment. While the replay runs forward, the engine plays them
    /// as it did in the match, and nothing is asked of it but to start and stop. For everything else they are built anew: they
    /// start over with the same pattern and are taken through the time up to that moment (<see cref="AgePlan"/>).
    /// </summary>
    internal sealed class RigParticles
    {
        private const int None = -1;
        /// <summary>Things that stay behind are laid out by going the way again in steps, so many a second and in all.</summary>
        private const int StepsPerSecond = 30, MostSteps = 45;
        /// <summary>For how many seconds after the last was emitted the way is still gone: until that is surely over.</summary>
        private const float Beyond = .05f;
        /// <summary>A way shorter than this, in metres, isn't worth going again.</summary>
        private const float Moved = .05f;
        /// <summary>How many particles come at most from the way of one step: some things are suddenly somewhere else.</summary>
        private const int MostOnTheWay = 100;
        /// <summary>One that is ahead by less than this when the replay turns round goes on from there. Nobody sees that.</summary>
        private const int Ahead = Ticks.PerSecond / 10;

        /// <summary>What one unit shows.</summary>
        private struct Playing
        {
            /// <summary>Which of its runs, or <see cref="None"/>.</summary>
            internal int Run;
            /// <summary>What time that is from, unless the engine plays it.</summary>
            internal int At;
            internal bool ByEngine;
            /// <summary>It was told to emit nothing more.</summary>
            internal bool Stopped;
            /// <summary>The engine plays it on although the replay goes back.</summary>
            internal bool Loose;
        }

        // The way of a thing while its particles are laid out: in the middle of each step, and at the end.
        private static readonly Vector3[] _places = new Vector3[MostSteps + 2];
        private static readonly Quaternion[] _turns = new Quaternion[MostSteps + 2];

        internal readonly RigSystems Kind;
        private readonly EffectPlayer _player;
        private readonly Transform _root;
        // By system.
        private readonly ParticleSystem[] _systems;
        private readonly float[] _speeds;
        /// <summary>Which ones were kept from emitting anything.</summary>
        private readonly bool[] _quiet;
        /// <summary>For those that emit by how far they go: how many for each metre, and how much of the next one is due.</summary>
        private readonly ParticleSystem.MinMaxCurve[] _rates;
        private readonly float[] _due;
        // By unit.
        private readonly Playing[] _now;
        private ParticleUnit[] _units = Array.Empty<ParticleUnit>();
        private EntityTrack _mover;
        /// <summary>For the check report: which effect it shows, or 0 for one that isn't an effect, and what was noted of it last.</summary>
        private long _who;
        private int _quarter;
        /// <summary>What is time 0 for the runs.</summary>
        private int _zero;
        /// <summary>The engine plays all that there is, and nothing changes before the time below.</summary>
        private bool _byEngine;
        private int _next;
        /// <summary>The time that all of it is from, while the replay stands still.</summary>
        private int _done;

        internal RigParticles(RigShape shape, RigSystems kind, EffectPlayer player)
        {
            Kind = kind;
            _player = player;
            _root = shape.Root;
            int count = kind.Nodes.Length;
            _systems = new ParticleSystem[count];
            _speeds = new float[count];
            _quiet = new bool[count];
            _rates = new ParticleSystem.MinMaxCurve[count];
            _due = new float[count];
            _now = new Playing[count];
            for (int i = 0; i < count; i++)
            {
                _systems[i] = shape.Parts[kind.Nodes[i].At].Particles;
                _speeds[i] = 1;
            }
        }

        /// <summary>
        /// There is no time to build it anew while the replay goes back. Nothing of it shows then but loops, which the engine
        /// plays on.
        /// </summary>
        internal bool IsHidden { get; private set; }
        /// <summary>Some of it should show and has nothing yet, as it has only just come into view.</summary>
        internal bool IsBlank { get; private set; }

        /// <summary>Follows another thing from now on. Nothing of it shows yet.</summary>
        /// <param name="seed">Says what its patterns are, so that they are the same each time it is shown.</param>
        /// <param name="mover">Whose way the model goes. Null for one that never moves.</param>
        /// <param name="zero">When the times of the units begin.</param>
        /// <param name="who">Tells one effect from another in the check report. 0 for what isn't an effect.</param>
        internal void Follow(ParticleUnit[] units, uint seed, EntityTrack mover, int zero = 0, long who = 0)
        {
            Leave();
            _who = who;
            _units = units;
            _mover = mover;
            _zero = zero;
            if (units.Length == 0)
                return;
            for (int i = 0; i < units.Length; i++)
                _now[i].Run = None;
            // Unity only takes this while nothing of the system is left.
            for (int i = 0; i < _systems.Length; i++)
                if (Kind.AreRandom[i])
                    _systems[i].randomSeed = SeedOf(seed, i);
            _player.Enter(this);
        }

        /// <summary>Nothing of it shows any more.</summary>
        internal void Leave()
        {
            // First: when the rest fails, as its systems are gone, nothing asks for them any more.
            if (_units.Length > 0)
                _player.Leave(this);
            for (int u = 0; u < _units.Length; u++)
                Clear(u);
            _units = Array.Empty<ParticleUnit>();
            _byEngine = false;
            _done = int.MinValue;
            _quarter = 0;
            IsHidden = IsBlank = false;
        }

        /// <summary>Nothing of it shows any more, and what should show is built anew.</summary>
        internal void StartOver()
        {
            for (int u = 0; u < _units.Length; u++)
                Clear(u);
            _byEngine = false;
            _done = int.MinValue;
        }

        /// <summary>Something has failed. It isn't asked anything any more until it follows another thing.</summary>
        internal void GiveUp() => _units = Array.Empty<ParticleUnit>();

        /// <summary>
        /// Brings about what this frame shows, as far as that costs nothing. When something has to be built anew, it asks for
        /// that. To be called in every frame, once the model is in its place and its parts are on or off.
        /// </summary>
        internal void Show()
        {
            if (_units.Length == 0)
                return;
            int time = _player.Time - _zero;
            if (_player.RunsOn)
            {
                if (_who != 0 && _byEngine && _player.Report != null)
                    Note();
                if (!_byEngine || time >= _next)
                    PlayOn(time);
                return;
            }
            if (time == _done)
                return;
            _byEngine = false;
            bool isDone = true;
            IsBlank = false;
            for (int u = 0; u < _units.Length; u++)
            {
                ref Playing now = ref _now[u];
                int run = ParticleRun.At(_units[u].Runs, time);
                if (run < 0)
                {
                    Clear(u);
                    continue;
                }
                if (now.ByEngine && !(now.Loose && _player.Turns))
                    Hold(u);
                isDone &= now.Run == run && now.At == time;
                IsBlank |= now.Run == None;
            }
            if (isDone)
                _done = time;
            else if (!_player.Turns)
                _player.Ask(this);
        }

        /// <summary>Builds all of it anew that isn't as it should be.</summary>
        internal void Build()
        {
            int time = _player.Time - _zero;
            // The engine takes it from the frame before to this one.
            int to = _player.RunsOn ? _player.Before - _zero : time;
            bool byEngine = true;
            for (int u = 0; u < _units.Length; u++)
            {
                ref Playing now = ref _now[u];
                int run = ParticleRun.At(_units[u].Runs, time);
                if (run < 0 || now.ByEngine && now.Run == run && !now.Loose)
                    continue;
                if (now.Loose)
                {
                    // How far the engine has taken it says nothing.
                    now.Loose = now.ByEngine = false;
                    now.At = int.MinValue;
                }
                if (now.Run != run || now.At != to && !(_player.RunsOn && now.At > to && now.At - to <= Ahead))
                    Build(u, run, to);
                if (_player.RunsOn)
                {
                    GoOn(u);
                    // It may have stopped since the frame before.
                    if (!now.Stopped && _units[u].Runs[run].Stop <= time)
                        StopEmitting(u);
                }
                byEngine &= now.ByEngine;
            }
            IsHidden = IsBlank = false;
            _byEngine = _player.RunsOn && byEngine;
            _next = _byEngine ? NextChange(time) : 0;
            _done = _player.RunsOn ? int.MinValue : time;
        }

        /// <summary>It has to be built anew, and there is no time for that in this frame. What it shows is from another time.</summary>
        internal void Wait()
        {
            for (int u = 0; u < _units.Length; u++)
                if (!_now[u].ByEngine)
                    Clear(u);
        }

        /// <summary>
        /// While the replay goes back there is no time for it. A loop that has been running for longer than its window looks the
        /// same at any time, more or less, so it runs forward: that is better than none.
        /// </summary>
        internal void Hide()
        {
            int time = _player.Time - _zero;
            IsHidden = true;
            _done = int.MinValue;
            for (int u = 0; u < _units.Length; u++)
            {
                ref Playing now = ref _now[u];
                ParticleUnit unit = _units[u];
                int run = ParticleRun.At(unit.Runs, time);
                bool isLoose = run >= 0 && unit.Loops && unit.Runs[run].Stop > time && time - (long)unit.Runs[run].Start > Ticks.From(unit.Window);
                if (!isLoose)
                {
                    if (now.Run != None)
                        Clear(u);
                    continue;
                }
                if (now.Loose && now.Run == run)
                    continue;
                if (now.Run == run)
                    GoOn(u);
                else
                    Start(u, run);
                now.Loose = true;
            }
        }

        /// <summary>When the last of what shows began, for telling which is the newest. <see cref="int.MinValue"/> when nothing does.</summary>
        internal int Newest()
        {
            int newest = int.MinValue;
            for (int u = 0; u < _units.Length; u++)
            {
                int run = ParticleRun.At(_units[u].Runs, _player.Time - _zero);
                if (run >= 0)
                    newest = Math.Max(newest, _units[u].Runs[run].Start + _zero);
            }
            return newest;
        }

        // For the check report: as nobody can tell by looking, the particles that there are at every full quarter of a second
        // are counted while it is played and again when it is built anew at that age.

        private const int Quarter = Ticks.PerSecond / 4, Near = Ticks.PerSecond / 60;

        private void Note()
        {
            if (!TryQuarter(_player.Before - _zero, out int start, out int quarter) || quarter == _quarter)
                return;
            _quarter = quarter;
            _player.Report.Played(_who, start, quarter, Count());
        }

        /// <summary>To be called once it was built anew.</summary>
        internal void Compare()
        {
            if (_who != 0 && !_player.RunsOn && TryQuarter(_player.Time - _zero, out int start, out int quarter))
                _player.Report.BuiltAt(Kind.Key, _who, start, quarter, Count());
        }

        /// <summary>
        /// Which quarter of a second it is since the last of it began. False between them, and while a loop isn't all there yet.
        /// </summary>
        private bool TryQuarter(int time, out int start, out int quarter)
        {
            start = int.MinValue;
            quarter = 0;
            foreach (ParticleUnit unit in _units)
            {
                int run = ParticleRun.At(unit.Runs, time);
                if (run < 0)
                    continue;
                int began = unit.Runs[run].Start;
                start = Math.Max(start, began);
                if (unit.Loops && time - began < Ticks.From(unit.Window))
                    return false;
            }
            if (start == int.MinValue)
                return false;
            quarter = (time - start + Quarter / 2) / Quarter;
            return quarter > 0 && Math.Abs(time - start - quarter * Quarter) <= Near;
        }

        private int Count()
        {
            int count = 0;
            foreach (ParticleSystem system in _systems)
                count += system.particleCount;
            return count;
        }

        /// <summary>The engine has to play at another speed.</summary>
        internal void ChangeSpeed()
        {
            for (int u = 0; u < _units.Length; u++)
                if (_now[u].ByEngine)
                    SetSpeed(u, _player.Speed);
        }

        private static uint SeedOf(uint seed, int system) => unchecked((seed + 1) * 2654435761u ^ (uint)(system + 1) * 40503u);

        private int NextChange(int time)
        {
            int next = ParticleRun.Never;
            foreach (ParticleUnit unit in _units)
                next = Math.Min(next, ParticleRun.NextChange(unit.Runs, time));
            return next;
        }

        private void PlayOn(int time)
        {
            _byEngine = true;
            _done = int.MinValue;
            IsHidden = false;
            for (int u = 0; u < _units.Length; u++)
            {
                ref Playing now = ref _now[u];
                ParticleRun[] runs = _units[u].Runs;
                int run = ParticleRun.At(runs, time);
                if (run < 0)
                {
                    Clear(u);
                    continue;
                }
                // What it left behind on the way back isn't where it should be.
                if (now.Loose)
                {
                    _byEngine = false;
                    continue;
                }
                if (now.Run != run && runs[run].Start + _zero >= _player.Before)
                    Start(u, run);
                if (now.Run != run || !now.ByEngine)
                    _byEngine = false;
                else if (!now.Stopped && runs[run].Stop <= time)
                    StopEmitting(u);
            }
            if (_byEngine)
                _next = NextChange(time);
            else
                _player.Ask(this);
        }

        // One unit

        private void Start(int u, int run)
        {
            Begin(u);
            SetSpeed(u, _player.Speed);
            ParticleUnit unit = _units[u];
            _systems[unit.Top].Play(unit.WithBelow);
            for (int i = 0; i < unit.Fed?.Length; i++)
                _systems[unit.Fed[i]].Play(false);
            _now[u].Run = run;
            _now[u].ByEngine = true;
        }

        /// <summary>Gets it ready to start: nothing is left of what was before, and it can emit again.</summary>
        private void Begin(int u)
        {
            Clear(u);
            ParticleUnit unit = _units[u];
            for (int i = unit.Top; i < unit.End; i++)
            {
                // Also of a particle that was only partly due by the way it had gone.
                _due[i] = 0;
                if (_quiet[i])
                    SetEmission(i, true);
                if (Kind.Nodes[i].IsRibbon)
                    Join(i, true);
            }
        }

        private void Clear(int u)
        {
            ref Playing now = ref _now[u];
            if (now.Run != None)
            {
                ParticleUnit unit = _units[u];
                _systems[unit.Top].Stop(unit.WithBelow, ParticleSystemStopBehavior.StopEmittingAndClear);
                for (int i = 0; i < unit.Fed?.Length; i++)
                    _systems[unit.Fed[i]].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            now = new Playing { Run = None };
        }

        /// <summary>
        /// From now on what there is fades. Its emission is switched off as well: a system that is stopped and then told to go
        /// on, by time or by a call, may emit again.
        /// </summary>
        private void StopEmitting(int u)
        {
            ParticleUnit unit = _units[u];
            _systems[unit.Top].Stop(unit.WithBelow, ParticleSystemStopBehavior.StopEmitting);
            for (int i = unit.Top; i < unit.End; i++)
            {
                Quieten(i);
                if (Kind.Nodes[i].IsRibbon)
                    Join(i, false);
            }
            _now[u].Stopped = true;
        }

        /// <summary>The engine doesn't move it any more. It is from the frame before now.</summary>
        private void Hold(int u)
        {
            ParticleUnit unit = _units[u];
            _systems[unit.Top].Pause(unit.WithBelow);
            for (int i = 0; i < unit.Fed?.Length; i++)
                _systems[unit.Fed[i]].Pause(false);
            ref Playing now = ref _now[u];
            now.ByEngine = now.Loose = false;
            now.At = _player.Before - _zero;
        }

        /// <summary>The engine plays it on from where it is.</summary>
        private void GoOn(int u)
        {
            ParticleUnit unit = _units[u];
            ref Playing now = ref _now[u];
            SetSpeed(u, _player.Speed);
            float age = AgeAt(now.At, unit.Runs[now.Run]);
            for (int i = unit.Top; i < unit.End; i++)
            {
                ref ParticleFacts facts = ref Kind.Nodes[i].Facts;
                if (facts.FedBy >= 0)
                {
                    _systems[i].Play(false);
                    continue;
                }
                // One that is over has nothing to go on with.
                if (!facts.Loops && age >= facts.Length)
                    continue;
                // One that has emitted all it does would start again.
                bool fades = now.Stopped || !facts.Loops && age >= facts.Delay + facts.Duration;
                if (fades)
                    Quieten(i);
                _systems[i].Play(false);
                if (fades)
                    _systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            for (int i = 0; i < unit.Fed?.Length; i++)
                _systems[unit.Fed[i]].Play(false);
            now.ByEngine = true;
        }

        private void Build(int u, int run, int time)
        {
            ParticleUnit unit = _units[u];
            ref Playing now = ref _now[u];
            ParticleRun of = unit.Runs[run];
            float age = AgeAt(time, of), stopped = of.Stop == ParticleRun.Never ? float.MaxValue : AgeAt(of.Stop, of);
            AgeStep step = AgePlan.For(now.Run == run ? AgeAt(now.At, of) : -1, age, stopped, unit.Loops, unit.Window, unit.Delay);
            if (step.Restart)
                Begin(u);
            SetSpeed(u, 1);
            if (step.Restart || step.Emit > 0)
            {
                // Only what comes late enough to be seen has to come where the thing was then.
                float from = age - step.Fade - step.Emit, last = Mathf.Clamp(unit.Emits + Beyond - from, 0, step.Emit);
                float first = Mathf.Clamp(age - unit.Life - from, 0, last);
                Age(unit, time - Ticks.From(step.Fade + step.Emit - last), from + last, first, last - first, step.Restart);
                if (step.Emit > last)
                    Simulate(unit, step.Emit - last, false);
            }
            bool stops = age >= stopped && !now.Stopped;
            if (stops)
                StopEmitting(u);
            // Also for no time at all: that is what leaves it standing still.
            if (step.Fade > 0 || stops)
                Simulate(unit, step.Fade, false);
            now.Run = run;
            now.At = time;
        }

        private static float AgeAt(int time, in ParticleRun run) => (float)(((double)time - run.Start) / Ticks.PerSecond);

        /// <summary>Takes a unit through so many seconds in which it emits, going the way of the thing again if that matters.</summary>
        /// <param name="end">The time that they lead up to.</param>
        /// <param name="age">How long after its start that is.</param>
        /// <param name="before">How many seconds more come first, of which nothing will be seen.</param>
        private void Age(ParticleUnit unit, int end, float age, float before, float seconds, bool restart)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(seconds * StepsPerSecond), 1, MostSteps);
            bool goes = unit.StaysBehind && _mover != null && FindWay(end, seconds, steps, EmitsByDistance(unit) ? 0 : Moved);
            if (!goes && unit.Fed == null)
            {
                Simulate(unit, before + seconds, restart);
                return;
            }
            _root.GetPositionAndRotation(out Vector3 p, out Quaternion r);
            Quaternion turned = r;
            Vector3 from = p;
            if (goes)
            {
                // What hangs on a player's hand or body is taken along with them.
                _player.Hole.PlaceOf(_mover, _player.Time, out Vector3 now, out Quaternion turn);
                Quaternion back = Rotation.Conjugate(turn);
                from = back * (p - now);
                turned = back * r;
            }
            bool byDistance = goes && EmitsByDistance(unit);
            if (byDistance)
                TakeRates(unit);
            try
            {
                // The first step only puts it at the start of the way.
                for (int i = restart || before > 0 ? 0 : 1; i <= steps; i++)
                {
                    if (byDistance && i > 0)
                        EmitOnTheWay(unit, i, age - seconds * (steps - i + 1) / steps, from, turned);
                    if (goes)
                        _root.SetPositionAndRotation(_places[i] + _turns[i] * from, _turns[i] * turned);
                    Simulate(unit, i == 0 ? before : seconds / steps, i == 0 && restart);
                }
                if (byDistance)
                    EmitOnTheWay(unit, steps + 1, age, from, turned);
                if (goes)
                    _root.SetPositionAndRotation(p, r);
                // That is what leaves the last ones standing still.
                if (byDistance)
                    Simulate(unit, 0, false);
            }
            finally
            {
                // From here on the way counts again, also for what this model shows after something has failed.
                if (byDistance)
                    GiveRatesBack(unit);
            }
        }

        // Some emit by how far they go. Unity only says that this is the way since its last update, not whether being taken
        // through time counts as one, so those are kept from it, and the particles are given to them one by one.

        private bool EmitsByDistance(ParticleUnit unit)
        {
            for (int i = unit.Top; i < unit.End; i++)
                if (Kind.ByDistance[i] && !_quiet[i])
                    return true;
            return false;
        }

        private void TakeRates(ParticleUnit unit)
        {
            for (int i = unit.Top; i < unit.End; i++)
            {
                if (!Kind.ByDistance[i] || _quiet[i])
                    continue;
                ParticleSystem.EmissionModule emission = _systems[i].emission;
                _rates[i] = emission.rateOverDistance;
                emission.rateOverDistance = 0;
            }
        }

        private void GiveRatesBack(ParticleUnit unit)
        {
            for (int i = unit.Top; i < unit.End; i++)
            {
                if (!Kind.ByDistance[i] || _quiet[i])
                    continue;
                ParticleSystem.EmissionModule emission = _systems[i].emission;
                emission.rateOverDistance = _rates[i];
            }
        }

        /// <summary>Emits what comes from the way between two of the places, each particle where it came.</summary>
        /// <param name="to">The place that it leads to.</param>
        /// <param name="age">How long after its start it gets there: what plays once emits only for a while.</param>
        /// <param name="from">Where the model is on what moves it, and how it is turned there.</param>
        private void EmitOnTheWay(ParticleUnit unit, int to, float age, Vector3 from, Quaternion turned)
        {
            Vector3 a = _places[to - 1] + _turns[to - 1] * from, b = _places[to] + _turns[to] * from;
            float way = Vector3.Distance(a, b);
            if (way <= 0)
                return;
            for (int i = unit.Top; i < unit.End; i++)
            {
                ref ParticleFacts facts = ref Kind.Nodes[i].Facts;
                if (!Kind.ByDistance[i] || _quiet[i] || !facts.Loops && age > facts.Duration)
                    continue;
                float before = _due[i], due = before + way * RateOf(_rates[i]);
                int count = Math.Min((int)due, MostOnTheWay);
                _due[i] = due - (int)due;
                for (int one = 1; one <= count; one++)
                {
                    _root.SetPositionAndRotation(Vector3.Lerp(a, b, (one - before) / (due - before)), _turns[to] * turned);
                    _systems[i].Emit(1);
                }
            }
        }

        /// <summary>On average. None of the game's changes with time.</summary>
        private static float RateOf(in ParticleSystem.MinMaxCurve rate) =>
            rate.mode == ParticleSystemCurveMode.TwoConstants ? (rate.constantMin + rate.constantMax) / 2 : ParticleReader.Highest(rate);

        /// <summary>Works out where the thing was in the middle of each step, and at the end.</summary>
        /// <param name="least">False comes back when it moved no further than this, in metres.</param>
        private bool FindWay(int end, float seconds, int steps, float least)
        {
            if (!_player.Hole.PlaceOf(_mover, _player.Time, out Vector3 now, out _))
                return false;
            bool moved = false;
            for (int i = 0; i <= steps + 1; i++)
            {
                int time = end + _zero - Ticks.From(seconds * Mathf.Clamp(steps - i + .5f, 0, steps) / steps);
                if (!_player.Hole.PlaceOf(_mover, time, out _places[i], out _turns[i]))
                    return false;
                moved |= (_places[i] - now).sqrMagnitude > least * least;
            }
            return moved;
        }

        private void Simulate(ParticleUnit unit, float seconds, bool restart)
        {
            _systems[unit.Top].Simulate(seconds, unit.WithBelow, restart, false);
            for (int i = 0; i < unit.Fed?.Length; i++)
                _systems[unit.Fed[i]].Simulate(seconds, false, restart, false);
        }

        private void SetSpeed(int u, float speed)
        {
            ParticleUnit unit = _units[u];
            for (int i = unit.Top; i < unit.End; i++)
                SetSpeedOf(i, speed);
            for (int i = 0; i < unit.Fed?.Length; i++)
                SetSpeedOf(unit.Fed[i], speed);
        }

        // One system

        private void SetSpeedOf(int i, float speed)
        {
            if (_speeds[i] == speed)
                return;
            _speeds[i] = speed;
            ParticleSystem.MainModule main = _systems[i].main;
            main.simulationSpeed = speed;
        }

        /// <summary>It emits nothing more by itself. What another's particles emit through it goes on.</summary>
        private void Quieten(int i)
        {
            if (Kind.Emit[i] && !_quiet[i] && Kind.Nodes[i].Facts.FedBy < 0)
                SetEmission(i, false);
        }

        private void SetEmission(int i, bool on)
        {
            _quiet[i] = !on;
            ParticleSystem.EmissionModule emission = _systems[i].emission;
            emission.enabled = on;
        }

        /// <summary>As the game's TrailVfx does it.</summary>
        private void Join(int i, bool on)
        {
            ParticleSystem.TrailModule trails = _systems[i].trails;
            trails.attachRibbonsToTransform = on;
        }
    }
}
