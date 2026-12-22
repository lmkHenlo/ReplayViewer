using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Decides which visits to a layer of a thing's animator are saved. Such an animation mostly runs on evenly, often for
    /// the whole hole, so only the ends of straight lines are: played back evenly from one to the next, everything is within
    /// <see cref="Off"/> of what was seen at every visit. For each value it keeps the flattest and the steepest line from
    /// the last saved visit that pass all visits since.
    /// </summary>
    internal struct AnimGate
    {
        /// <summary>In rounds of the animation, or shares of 1.</summary>
        internal const float Off = .005f;
        /// <summary>So that little is lost when a connection drops.</summary>
        private const int Longest = 10 * Ticks.PerSecond;

        /// <summary>The slopes that are still possible for one value, by the tick.</summary>
        private struct Slopes
        {
            private double _least, _most;

            internal static readonly Slopes All = new Slopes { _least = double.NegativeInfinity, _most = double.PositiveInfinity };

            internal bool Fit(float from, float to, int ticks)
            {
                double slope = ((double)to - from) / ticks;
                return slope >= _least && slope <= _most;
            }

            internal void Narrow(float from, float to, int ticks)
            {
                double way = (double)to - from, least = (way - Off) / ticks, most = (way + Off) / ticks;
                if (least > _least)
                    _least = least;
                if (most < _most)
                    _most = most;
            }
        }

        private AnimSample _saved, _last;
        private bool _started, _pending;
        private Slopes _phase, _nextPhase, _blend, _weight;

        /// <summary>
        /// Takes in a visit and adds what has to be saved: nothing, the visit before, this one, or both in that order.
        /// </summary>
        internal void Visit(in AnimSample now, List<AnimSample> to)
        {
            if (_started && now.Time <= _last.Time)
                return;
            if (!_started || now.State != _last.State || now.Next != _last.Next || now.Phase < _last.Phase || now.NextPhase < _last.NextPhase)
            {
                // Something began: no line leads from the visit before to this one.
                SavePending(to);
                Save(now, to);
                return;
            }
            int ticks = now.Time - _saved.Time;
            if (!_phase.Fit(_saved.Phase, now.Phase, ticks) || !_nextPhase.Fit(_saved.NextPhase, now.NextPhase, ticks)
                || !_blend.Fit(_saved.Blend, now.Blend, ticks) || !_weight.Fit(_saved.Weight, now.Weight, ticks))
            {
                SavePending(to);
                ticks = now.Time - _saved.Time;
            }
            if (ticks >= Longest)
            {
                Save(now, to);
                return;
            }
            _phase.Narrow(_saved.Phase, now.Phase, ticks);
            _nextPhase.Narrow(_saved.NextPhase, now.NextPhase, ticks);
            _blend.Narrow(_saved.Blend, now.Blend, ticks);
            _weight.Narrow(_saved.Weight, now.Weight, ticks);
            _last = now;
            _pending = true;
        }

        /// <summary>The animator is gone, or stops for now: saves the last visit if it wasn't. The next one is a first one.</summary>
        internal void Finish(List<AnimSample> to)
        {
            SavePending(to);
            _started = false;
        }

        private void SavePending(List<AnimSample> to)
        {
            if (_pending)
                Save(_last, to);
        }

        /// <summary>Saves a visit; a new line begins there.</summary>
        private void Save(in AnimSample visit, List<AnimSample> to)
        {
            to.Add(visit);
            _saved = _last = visit;
            _started = true;
            _pending = false;
            _phase = _nextPhase = _blend = _weight = Slopes.All;
        }
    }
}
