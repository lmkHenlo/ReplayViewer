using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// How close the marks on the swing meter are when they are worked out, by your own swings: those are also saved as the game
    /// had them. Nobody can try that outside of the game.
    /// </summary>
    internal sealed class GroundReport
    {
        /// <summary>So many places along the meter are looked at.</summary>
        private const int Places = 100;

        private int _looks, _empty, _madeUp, _same, _all, _whole, _flags, _flagsApart;
        private double _flagOff;

        /// <summary>Both in the order the game draws them.</summary>
        internal void Add(List<GroundMark> saved, List<GroundMark> made)
        {
            int same = 0, all = 0;
            for (int i = 0; i < Places; i++)
            {
                float at = (i + .5f) / Places;
                int there = KindAt(saved, at);
                if (there == 0)
                    continue;
                all++;
                same += KindAt(made, at) == there ? 1 : 0;
            }
            if (all == 0)
            {
                _empty++;
                _madeUp += made.Count > 0 ? 1 : 0;
                return;
            }
            _looks++;
            _all += all;
            _same += same;
            _whole += same >= all * .95f ? 1 : 0;
        }

        /// <param name="saved">The power that reaches the hole, or below 0 for no flag.</param>
        internal void AddFlag(float saved, float made)
        {
            if (saved < 0 && made < 0)
                return;
            if (saved < 0 || made < 0)
            {
                _flagsApart++;
                return;
            }
            _flags++;
            _flagOff += Math.Abs(saved - made);
        }

        /// <summary>The one that is drawn over the others. 0 for none.</summary>
        private static int KindAt(List<GroundMark> marks, float at)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].Start <= at && marks[i].End >= at)
                    return marks[i].Kind;
            return 0;
        }

        /// <summary>Null when there was nothing to compare.</summary>
        internal string Line()
        {
            if (_looks + _empty + _flags + _flagsApart == 0)
                return null;
            string flag = _flags + _flagsApart == 0 ? "" : FormattableString.Invariant($" The flag is {(_flags == 0 ? 0 : 100 * _flagOff / _flags):F1}% of the meter off, and {_flagsApart} of {_flags + _flagsApart} times only one of them has it.");
            return FormattableString.Invariant($"The ground ahead, worked out for {_looks} looks at your own meter: {(_all == 0 ? 0 : 100.0 * _same / _all):F0}% of it is as the game had it, and {_whole} are right as a whole. The game had none in {_empty} more, and {_madeUp} of those have some here.{flag}");
        }
    }
}
