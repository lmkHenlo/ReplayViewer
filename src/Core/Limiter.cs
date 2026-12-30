using System;

namespace ReplayViewer
{
    /// <summary>
    /// Keeps a replay's sound from getting louder than the speakers can be, as when several things explode beside the camera.
    /// It turns all of it down at once and lets it come back over half a second. What isn't that loud stays as it is.
    /// </summary>
    internal sealed class Limiter
    {
        internal const float Most = .95f;
        /// <summary>How much of it may come back in 10 ms.</summary>
        private const float Back = 1.02f;

        private float _gain = 1;

        /// <param name="sound">10 ms, left and right in turn.</param>
        internal void Go(float[] sound)
        {
            float peak = 0;
            foreach (float x in sound)
                peak = Math.Max(peak, Math.Abs(x));
            float to = Math.Min(1, _gain * Back);
            if (peak * to > Most)
                to = Most / peak;
            float gain = _gain, step = (to - gain) / (sound.Length / 2);
            _gain = to;
            if (gain == 1 && to == 1)
                return;
            for (int i = 0; i < sound.Length; i += 2)
            {
                gain += step;
                // It can be too loud before it has been turned down all the way.
                sound[i] = Cut(sound[i] * gain);
                sound[i + 1] = Cut(sound[i + 1] * gain);
            }
        }

        internal static float Cut(float sample) => Math.Min(Math.Max(sample, -Most), Most);
    }
}
