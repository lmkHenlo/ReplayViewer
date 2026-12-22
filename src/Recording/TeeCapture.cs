using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records the tees that fly off when a ball is hit from them.</summary>
    internal sealed class TeeCapture : PooledGroup
    {
        internal TeeCapture(Recorder to, RigShare share) : base(to, share, GameAccess.HitTees, HitTees.InUse) { }

        protected override void Enter(Object source, uint number, SeenPlayer player) =>
            Add(source, EntityKind.Thrown, ThingKey.HitTee, RigShape.Of(((Component)source).transform), Placed.EveryFrame, number);
    }
}
