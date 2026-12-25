using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>For the check report: how long each view was watched, in seconds of real time.</summary>
    internal sealed class ViewTimes
    {
        private static readonly string[] Names = { "another player's view", "third person", "the ball", "the free camera", "your own view" };
        private const int Own = 4;

        private readonly double[] _seconds = new double[Names.Length];

        internal void Pass(ViewKind kind, bool own, double seconds) => _seconds[own ? Own : (int)kind] += seconds;

        internal string Line()
        {
            var parts = new List<string>();
            for (int i = 0; i < Names.Length; i++)
                if (_seconds[i] > 0)
                    parts.Add(FormattableString.Invariant($"{Names[i]} {_seconds[i]:F0} s"));
            return parts.Count == 0 ? "none" : string.Join(", ", parts);
        }
    }
}
