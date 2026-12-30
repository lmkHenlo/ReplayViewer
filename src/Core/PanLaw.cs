using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>How much of a sound's two sides goes to each speaker.</summary>
    internal struct Gains
    {
        /// <summary>The first letter is the sound's side, the second the speaker.</summary>
        internal float LL, LR, RL, RR;

        /// <summary>The same for a sound on the other side of the listener.</summary>
        internal Gains Mirrored => new Gains { LL = RR, LR = RL, RL = LR, RR = LL };

        public static Gains operator *(Gains a, float by) => new Gains { LL = a.LL * by, LR = a.LR * by, RL = a.RL * by, RR = a.RR * by };

        public static Gains operator +(Gains a, Gains b) => new Gains { LL = a.LL + b.LL, LR = a.LR + b.LR, RL = a.RL + b.RL, RR = a.RR + b.RR };

        /// <summary>How much louder or quieter it makes a sound, about.</summary>
        internal float Strength => (float)Math.Sqrt((LL * LL + LR * LR + RL * RL + RR * RR) / 2);

        /// <summary>What an effect did, from what went into it and what came out.</summary>
        internal static Gains Between(float[] left, float[] right, float[] outLeft, float[] outRight)
        {
            double ll = 0, rr = 0, lr = 0, a = 0, b = 0, c = 0, d = 0;
            for (int i = 0; i < left.Length; i++)
            {
                double l = left[i], r = right[i];
                ll += l * l;
                rr += r * r;
                lr += l * r;
                a += l * outLeft[i];
                b += r * outLeft[i];
                c += l * outRight[i];
                d += r * outRight[i];
            }
            double apart = ll * rr - lr * lr;
            // Two sides that are nearly the same can't be told from each other.
            if (!(apart > 1e-3 * ll * rr))
                return default;
            return new Gains { LL = (float)((a * rr - b * lr) / apart), RL = (float)((b * ll - a * lr) / apart), LR = (float)((c * rr - d * lr) / apart), RR = (float)((d * ll - c * lr) / apart) };
        }

        /// <summary>One without a place plays as it is.</summary>
        internal static readonly Gains AsItIs = new Gains { LL = 1, RR = 1 };
    }

    /// <summary>
    /// Where a sound is heard, by its direction and distance, as the game's sound engine does it. What the engine does with
    /// direction isn't written anywhere, so it is measured in the engine itself, at <see cref="Points"/>.
    /// </summary>
    internal sealed class PanLaw
    {
        // The left is the mirror of the right, and below of above.
        private const int Around = 13, Turn = 15, Heights = 4, Rise = 30;
        /// <summary>In metres. From the last on nothing changes but the loudness.</summary>
        internal static readonly float[] Distances = { 0, .5f, 1, 2, 4, 8, 16 };

        /// <summary>For each point, without what the distance takes away.</summary>
        private readonly Gains[] _table;

        /// <summary>
        /// Whether it goes by the distance in multiples of the nearest one that a sound has, and not in metres. For nearly all of
        /// the game's sounds that is the same.
        /// </summary>
        internal bool ByNearest;

        internal bool IsMeasured { get; }

        /// <param name="table">In the order of <see cref="Points"/>.</param>
        internal PanLaw(Gains[] table) : this(table, true) { }

        private PanLaw(Gains[] table, bool isMeasured)
        {
            if (table.Length != Around * Heights * Distances.Length)
                throw new ArgumentException("A law has to have all of its points.");
            _table = table;
            IsMeasured = isMeasured;
        }

        /// <summary>From the listener, who looks along z with x to the right.</summary>
        internal static readonly Vector3[] Points = MakePoints();

        private static Vector3[] MakePoints()
        {
            var points = new List<Vector3>();
            foreach (float distance in Distances)
                for (int height = 0; height < Heights; height++)
                    for (int around = 0; around < Around; around++)
                        points.Add(Direction(around * Turn, height * Rise) * distance);
            return points.ToArray();
        }

        private static Vector3 Direction(double around, double up)
        {
            const double Degree = Math.PI / 180;
            double flat = Math.Cos(up * Degree);
            return new Vector3((float)(Math.Sin(around * Degree) * flat), (float)Math.Sin(up * Degree), (float)(Math.Cos(around * Degree) * flat));
        }

        /// <summary>A good guess, for when it couldn't be measured: wide when it is close, and one point far away.</summary>
        internal static PanLaw Usual()
        {
            var table = new List<Gains>();
            foreach (Vector3 p in Points)
            {
                float distance = p.magnitude, far = Math.Min(distance / 2, 1);
                double side = distance > 0 ? p.x / distance : 0, angle = (side + 1) * Math.PI / 4;
                float left = (float)(Math.Cos(angle) / Math.Sqrt(2)), right = (float)(Math.Sin(angle) / Math.Sqrt(2));
                table.Add(new Gains { LL = .95f, LR = .31f, RL = .31f, RR = .95f } * (1 - far) + new Gains { LL = left, LR = right, RL = left, RR = right } * far);
            }
            return new PanLaw(table.ToArray(), false);
        }

        /// <param name="place">From the listener, who looks along z with x to the right.</param>
        /// <param name="nearest">Up to where the sound is at its loudest.</param>
        internal Gains At(Vector3 place, float nearest)
        {
            double flat = Math.Sqrt((double)place.x * place.x + (double)place.z * place.z), distance = Math.Sqrt(flat * flat + (double)place.y * place.y);
            if (!(distance < 1e6))
                return default;
            float far = (float)(ByNearest && nearest > 0 ? distance / nearest : distance);
            int d = 0;
            while (d < Distances.Length - 2 && far >= Distances[d + 1])
                d++;
            float between = Math.Min((far - Distances[d]) / (Distances[d + 1] - Distances[d]), 1);
            double around = Math.Abs(Math.Atan2(place.x, place.z)) * 180 / Math.PI / Turn, up = Math.Atan2(Math.Abs(place.y), flat) * 180 / Math.PI / Rise;
            int a = Math.Min((int)around, Around - 2), h = Math.Min((int)up, Heights - 2);
            Gains found = Of(d, h, a, (float)(up - h), (float)(around - a)) * (1 - between) + Of(d + 1, h, a, (float)(up - h), (float)(around - a)) * between;
            return place.x < 0 ? found.Mirrored : found;
        }

        private Gains Of(int distance, int height, int around, float up, float on)
        {
            int at = (distance * Heights + height) * Around + around;
            return (_table[at] * (1 - on) + _table[at + 1] * on) * (1 - up) + (_table[at + Around] * (1 - on) + _table[at + Around + 1] * on) * up;
        }

        /// <summary>What the distance leaves of a sound: 1 up close, and in most cases nothing far away.</summary>
        /// <param name="curve">The sound engine's own number, see DSP_PAN_3D_ROLLOFF_TYPE.</param>
        internal static float Fall(int curve, float nearest, float farthest, float distance)
        {
            if (!(distance >= 0) || !(nearest >= 0) || !(farthest >= 0))
                return 0;
            if (distance <= nearest)
                return 1;
            float rest = farthest > nearest ? Math.Max((farthest - distance) / (farthest - nearest), 0) : 0;
            float inverse = nearest > 0 ? nearest / Math.Min(distance, Math.Max(farthest, nearest)) : 0;
            switch (curve)
            {
                case 1:
                    return rest;
                case 2:
                    return inverse;
                case 3:
                    return Math.Min(inverse, rest * rest);
                default:
                    return rest * rest;
            }
        }
    }
}
