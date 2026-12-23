using System.Runtime.CompilerServices;
using Ara;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The trails of a library that the game draws with: those of cart tyres and of a ball on the green. Apart from all else,
    /// as a method that names a type that is gone can't run.
    /// </summary>
    internal static class AraTrails
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Draw(Component trail, bool emits)
        {
            var one = (AraTrail)trail;
            one.enabled = true;
            one.emit = emits;
        }

        /// <summary>Nothing of it is left, and it draws nothing more.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void End(Component trail)
        {
            var one = (AraTrail)trail;
            one.points.Clear();
            one.emit = false;
            one.enabled = false;
        }

        /// <summary>Gives its points so many more seconds, or fewer.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Lengthen(Component trail, float seconds)
        {
            ElasticArray<AraTrail.Point> points = ((AraTrail)trail).points;
            for (int i = 0; i < points.Count; i++)
                points.Data[i].life += seconds;
        }
    }
}
