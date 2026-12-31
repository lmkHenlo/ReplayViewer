using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// A copy of one of the game's sounds in memory: 16 bit at 48 kHz, with what playing it needs to know. It is never saved.
    /// </summary>
    internal sealed class SoundClip
    {
        internal const int Rate = 48000;
        /// <summary>Silence in front of every clip. A hit at the very start needs it, or the first slice would fade it in.</summary>
        internal const int Lead = Rate / 100;
        /// <summary>The copy for matching slices has a quarter of the samples.</summary>
        internal const int Coarser = 4;
        /// <summary>For one that goes round, in samples: how long its end takes to pass over, how far to look for the best place, and how far a voice looks from where it reads, at most.</summary>
        private const int Seam = Rate / 4, SeamReach = Rate / 30, Beside = Rate / 20;

        /// <summary>The same array when both sides are the same.</summary>
        internal readonly short[] Left, Right;
        /// <summary>What a sample is multiplied by. Some of the game's sounds are louder than 1.</summary>
        internal readonly float Gain;
        /// <summary>Both sides together, with a quarter of the samples.</summary>
        internal readonly float[] Coarse;
        /// <summary>Where hits begin, in samples, the lead included.</summary>
        internal readonly int[] Attacks;
        /// <summary>How loud its loudest twentieth of a second is.</summary>
        internal readonly float Loudness;
        /// <summary>For one that goes round: how many samples that takes, and the first of them. 0 for all others.</summary>
        internal readonly int Loop, LoopFrom;
        /// <summary>The way through it at the speed that was used last.</summary>
        private SoundPath _path;

        /// <param name="left">Without the lead.</param>
        /// <param name="right">As long as the left.</param>
        internal SoundClip(float[] left, float[] right) : this(left, right, 0, 0) { }

        private SoundClip(float[] left, float[] right, int loop, int loopFrom)
        {
            Loop = loop;
            LoopFrom = loopFrom;
            if (left.Length != right.Length)
                throw new ArgumentException("Both sides of a clip have to be equally long.");
            float peak = 0, apart = 0;
            for (int i = 0; i < left.Length; i++)
            {
                if (!float.IsFinite(left[i]) || !float.IsFinite(right[i]))
                    throw new ArgumentException("A clip has to be made of numbers.");
                peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
                apart = Math.Max(apart, Math.Abs(left[i] - right[i]));
            }
            Gain = peak / short.MaxValue;
            Left = Pack(left, peak);
            Right = apart <= Gain ? Left : Pack(right, peak);
            Coarse = MakeCoarse(left, right);
            Attacks = FindAttacks(left, right);
            Loudness = LoudestOf(left, right);
        }

        /// <summary>
        /// One that goes round: from its beginning into a part that comes again and again. The end of that part passes over into
        /// what comes before its first sample, where both are most alike.
        /// </summary>
        /// <param name="left">A sound that goes on, from its beginning. It is changed. Too short a one is a clip that ends.</param>
        internal static SoundClip GoingRound(float[] left, float[] right)
        {
            int end = left.Length, first = Seam + end / 8;
            if (end < 4 * Seam)
                return new SoundClip(left, right);
            int from = BestSeam(left, right, first, end, out double alike);
            for (int i = 0; i < Seam; i++)
            {
                // As loud on the way as before and after it, however alike the two are.
                double to = (i + .5) / Seam, whole = 1 / Math.Sqrt((1 - to) * (1 - to) + to * to + 2 * to * (1 - to) * alike);
                float before = (float)((1 - to) * whole), after = (float)(to * whole);
                left[end - Seam + i] = before * left[end - Seam + i] + after * left[from - Seam + i];
                right[end - Seam + i] = before * right[end - Seam + i] + after * right[from - Seam + i];
            }
            // What is read near the seam lies in one piece, too.
            Array.Resize(ref left, end + 2 * Beside);
            Array.Resize(ref right, end + 2 * Beside);
            Array.Copy(left, from, left, end, 2 * Beside);
            Array.Copy(right, from, right, end, 2 * Beside);
            return new SoundClip(left, right, end - from, Lead + from + Beside);
        }

        private static int BestSeam(float[] left, float[] right, int first, int end, out double alike)
        {
            const int By = 4;
            int best = first;
            double most = double.MinValue;
            for (int from = first; from < first + SeamReach; from += By)
            {
                double product = 0, one = 1e-12, other = 1e-12;
                for (int i = 0; i < Seam; i += By)
                {
                    float a = left[end - Seam + i] + right[end - Seam + i], b = left[from - Seam + i] + right[from - Seam + i];
                    product += a * b;
                    one += a * a;
                    other += b * b;
                }
                double now = product / Math.Sqrt(one * other);
                if (now > most)
                    (most, best) = (now, from);
            }
            alike = Math.Min(Math.Max(most, 0), 1);
            return best;
        }

        internal int Length => Left.Length;

        internal double Seconds => (Length - Lead) / (double)Rate;

        /// <summary>What it takes in memory.</summary>
        internal long Bytes => (long)Length * sizeof(short) * (Right == Left ? 1 : 2) + (long)Coarse.Length * sizeof(float) + 200;

        /// <summary>Where to read it at a speed. Only for the thread that makes the sound.</summary>
        internal SoundPath PathAt(double speed) => _path != null && _path.Speed == speed ? _path : _path = new SoundPath(this, speed);

        private static short[] Pack(float[] side, float peak)
        {
            var packed = new short[side.Length + Lead];
            if (peak > 0)
                for (int i = 0; i < side.Length; i++)
                    packed[Lead + i] = (short)Math.Round(side[i] / peak * short.MaxValue);
            return packed;
        }

        private static float[] MakeCoarse(float[] left, float[] right)
        {
            int length = left.Length + Lead;
            var coarse = new float[length / Coarser + 1];
            // The lead is a whole number of these.
            for (int i = Lead / Coarser; i < coarse.Length; i++)
            {
                float sum = 0;
                int from = i * Coarser - Lead, to = Math.Min(from + Coarser, left.Length);
                for (int k = from; k < to; k++)
                    sum += left[k] + right[k];
                coarse[i] = sum / (2 * Coarser);
            }
            return coarse;
        }

        private static float LoudestOf(float[] left, float[] right)
        {
            const int Part = Rate / 20;
            double most = 0;
            for (int from = 0; from < left.Length; from += Part)
            {
                double sum = 0;
                for (int i = from; i < Math.Min(from + Part, left.Length); i++)
                    sum += (double)left[i] * left[i] + (double)right[i] * right[i];
                most = Math.Max(most, sum);
            }
            return (float)Math.Sqrt(most / (2 * Part));
        }

        /// <summary>A hit is where the energy of the high tones rises by 9 dB over the 30 ms before, 80 ms or more after the last.</summary>
        private static int[] FindAttacks(float[] left, float[] right)
        {
            const int Step = 96, Before = 15, Apart = 40;
            int steps = left.Length / Step;
            var energy = new double[steps];
            double most = 1e-9;
            for (int i = 0; i < steps; i++)
            {
                double sum = 0;
                for (int k = i * Step; k < (i + 1) * Step; k++)
                {
                    double l = left[k] - (k > 0 ? left[k - 1] : 0), r = right[k] - (k > 0 ? right[k - 1] : 0);
                    sum += l * l + r * r;
                }
                energy[i] = sum / Step;
                most = Math.Max(most, energy[i]);
            }
            var found = new List<int>();
            int last = -Apart - 1;
            for (int i = 0; i < steps; i++)
            {
                double before = 0;
                for (int k = 1; k <= Before && i - k >= 0; k++)
                    before = Math.Max(before, energy[i - k]);
                if (energy[i] > most * 1e-3 && energy[i] > 8 * before + most * 1e-6 && i - last > Apart)
                {
                    found.Add(Lead + i * Step);
                    last = i;
                }
            }
            return found.ToArray();
        }
    }
}
