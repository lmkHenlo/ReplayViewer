using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records the ice around frozen players, balls and carts. Its place is saved from what it is around, where it stays the
    /// same until it breaks.
    /// </summary>
    internal sealed class IceCapture : ThingGroup
    {
        internal IceCapture(Recorder to, RigShare share) : base(to, share, GameAccess.Ice) { }

        protected override void Meet()
        {
            List<FreezeBombIceBlock> now = IceBlocks.InUse;
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Source == null || !now.Contains((FreezeBombIceBlock)All[i].Source))
                    Leave(i);
            foreach (FreezeBombIceBlock block in now)
                if (block != null && !IsKnown(block))
                    Enter(block, EntityKind.Ice, ThingKey.Ice, RigShape.Of(GameAccess.IceFields.Drawn(block).transform), Placed.AtItsTurn);
        }

        private bool IsKnown(FreezeBombIceBlock block)
        {
            foreach (SeenThing thing in All)
                if (ReferenceEquals(thing.Source, block))
                    return true;
            return false;
        }

        protected override void SavePlace(SeenThing thing, bool turn)
        {
            thing.Place.Get(out Vector3 p, out Quaternion r);
            int carrier = 0;
            Transform on = ((FreezeBombIceBlock)thing.Source).transform.parent;
            while (on != null && (carrier = To.EntityOf(on)) == 0)
                on = on.parent;
            if (carrier != 0)
            {
                if (!ReferenceEquals(on, thing.On.Root))
                    thing.On = new DrawnPlace(on);
                thing.On.Get(out Vector3 from, out Quaternion turned);
                Quaternion back = Rotation.Conjugate(turned);
                p = back * (p - from);
                r = back * r;
            }
            Mark mark = Mark.None;
            if (carrier != thing.Carrier)
            {
                // Places before and after can't be compared.
                thing.Carrier = carrier;
                thing.Gate = default;
                mark = Mark.Jump;
            }
            To.SavePlace(ref thing.Gate, thing.Id, p, r, carrier, mark, turn);
        }
    }
}
