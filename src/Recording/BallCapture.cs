using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records the golf balls: whose they are, where they are drawn and whether they are hidden.</summary>
    internal sealed class BallCapture
    {
        private sealed class SeenBall
        {
            internal GolfBall Ball;
            internal uint NetId;
            internal Transform Place;
            internal int Id, Owner;
            internal SampleGate Gate;
            internal int Shown = SeenPlayer.Nothing;
        }

        private readonly Recorder _to;
        private readonly PlayerCapture _players;
        private readonly List<SeenBall> _all = new List<SeenBall>();
        /// <summary>Networked objects that have been looked at. Mirror never gives a number twice in one session.</summary>
        private readonly HashSet<uint> _known = new HashSet<uint>();

        internal BallCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void NewHole()
        {
            _all.Clear();
            _known.Clear();
        }

        internal void Save()
        {
            if (_to.PlayerTick)
            {
                Forget();
                Find();
            }
            foreach (SeenBall seen in _all)
            {
                // Destroyed since the last tick; the next one says that it left.
                if (seen.Ball == null || seen.Place == null)
                    continue;
                seen.Place.GetPositionAndRotation(out Vector3 p, out Quaternion r);
                _to.SavePlace(ref seen.Gate, seen.Id, p, r);
                if (!_to.PlayerTick)
                    continue;
                _to.SaveStep(seen.Id, StepKind.Shown, ref seen.Shown, seen.Ball.IsHidden ? 0 : 1);
                if (seen.Owner == 0)
                    FindOwner(seen);
            }
        }

        private void Forget()
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                SeenBall seen = _all[i];
                if (seen.Ball != null && NetworkClient.spawned.ContainsKey(seen.NetId))
                    continue;
                _all.RemoveAt(i);
                _to.Left(seen.Id);
            }
        }

        private void Find()
        {
            foreach (KeyValuePair<uint, NetworkIdentity> one in NetworkClient.spawned)
            {
                if (_known.Contains(one.Key) || one.Value == null)
                    continue;
                _known.Add(one.Key);
                if (!one.Value.TryGetComponent(out GolfBall ball))
                    continue;
                Transform place = ball.AsEntity.PredictedRigidbody.GetFirstVisualsContainer();
                int owner = OwnerOf(ball);
                _all.Add(new SeenBall { Ball = ball, NetId = one.Key, Place = place, Owner = owner, Id = _to.IdOf(place, EntityKind.Ball, "Ball", owner) });
            }
        }

        private int OwnerOf(GolfBall ball)
        {
            PlayerGolfer owner = ball.Owner;
            return owner == null ? 0 : _players.IdOf(owner.PlayerInfo);
        }

        /// <summary>A ball can reach a client before its player does. It is entered again once they are known.</summary>
        private void FindOwner(SeenBall seen)
        {
            seen.Owner = OwnerOf(seen.Ball);
            if (seen.Owner != 0)
                _to.Out.Entities.Add(new EntitySample { Id = seen.Id, Time = _to.Now, Kind = EntityKind.Ball, Here = true, Key = "Ball", Owner = seen.Owner });
        }
    }
}
