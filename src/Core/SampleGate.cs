using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Decides when one moving thing's place is worth saving: on a tick when it has moved or turned, and between ticks
    /// where the path isn't smooth. One for each thing, called every frame.
    /// </summary>
    internal struct SampleGate
    {
        /// <summary>A millimetre, squared.</summary>
        private const float Moved = 1e-6f;
        private const double Turned = .1;
        /// <summary>A change of velocity between two frames, in metres a second, that is a hit and not a curve.</summary>
        private const float Hit = 4;
        /// <summary>
        /// Over this many metres and three times the last frame's step is a teleport. So is, right after one, a step of
        /// over this many that goes this far another way.
        /// </summary>
        private const float Leap = 2;

        /// <summary>The frame before the one last given: what to save when <c>alsoPrevious</c> says so.</summary>
        internal int PreviousTime;
        internal Vector3 PreviousP;
        internal Quaternion PreviousR;

        private int _time;
        private Vector3 _p, _savedP, _move, _velocity;
        private Quaternion _r, _savedR;
        private float _step;
        private int _interval;
        private bool _started, _moving, _jumped, _hasVelocity, _cornered, _resting;

        /// <summary>
        /// Takes this frame's place. True means: save it with <paramref name="mark"/>, and before it the frame before
        /// with <paramref name="previousMark"/> when <paramref name="alsoPrevious"/>. That frame may have been saved
        /// already; of two samples with one time the later counts.
        /// </summary>
        internal bool Step(int time, Vector3 p, Quaternion r, bool tick, out bool alsoPrevious, out Mark previousMark, out Mark mark)
        {
            alsoPrevious = false;
            previousMark = mark = Mark.None;
            if (!SegmentCodec.CanSave(p, r))
                return false;
            if (!_started)
            {
                _started = true;
                _time = time;
                _p = p;
                _r = r;
                Save(p, r);
                return true;
            }
            if (time <= _time)
                return false;

            PreviousTime = _time;
            PreviousP = _p;
            PreviousR = _r;
            _time = time;
            _p = p;
            _r = r;

            Vector3 move = p - PreviousP;
            float step = move.magnitude;
            int interval = time - PreviousTime;
            Vector3 velocity = move * (float)(Ticks.PerSecond / (double)interval);
            // The first step has nothing to be compared with: it may as well be something fast.
            bool jump = _moving && step > Leap + 3 * _step
                        || _jumped && step > Leap && (move - _move).sqrMagnitude > Leap * Leap;
            // A second jump's frame before is the first jump, which keeps its mark.
            if (jump && _jumped)
                previousMark = Mark.Jump;
            // A hit between two frames changes the velocity on both sides of it; only the first is the corner.
            bool corner = false;
            if (!jump && !_cornered && _hasVelocity)
            {
                // Times are whole ticks, which by itself changes a fast thing's velocity, the more the shorter the frames.
                float speed = Mathf.Max(velocity.magnitude, _velocity.magnitude);
                float limit = Hit + speed * (1f / interval + 1f / _interval);
                corner = (velocity - _velocity).sqrMagnitude > limit * limit;
            }
            _moving = true;
            _jumped = jump;
            _step = step;
            _move = move;
            _interval = interval;
            // The leap is not a speed, so the next frame's has nothing to be compared with.
            _velocity = velocity;
            _hasVelocity = !jump;
            _cornered = corner;

            bool moved = (p - _savedP).sqrMagnitude >= Moved;
            bool save;
            if (jump)
            {
                alsoPrevious = true;
                mark = Mark.Jump;
                save = true;
            }
            else if (corner)
            {
                alsoPrevious = true;
                previousMark = Mark.Corner;
                save = true;
            }
            else if (_resting && moved)
            {
                // Without the last frame at rest, the path would start to drift when the rest began.
                alsoPrevious = true;
                save = true;
            }
            else
                save = tick && (moved || Rotation.Angle(r, _savedR) >= Turned);

            if (save)
                Save(p, r);
            // Rest is about the place: what turns where it stands is at rest too.
            if (tick && !moved)
                _resting = true;
            return save;
        }

        private void Save(Vector3 p, Quaternion r)
        {
            _savedP = p;
            _savedR = r;
            _resting = false;
        }
    }
}
