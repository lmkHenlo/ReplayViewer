using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One of the golf balls of a hole. Its owner's skin is put on by <see cref="StandIn.DressBall"/>.</summary>
    internal sealed class BallModel
    {
        private readonly EntityTrack _track;
        private readonly Transform _root;
        private bool _on = true, _out;

        /// <param name="model">Switched off. It is switched on once in any case: what never woke up doesn't clean up when it is destroyed.</param>
        internal BallModel(EntityTrack track, GameObject model)
        {
            _track = track;
            Body = model;
            _root = model.transform;
            Place(int.MinValue);
            model.SetActive(true);
        }

        internal GameObject Body { get; }

        internal void Move(int time)
        {
            if (_out)
                return;
            bool on = PlayerLook.OfBall(_track, time);
            if (on != _on)
                Body.SetActive(_on = on);
            if (on)
                Place(time);
        }

        /// <summary>For the check report.</summary>
        internal void Check(int time, WatchReport report)
        {
            if (!_on)
                return;
            _track.Pose.At(time, out Vector3 place, out _, out _, out _);
            report.Place(Vector3.Distance(_root.position, place), true);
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

        private void Place(int time)
        {
            _track.Pose.At(time, out Vector3 place, out Quaternion turn, out _, out _);
            _root.SetPositionAndRotation(place, turn);
        }
    }
}
