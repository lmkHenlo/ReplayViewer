using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ReplayViewer
{
    /// <summary>For Unity's things their own way to compare asks the engine, and takes all that are destroyed for the same.</summary>
    internal sealed class ByReference<T> : IEqualityComparer<T> where T : class
    {
        public bool Equals(T a, T b) => ReferenceEquals(a, b);
        public int GetHashCode(T thing) => RuntimeHelpers.GetHashCode(thing);
    }
}
