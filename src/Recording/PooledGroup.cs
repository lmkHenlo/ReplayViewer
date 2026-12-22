using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Things that the game takes from a pool and puts back. The same object comes back later as something new.</summary>
    internal abstract class PooledGroup : ThingGroup
    {
        private readonly TakenThings _taken;

        protected PooledGroup(Recorder to, RigShare share, string feature, TakenThings taken) : base(to, share, feature) => _taken = taken;

        protected override void Meet()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Source == null || !_taken.Has(All[i].Number))
                    Leave(i);
            foreach (TakenThings.Taken one in _taken.All)
                if (one.Thing != null && !IsKnown(one.Number))
                    TryEnter(one.Thing, one.Number);
        }

        private bool IsKnown(uint number)
        {
            foreach (SeenThing thing in All)
                if (thing.Number == number)
                    return true;
            return false;
        }
    }
}
