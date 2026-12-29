using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The players as something that a crosshair can be on. Their doubles have nothing to run into, so each is taken for a plain
    /// upright shape with round ends where they stood.
    /// </summary>
    internal static class UprightBodies
    {
        /// <summary>Of somebody of the usual size, in metres.</summary>
        internal const float Radius = .35f, Tall = 1.7f;

        /// <summary>How far away the first of them is, or infinity.</summary>
        /// <param name="but">Who doesn't count: the one who looks.</param>
        /// <param name="way">Of length 1.</param>
        internal static float Ahead(HoleTimeline hole, List<Watchable> people, Watchable but, int time, Vector3 from, Vector3 way)
        {
            float first = float.PositiveInfinity;
            foreach (Watchable one in people)
                if (!ReferenceEquals(one, but) && one.Track != null && LastSeen.Shows(one.Track, time) && hole.PlaceOf(one.Track, time, out Vector3 feet, out _))
                    first = Math.Min(first, To(feet, Followed.SizeOf(one.Track, time), from, way));
            return first;
        }

        /// <summary>How far away one of them is, or infinity when the way goes past it or begins in it.</summary>
        internal static float To(Vector3 feet, float size, Vector3 from, Vector3 way)
        {
            float radius = Radius * size, low = radius, high = Tall * size - radius;
            Vector3 at = from - feet;
            if (new Vector3(at.x, at.y - Mathf.Clamp(at.y, low, high), at.z).sqrMagnitude < radius * radius)
                return float.PositiveInfinity;
            float across = way.x * way.x + way.z * way.z;
            if (across > 1e-9f && Enters(across, at.x * way.x + at.z * way.z, at.x * at.x + at.z * at.z - radius * radius, out float side))
            {
                float height = at.y + way.y * side;
                if (height >= low && height <= high)
                    return side;
            }
            return Math.Min(ToBall(at - low * Vector3.up, radius, way), ToBall(at - high * Vector3.up, radius, way));
        }

        private static float ToBall(Vector3 at, float radius, Vector3 way) =>
            Enters(1, Vector3.Dot(at, way), at.sqrMagnitude - radius * radius, out float distance) ? distance : float.PositiveInfinity;

        /// <summary>The first of the two solutions of a·x² + 2b·x + c = 0, when it is ahead.</summary>
        private static bool Enters(float a, float b, float c, out float at)
        {
            float root = b * b - a * c;
            at = root >= 0 ? (-b - Mathf.Sqrt(root)) / a : 0;
            return root >= 0 && at >= 0;
        }
    }
}
