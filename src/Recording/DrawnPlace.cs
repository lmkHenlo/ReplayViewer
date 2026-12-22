using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Where a thing is seen. The game hides corrections of a networked thing's place: for a moment it draws the thing away
    /// from where its body is, by moving a part inside it that holds all that shows.
    /// </summary>
    internal struct DrawnPlace
    {
        internal readonly Transform Root;
        /// <summary>The part the game puts riders on. Null for a thing that isn't corrected like that.</summary>
        internal readonly Transform Container;
        /// <summary>As an object only: if its type were gone from the game, nothing at all could be recorded.</summary>
        private readonly Component _body;

        /// <summary>The container's own place in the thing, and the turn back from it, once it was seen at rest.</summary>
        private Vector3 _offset;
        private Quaternion _back;
        private bool _known;

        internal DrawnPlace(Transform root)
        {
            Root = root;
            root.TryGetComponent(out BPredictedRigidbody body);
            _body = body;
            Container = body == null ? null : body.GetFirstVisualsContainer();
            _offset = Vector3.zero;
            _back = Quaternion.identity;
            _known = Container == null;
        }

        internal void Get(out Vector3 p, out Quaternion r)
        {
            if (Container is null || !((BPredictedRigidbody)_body).IsApplyingVisualSmoothing)
            {
                Root.GetPositionAndRotation(out p, out r);
                if (_known)
                    return;
                _known = true;
                Container.GetLocalPositionAndRotation(out _offset, out Quaternion turn);
                _back = Rotation.Conjugate(turn);
                return;
            }
            Container.GetPositionAndRotation(out p, out r);
            p -= Root.TransformVector(_offset);
            r *= _back;
        }
    }
}
