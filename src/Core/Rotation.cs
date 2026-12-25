using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The rotation maths the replay needs. Unity's own calls into the engine, which isn't there in the tests, and
    /// measures small angles badly; this works in double precision.
    /// </summary>
    internal static class Rotation
    {
        /// <summary>
        /// A packed rotation is which of the four parts is largest (2 bits), then the other three in order, 15 bits
        /// each. The largest follows from them. None of the three can be over <see cref="PartRange"/>.
        /// </summary>
        internal const int PartBits = 15;
        /// <summary>A packed part runs from 0 to twice this; this itself is exactly 0.</summary>
        internal const int PartMiddle = (1 << (PartBits - 1)) - 1;
        private const double PartRange = 0.70710678118654752;

        internal static bool IsFinite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);

        /// <summary>The rotation at length 1. No rotation at all when it has no usable length.</summary>
        internal static Quaternion Normalized(Quaternion q) => Normalized(q.x, q.y, q.z, q.w);

        private static Quaternion Normalized(double x, double y, double z, double w)
        {
            double length = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (!(length > 0) || double.IsInfinity(length))
                return Quaternion.identity;
            return new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
        }

        /// <summary>Packs a rotation into 47 bits, within 0.01 degrees.</summary>
        internal static ulong Pack(Quaternion q)
        {
            q = Normalized(q);
            int largest = 0;
            for (int i = 1; i < 4; i++)
                if (Math.Abs(q[i]) > Math.Abs(q[largest]))
                    largest = i;
            // The same rotation has two signs. The one whose largest part is positive is packed.
            double scale = (q[largest] < 0 ? -PartMiddle : PartMiddle) / PartRange;
            ulong bits = (ulong)largest;
            for (int i = 0; i < 4; i++)
                if (i != largest)
                    bits = bits << PartBits | (uint)Math.Min(Math.Max((int)Math.Round(q[i] * scale) + PartMiddle, 0), 2 * PartMiddle);
            return bits;
        }

        /// <summary>Whatever the bits, the result is a rotation.</summary>
        internal static Quaternion Unpack(ulong bits)
        {
            const uint Mask = (1u << PartBits) - 1;
            double a = Part(bits >> 2 * PartBits & Mask), b = Part(bits >> PartBits & Mask), c = Part(bits & Mask);
            double d = Math.Sqrt(Math.Max(0, 1 - a * a - b * b - c * c));
            switch (bits >> 3 * PartBits & 3)
            {
                case 0: return Normalized(d, a, b, c);
                case 1: return Normalized(a, d, b, c);
                case 2: return Normalized(a, b, d, c);
                default: return Normalized(a, b, c, d);
            }
        }

        private static double Part(ulong packed) => ((double)packed - PartMiddle) * (PartRange / PartMiddle);

        /// <summary>The angle from one rotation to another, 0 to 180 degrees. Neither needs to have length 1.</summary>
        internal static double Angle(Quaternion a, Quaternion b)
        {
            // The turn from a to b, whose half angle comes from its sine and cosine: exact even near 0.
            double x = (double)a.w * b.x - (double)a.x * b.w - (double)a.y * b.z + (double)a.z * b.y;
            double y = (double)a.w * b.y - (double)a.y * b.w - (double)a.z * b.x + (double)a.x * b.z;
            double z = (double)a.w * b.z - (double)a.z * b.w - (double)a.x * b.y + (double)a.y * b.x;
            return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), Math.Abs(Dot(a, b))) * (360 / Math.PI);
        }

        private static double Dot(Quaternion a, Quaternion b) => (double)a.x * b.x + (double)a.y * b.y + (double)a.z * b.z + (double)a.w * b.w;

        /// <summary>
        /// From <paramref name="a"/> at 0 to <paramref name="b"/> at 1, turning evenly the short way round. Both have
        /// length 1.
        /// </summary>
        internal static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            double dot = Dot(a, b), fromA = 1 - t, fromB = t;
            // Nearly equal ones are mixed as they are: the sine would be close to 0.
            if (Math.Abs(dot) < .9999999)
            {
                double angle = Math.Acos(Math.Abs(dot)), sine = Math.Sin(angle);
                fromA = Math.Sin(fromA * angle) / sine;
                fromB = Math.Sin(fromB * angle) / sine;
            }
            if (dot < 0)
                fromB = -fromB;
            return Normalized(a.x * fromA + b.x * fromB, a.y * fromA + b.y * fromB, a.z * fromA + b.z * fromB, a.w * fromA + b.w * fromB);
        }

        /// <summary>
        /// The turn of a camera that looks this far around, from north clockwise, and this far down, in degrees. The same as
        /// Unity's Euler(pitch, yaw, 0).
        /// </summary>
        internal static Quaternion FromAngles(float yaw, float pitch)
        {
            double y = yaw * (Math.PI / 360), x = pitch * (Math.PI / 360);
            return Normalized(Math.Sin(x) * Math.Cos(y), Math.Cos(x) * Math.Sin(y), -Math.Sin(x) * Math.Sin(y), Math.Cos(x) * Math.Cos(y));
        }

        /// <summary>Which way something looks, in degrees: around from north clockwise, within 180 of it, and down.</summary>
        internal static void Angles(Quaternion q, out float yaw, out float pitch)
        {
            // Where its own forward points.
            double x = 2 * ((double)q.x * q.z + (double)q.w * q.y), y = 2 * ((double)q.y * q.z - (double)q.w * q.x);
            double z = 1 - 2 * ((double)q.x * q.x + (double)q.y * q.y);
            yaw = (float)(Math.Atan2(x, z) * (180 / Math.PI));
            pitch = (float)(-Math.Atan2(y, Math.Sqrt(x * x + z * z)) * (180 / Math.PI));
        }

        /// <summary>How far it is from one angle to another the short way round, in degrees.</summary>
        internal static float Between(float from, float to) => (float)Math.IEEERemainder((double)to - from, 360);

        /// <summary>The way back, for a rotation of length 1.</summary>
        internal static Quaternion Conjugate(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
    }
}
