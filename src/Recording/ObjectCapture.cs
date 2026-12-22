using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records everything with a network number that isn't a player or a ball: what the level brings with it, such as item
    /// boxes, carts and rising lava, and what is spawned later, such as rockets, walls and traffic.
    /// </summary>
    internal sealed class ObjectCapture : LevelGroup
    {
        private readonly Newcomers _newcomers;

        internal ObjectCapture(Recorder to, RigShare share, Newcomers newcomers) : base(to, share, GameAccess.Objects, LevelObjects.Networked) =>
            _newcomers = newcomers;

        protected override void Meet()
        {
            // Who is gone comes first: a car the host uses again is the same object with a new number.
            base.Meet();
            foreach (KeyValuePair<uint, NetworkIdentity> one in _newcomers.AtThisTick())
            {
                NetworkIdentity identity = one.Value;
                if (identity.sceneId != 0 || identity.TryGetComponent(out PlayerInfo _) || identity.TryGetComponent(out GolfBall _))
                    continue;
                TryEnter(identity, one.Key);
            }
        }

        /// <param name="number">A spawned one's network number.</param>
        protected override void Enter(Object source, uint number, SeenPlayer player)
        {
            if (source is NetworkIdentity identity)
                Add(source, EntityKind.Spawned, ThingKey.Spawned(identity.name, identity.assetId), RigShape.Of(identity.transform), Placed.EveryFrame, number);
            else
                base.Enter(source, number, player);
        }

        protected override bool IsGone(SeenThing thing) => base.IsGone(thing) || thing.Number != 0 && !NetworkClient.spawned.ContainsKey(thing.Number);
    }
}
