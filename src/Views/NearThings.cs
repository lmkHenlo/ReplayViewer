using UnityEngine;
using UnityEngine.Rendering;

namespace ReplayViewer
{
    /// <summary>
    /// For the check report: what is drawn so near to somebody's eyes that it may be in the way. There can be thousands of things in
    /// a hole, so it looks at a few in each frame. All of them are looked for seldom, as that takes a moment, which would seem like an unsteady view.
    /// </summary>
    internal sealed class NearThings
    {
        /// <summary>So near, in metres, by the box around it. What is larger than the second is around everything, such as the ground.</summary>
        private const float Near = .4f, Largest = 8;
        /// <summary>From one time that it goes over them to the next, and that it looks for all of them, in seconds.</summary>
        private const double Between = 2, Anew = 20;
        private const int EachFrame = 100;

        private readonly EyesReport _report;
        private readonly GuardedStep _look;
        private Renderer[] _all = { };
        private int _next;
        private double _now, _began = double.NegativeInfinity, _found = double.NegativeInfinity;
        private Vector3 _eyes;

        internal NearThings(EyesReport report)
        {
            _report = report;
            _look = new GuardedStep("looking for what is in front of the eyes", Look);
        }

        internal void Look(Vector3 eyes, double now)
        {
            _eyes = eyes;
            _now = now;
            _look.Run();
        }

        private void Look()
        {
            if (_next >= _all.Length)
            {
                if (_now - _began < Between)
                    return;
                _began = _now;
                _next = 0;
                if (_now - _found >= Anew)
                {
                    _found = _now;
                    _all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                }
            }
            for (int end = Mathf.Min(_next + EachFrame, _all.Length); _next < end; _next++)
            {
                Renderer one = _all[_next];
                // It may have gone since then.
                if (one == null || !one.enabled || one.forceRenderingOff || one.shadowCastingMode == ShadowCastingMode.ShadowsOnly || !one.gameObject.activeInHierarchy)
                    continue;
                Bounds around = one.bounds;
                if (around.SqrDistance(_eyes) < Near * Near && around.size.sqrMagnitude < Largest * Largest)
                    _report.Near(one.name);
            }
        }
    }
}
