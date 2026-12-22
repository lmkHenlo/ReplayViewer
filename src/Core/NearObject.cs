using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Finds the object of a level that a recorded thing is when none has its key. An update that edits a hole can give its
    /// objects other numbers, but most of them stay where they were.
    /// </summary>
    internal static class NearObject
    {
        /// <summary>In metres.</summary>
        private const float Reach = 1;

        /// <summary>
        /// For each thing, where in the list the nearest object with its name is, or -1 when there is none within a metre.
        /// No two get the same one.
        /// </summary>
        internal static int[] Find(IReadOnlyList<(string Name, Vector3 Place)> things, IReadOnlyList<(string Name, Vector3 Place)> objects)
        {
            var pairs = new List<(float Distance, int Thing, int Object)>();
            for (int i = 0; i < things.Count; i++)
                for (int k = 0; k < objects.Count; k++)
                {
                    float distance = (things[i].Place - objects[k].Place).sqrMagnitude;
                    if (distance <= Reach * Reach && things[i].Name == objects[k].Name)
                        pairs.Add((distance, i, k));
                }
            pairs.Sort();

            var found = new int[things.Count];
            Array.Fill(found, -1);
            var taken = new bool[objects.Count];
            foreach ((float _, int thing, int one) in pairs)
            {
                if (found[thing] >= 0 || taken[one])
                    continue;
                found[thing] = one;
                taken[one] = true;
            }
            return found;
        }
    }
}
