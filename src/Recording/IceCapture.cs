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

        protected override void SavePlace(SeenThing thing, bool turn) => SaveCarriedPlace(thing, ((Component)thing.Source).transform.parent, turn);
    }
}
