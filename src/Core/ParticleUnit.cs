using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>One particle system of a thing, where it hangs and when it played.</summary>
    internal struct ParticleNode
    {
        /// <summary>Which part of the thing it is on.</summary>
        internal int At;
        /// <summary>Its particles are joined to a ribbon that hangs on it for as long as it emits.</summary>
        internal bool IsRibbon;
        /// <summary>The nearest system above it, by its place in the list, or -1.</summary>
        internal int Above;
        /// <summary>Something without particles is in between, so what the one above is told doesn't get here.</summary>
        internal bool IsApart;
        internal ParticleFacts Facts;
        /// <summary>Whether it and what it is in was on, see <see cref="ParticleRun.Of"/>.</summary>
        internal StepTrack[] Shown;
        /// <summary>It, or what it is in, was never on, so it does nothing whatever it is told.</summary>
        internal bool IsOff;
        /// <summary>It is drawn when somebody looks through a scope, whatever was recorded, see <see cref="ScopeParts"/>.</summary>
        internal bool IsInScope;
        /// <summary>Null when it never played.</summary>
        internal ParticleRun[] Runs;
    }

    /// <summary>
    /// Particle systems of a thing that are always started, stopped and aged together, by telling the topmost one. Nearly all
    /// effects are one of these. Where some of a thing's systems play at other times than the rest, or loops can't start over
    /// together, there are several.
    /// </summary>
    internal sealed class ParticleUnit
    {
        /// <summary>The system that is told, by its place in the list, and where those end that are told with it.</summary>
        internal readonly int Top, End;
        /// <summary>All below it are told, too.</summary>
        internal readonly bool WithBelow;
        internal readonly bool Loops;
        /// <summary>For a loop, see <see cref="AgePlan.Window"/>.</summary>
        internal readonly float Window;
        /// <summary>How long the last of them waits before it emits, in seconds.</summary>
        internal readonly float Delay;
        /// <summary>How long after its start something new can still come, in seconds. What moves it later doesn't matter.</summary>
        internal readonly float Emits;
        /// <summary>How long after something came nothing of it is left, in seconds. What was before that doesn't matter either.</summary>
        internal readonly float Life;
        internal readonly bool StaysBehind;
        /// <summary>
        /// The systems that get their particles from this one but aren't told with it: they have to be aged side by side.
        /// Null when there are none.
        /// </summary>
        internal readonly int[] Fed;
        internal readonly ParticleRun[] Runs;

        private ParticleUnit(int top, int end, bool withBelow, bool loops, float window, float delay, float emits, float life, bool staysBehind, int[] fed, ParticleRun[] runs)
        {
            Top = top;
            End = end;
            WithBelow = withBelow;
            Loops = loops;
            Window = window;
            Delay = delay;
            Emits = loops ? float.MaxValue : emits;
            Life = life;
            StaysBehind = staysBehind;
            Fed = fed;
            Runs = runs;
        }

        /// <param name="nodes">The systems of a thing, from the top down: what is below one follows it.</param>
        internal static ParticleUnit[] Of(ParticleNode[] nodes)
        {
            var all = new Sorting(nodes);
            for (int i = 0; i < nodes.Length;)
                i = all.Add(i);
            return all.Units.ToArray();
        }

        /// <summary>The systems of a thing while they are put together.</summary>
        private sealed class Sorting
        {
            internal readonly List<ParticleUnit> Units = new List<ParticleUnit>();
            private readonly ParticleNode[] _nodes;
            /// <summary>When each played: for one that is fed, when its feeder did, and on until the last it was given is gone.</summary>
            private readonly ParticleRun[][] _runs;
            /// <summary>It can be seen, or feeds one that can.</summary>
            private readonly bool[] _matters;
            /// <summary>How long after a particle was emitted something of it shows, what it feeds included.</summary>
            private readonly float[] _life;
            private readonly List<float> _rounds = new List<float>();

            internal Sorting(ParticleNode[] nodes)
            {
                _nodes = nodes;
                _runs = new ParticleRun[nodes.Length][];
                _matters = new bool[nodes.Length];
                _life = new float[nodes.Length];
                for (int i = 0; i < nodes.Length; i++)
                {
                    _runs[i] = RunsOf(i, out _, out _life[i], 0);
                    if (!nodes[i].Facts.Draws || IsIdle(i))
                        continue;
                    // Up to the one that all of it comes from. A file has no say in this, but a prefab may be wrong.
                    for (int feeder = i, steps = 0; feeder >= 0 && steps <= nodes.Length; feeder = FeederOf(feeder), steps++)
                        _matters[feeder] = true;
                }
            }

            /// <summary>Adds what is made of a system and all below it. Gives where the next one that isn't is.</summary>
            internal int Add(int i)
            {
                int end = i + 1;
                while (end < _nodes.Length && IsBelow(end, i))
                    end++;
                if (AddTogether(i, end))
                    return end;
                AddAlone(i);
                for (int below = i + 1; below < end;)
                    below = Add(below);
                return end;
            }

            private bool IsIdle(int i) => _nodes[i].IsOff || _runs[i].Length == 0;

            private int FeederOf(int i)
            {
                int feeder = _nodes[i].Facts.FedBy;
                return feeder >= 0 && feeder < _nodes.Length && feeder != i ? feeder : -1;
            }

            private bool IsBelow(int i, int top)
            {
                while (i > top)
                    i = _nodes[i].Above;
                return i == top;
            }

            /// <param name="cut">For each run, whether it ended before it was over by itself.</param>
            private ParticleRun[] RunsOf(int i, out bool[] cut, out float life, int depth)
            {
                ref ParticleFacts facts = ref _nodes[i].Facts;
                int feeder = FeederOf(i);
                ParticleRun[] runs;
                if (feeder < 0 || depth > _nodes.Length)
                {
                    life = facts.Life;
                    runs = _nodes[i].Runs ?? Array.Empty<ParticleRun>();
                    cut = new bool[runs.Length];
                    for (int k = 0; k < runs.Length; k++)
                        cut[k] = IsCut(runs[k], facts);
                    return runs;
                }
                runs = (ParticleRun[])RunsOf(feeder, out cut, out life, depth + 1).Clone();
                life += facts.Length;
                var off = new OffTimes(_nodes[i].Shown);
                for (int k = 0; k < runs.Length; k++)
                {
                    if (cut[k])
                        continue;
                    int over = ParticleRun.After(runs[k].End, facts.Length), end = Math.Min(over, off.After(runs[k].Start));
                    if (k + 1 < runs.Length)
                        end = Math.Min(end, runs[k + 1].Start);
                    cut[k] = end < over;
                    runs[k] = new ParticleRun(runs[k].Start, runs[k].Stop, end);
                }
                return runs;
            }

            private static bool IsCut(in ParticleRun run, in ParticleFacts facts) => run.End < ParticleRun.OverAt(run.Start, run.Stop, facts);

            private bool AddTogether(int top, int end)
            {
                ParticleRun[] first = _runs[top];
                if (first.Length == 0)
                    return false;
                bool any = false, loops = false, once = false, staysBehind = false;
                float life = 0, delay = 0, emits = 0;
                _rounds.Clear();
                for (int i = top; i < end; i++)
                {
                    ref ParticleNode node = ref _nodes[i];
                    if (node.IsOff)
                        continue;
                    int feeder = FeederOf(i);
                    if (i > top && node.IsApart || _runs[i].Length != first.Length || feeder >= 0 && (feeder < top || feeder >= end))
                        return false;
                    if (!_matters[i])
                        continue;
                    any = true;
                    staysBehind |= node.Facts.StaysBehind;
                    life = Math.Max(life, _life[i]);
                    if (feeder >= 0)
                        continue;
                    delay = Math.Max(delay, node.Facts.Delay);
                    emits = Math.Max(emits, EmitsOf(i));
                    loops |= node.Facts.Loops;
                    once |= !node.Facts.Loops;
                    if (node.Facts.Loops)
                        _rounds.Add(node.Facts.Duration);
                }
                // Nobody sees any of it.
                if (!any)
                    return true;
                float window = loops ? AgePlan.SharedWindow(_rounds, life) : 0;
                if (loops && (once || window == 0))
                    return false;
                var runs = new ParticleRun[first.Length];
                for (int k = 0; k < runs.Length; k++)
                    if (!Join(top, end, k, out runs[k]))
                        return false;
                Units.Add(new ParticleUnit(top, end, end > top + 1, loops, window, delay, emits, life, staysBehind, null, Begun(runs, loops, window)));
                return true;
            }

            /// <summary>How long after its start a system emits. One that feeds others does until its last particle is gone.</summary>
            private float EmitsOf(int i)
            {
                bool feeds = false;
                for (int other = 0; other < _nodes.Length; other++)
                    feeds |= FeederOf(other) == i;
                return _nodes[i].Facts.Delay + _nodes[i].Facts.Duration + (feeds ? _nodes[i].Facts.Life : 0);
            }

            /// <summary>Whether all of them can be told the same for one of the times they played.</summary>
            private bool Join(int top, int end, int k, out ParticleRun run)
            {
                run = default;
                int start = _runs[top][k].Start, stop = ParticleRun.Never, cut = ParticleRun.Never, over = start;
                for (int i = top; i < end; i++)
                {
                    if (_nodes[i].IsOff)
                        continue;
                    ParticleRun one = _runs[i][k];
                    if (one.Start != start)
                        return false;
                    stop = Math.Min(stop, one.Stop);
                    if (FeederOf(i) < 0 && IsCut(one, _nodes[i].Facts))
                        cut = Math.Min(cut, one.End);
                    if (_matters[i])
                        over = Math.Max(over, one.End);
                }
                for (int i = top; i < end; i++)
                {
                    if (_nodes[i].IsOff || FeederOf(i) >= 0)
                        continue;
                    ref ParticleFacts facts = ref _nodes[i].Facts;
                    ParticleRun one = _runs[i][k];
                    // Being told again what it has done by itself does it no harm.
                    bool stops = one.Stop == stop || !facts.Loops && ParticleRun.After(start, facts.Delay + facts.Duration) <= stop;
                    if (!stops || one.End > cut)
                        return false;
                    if (IsCut(one, facts) && one.End != cut)
                        return false;
                }
                run = new ParticleRun(start, stop, Math.Min(over, cut));
                return true;
            }

            private void AddAlone(int i)
            {
                ref ParticleNode node = ref _nodes[i];
                if (!_matters[i] || IsIdle(i) || FeederOf(i) >= 0)
                    return;
                var runs = (ParticleRun[])_runs[i].Clone();
                float life = _life[i];
                bool staysBehind = node.Facts.StaysBehind;
                List<int> fed = null;
                for (int other = 0; other < _nodes.Length; other++)
                {
                    int feeder = other;
                    for (int steps = 0; feeder >= 0 && feeder != i && steps <= _nodes.Length; steps++)
                        feeder = FeederOf(feeder);
                    if (other == i || feeder != i || _nodes[other].IsOff)
                        continue;
                    (fed ??= new List<int>()).Add(other);
                    life = Math.Max(life, _life[other]);
                    staysBehind |= _nodes[other].Facts.StaysBehind;
                    for (int k = 0; k < runs.Length; k++)
                        runs[k] = new ParticleRun(runs[k].Start, runs[k].Stop, Math.Max(runs[k].End, _runs[other][k].End));
                }
                bool loops = node.Facts.Loops;
                float window = loops ? AgePlan.Window(node.Facts.Duration, life) : 0;
                Units.Add(new ParticleUnit(i, i + 1, false, loops, window, node.Facts.Delay, EmitsOf(i), life, staysBehind, fed?.ToArray(), Begun(runs, loops, window)));
            }

            /// <summary>A loop that was running when the recording began has been for one window, so that all of it is there.</summary>
            private static ParticleRun[] Begun(ParticleRun[] runs, bool loops, float window)
            {
                if (loops && runs.Length > 0 && runs[0].Start == 0)
                    runs[0] = new ParticleRun(-ParticleRun.After(0, window), runs[0].Stop, runs[0].End);
                return runs;
            }
        }
    }
}
