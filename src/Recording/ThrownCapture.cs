using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Records what players throw away once it is used. The game keeps these in a pool, so the same object comes back later
    /// as something new.
    /// </summary>
    internal sealed class ThrownCapture : ThingGroup
    {
        private readonly HashSet<ThrownUsedItem> _known = new HashSet<ThrownUsedItem>();

        internal ThrownCapture(Recorder to, RigShare share) : base(to, share, GameAccess.ThrownItems) { }

        internal override void NewHole()
        {
            base.NewHole();
            _known.Clear();
        }

        protected override void Meet()
        {
            HashSet<ThrownUsedItem> now = ThrownUsedItem.ActiveInstances;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var item = (ThrownUsedItem)All[i].Source;
                if (item != null && now.Contains(item))
                    continue;
                _known.Remove(item);
                Leave(i);
            }
            foreach (ThrownUsedItem item in now)
                if (item != null && _known.Add(item))
                    Enter(item, EntityKind.Thrown, item.Type.ToString(), RigShape.Of(item.transform), Placed.EveryFrame);
        }
    }
}
