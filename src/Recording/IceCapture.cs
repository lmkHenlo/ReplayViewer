using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records the ice around frozen players, balls and carts. Its place is saved from what it is around, where it stays the
    /// same until it breaks.
    /// </summary>
    internal sealed class IceCapture : PooledGroup
    {
        internal IceCapture(Recorder to, RigShare share) : base(to, share, GameAccess.Ice, IceBlocks.InUse) { }

        protected override void Enter(Object source, uint number, SeenPlayer player) =>
            Add(source, EntityKind.Ice, ThingKey.Ice, RigShape.Of(GameAccess.IceFields.Drawn((FreezeBombIceBlock)source).transform), Placed.AtItsTurn, number);

        protected override void SavePlace(SeenThing thing, bool turn)
        {
            thing.Place.Get(out Vector3 p, out Quaternion r);
            int carrier = 0;
            Transform on = ((Component)thing.Source).transform.parent;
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
