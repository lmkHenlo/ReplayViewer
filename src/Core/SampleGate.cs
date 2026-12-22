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
        /// <summary>Over this many metres and three times the last frame's step is a teleport.</summary>
        private const float Leap = 2;

        /// <summary>The frame before the one last given: what to save when <c>alsoPrevious</c> says so.</summary>
        internal int PreviousTime;
        internal Vector3 PreviousP;
        internal Quaternion PreviousR;

        private int _time;
        private Vector3 _p, _savedP, _velocity;
        private Quaternion _r, _savedR;
        private float _step;
        private bool _started, _hasVelocity, _cornered, _resting;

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

            float step = Vector3.Distance(p, PreviousP);
            Vector3 velocity = (p - PreviousP) * (float)(Ticks.PerSecond / (double)(time - PreviousTime));
            bool jump = step > Leap + 3 * _step;
            // A hit between two frames changes the velocity on both sides of it; only the first is the corner.
            bool corner = !jump && !_cornered && _hasVelocity && (velocity - _velocity).sqrMagnitude > Hit * Hit;
            // The leap is not a speed, so the next frame has nothing to be compared with.
            _step = jump ? 0 : step;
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
