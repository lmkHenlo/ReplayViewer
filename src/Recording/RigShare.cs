using System.Collections.Generic;
using System.Diagnostics;

namespace ReplayViewer
{
    /// <summary>
    /// Gives every recorded thing its turn to be looked at, 30 times a second, a few in each frame. What has just come has
    /// its first turn at once.
    /// </summary>
    internal sealed class RigShare
    {
        private readonly Recorder _to;
        private readonly FrameShare _share = new FrameShare(Recorder.PlayerRate);
        private readonly List<SeenThing> _all = new List<SeenThing>(), _new = new List<SeenThing>();
        private int _last;

        /// <summary>What this frame's work on effects has cost, by the <see cref="Stopwatch"/>.</summary>
        internal long EffectsCost;

        internal RigShare(Recorder to) => _to = to;

        internal void NewHole()
        {
            _all.Clear();
            _new.Clear();
            _last = 0;
        }

        internal void Add(SeenThing thing)
        {
            _all.Add(thing);
            _new.Add(thing);
        }

        internal void Remove(SeenThing thing)
        {
            _all.Remove(thing);
            _new.Remove(thing);
        }

        /// <summary>Takes this frame's turns.</summary>
        internal void Step(bool practising = false)
        {
            // A group that fails takes its things out of the lists in the middle of this.
            while (_new.Count > 0)
            {
                SeenThing thing = _new[_new.Count - 1];
                _new.RemoveAt(_new.Count - 1);
                Take(thing, practising);
            }
            (int first, int count) = _share.Next(_all.Count, (float)Ticks.ToSeconds(_to.Now - _last));
            _last = _to.Now;
            for (int i = 0; i < count && _all.Count > 0; i++)
                Take(_all[(first + i) % _all.Count], practising);
        }

        /// <summary>The end was announced: everyone has a turn, in which only the place is saved.</summary>
        internal void StepAll()
        {
            for (int i = _all.Count - 1; i >= 0; i--)
                if (i < _all.Count)
                    Take(_all[i], false);
        }

        /// <summary>The hole ends: saves what is pending. It asks the game nothing, so it can't fail for what is gone.</summary>
        internal void Finish()
        {
            foreach (SeenThing thing in _all)
                thing.Rig.Finish(_to.Out);
        }

        private void Take(SeenThing thing, bool practising)
        {
            if (thing.SampledAt == _to.Now)
                return;
            thing.SampledAt = _to.Now;
            bool isEffect = thing.Group is EffectCapture || thing.Group is StormCapture;
            long from = isEffect ? Stopwatch.GetTimestamp() : 0;
            thing.Group.TakeTurn(thing, practising);
            if (isEffect)
                EffectsCost += Stopwatch.GetTimestamp() - from;
        }
    }
}
