using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// How many times as big as its model something is, in each direction. A file can say anything up to two million, and parts inside
    /// each other multiply, until the engine can't count with it any more.
    /// </summary>
    internal static class ModelSizes
    {
        /// <summary>One effect of the game's for holing out has 1,000, and the beam of a railgun that charges over 200.</summary>
        private const float Largest = 10_000;
        /// <summary>A golfer is never this big. A giant is about twice as big as others.</summary>
        private const float LargestGolfer = 10;

        internal static Vector3 Limit(Vector3 size) => Within(size, Largest);

        internal static Vector3 LimitGolfer(Vector3 size) => Within(size, LargestGolfer);

        private static Vector3 Within(Vector3 size, float most) => new Vector3(Mathf.Clamp(size.x, -most, most), Mathf.Clamp(size.y, -most, most), Mathf.Clamp(size.z, -most, most));
    }
}
