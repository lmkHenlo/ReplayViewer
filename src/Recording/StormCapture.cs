using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records the clouds and spirits of a storm. The game keeps them apart from all other effects.</summary>
    internal sealed class StormCapture : PooledGroup
    {
        internal StormCapture(Recorder to, RigShare share) : base(to, share, GameAccess.Storms, EffectLog.Storm) { }

        protected override void Enter(Object source, uint number, SeenPlayer player) =>
            Add(source, EntityKind.Cloud, KindOf(number) == EffectLog.Cloud ? ThingKey.Cloud : ThingKey.Spirit, RigShape.Of(((Component)source).transform), Placed.AtItsTurn, number);

        internal override bool AreEffects => true;

        protected override void SavePlace(SeenThing thing, bool turn) => SaveCarriedPlace(thing, ((Component)thing.Source).transform.parent, turn);
    }
}
