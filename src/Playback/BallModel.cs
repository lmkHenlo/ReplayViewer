using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One of the golf balls of a hole. Its owner's skin is put on by <see cref="StandIn.DressBall"/>.</summary>
    internal sealed class BallModel
    {
        private readonly HoleTimeline _hole;
        private readonly EntityTrack _track;
        private readonly Transform _root;
        private bool _on = true, _out;
        /// <summary>For the check report: what shows of it. A skin brings a model of its own.</summary>
        private Renderer _drawn;
        private static readonly List<Renderer> Found = new List<Renderer>();

        /// <param name="model">Switched off. It is switched on once in any case: what never woke up doesn't clean up when it is destroyed.</param>
        internal BallModel(HoleTimeline hole, EntityTrack track, GameObject model)
        {
            _hole = hole;
            _track = track;
            Body = model;
            _root = model.transform;
            _hole.PlaceOf(track, int.MinValue, out Vector3 place, out Quaternion turn);
            _root.SetPositionAndRotation(place, turn);
            model.SetActive(true);
        }

        internal GameObject Body { get; }

        internal void Move(int time)
        {
            if (_out)
                return;
            bool on = _hole.PlaceOf(_track, time, out Vector3 place, out Quaternion turn) && PlayerLook.OfBall(_track, time);
            if (on != _on)
                Body.SetActive(_on = on);
            if (on)
                _root.SetPositionAndRotation(place, turn);
        }

        /// <summary>For the check report.</summary>
        internal void Check(int time, WatchReport report)
        {
            if (!_on)
                return;
            if (_drawn == null || !_drawn.enabled || !_drawn.gameObject.activeInHierarchy)
                _drawn = FirstDrawn();
            if (_drawn == null)
            {
                report.NotDrawn();
                return;
            }
            _hole.PlaceOf(_track, time, out Vector3 place, out _);
            report.Place(Vector3.Distance(_drawn.bounds.center, place), EntityKind.Ball);
        }

        /// <summary>It isn't shown any more, whatever was recorded.</summary>
        internal void Leave()
        {
            _out = true;
            _on = false;
            Body.SetActive(false);
        }

        internal void LetGo()
        {
            _out = true;
            _on = false;
            if (Body != null)
                Object.Destroy(Body);
        }

        private Renderer FirstDrawn()
        {
            Body.GetComponentsInChildren(false, Found);
            foreach (Renderer part in Found)
                if (part.enabled)
                    return part;
            return null;
        }
    }
}
