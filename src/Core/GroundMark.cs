using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// A stretch of the swing meter that says what the ball would land on. The three kinds are the game's numbers, or -1.
    /// </summary>
    internal struct GroundMark
    {
        private const int HazardShift = 8, OutOfBoundsShift = 12, OutsideFlag = 1 << 16, MaybeFlag = 1 << 17;
        private const float Highest = 2;

        /// <summary>The ground, or a hazard of the hole instead, or one outside of the course.</summary>
        internal int Layer, Hazard, OutOfBounds;
        /// <summary>Beyond the edge of the course, or where lava comes and goes.</summary>
        internal bool IsOutside, IsMaybeHazard;
        /// <summary>From 0 to 1 of the meter.</summary>
        internal float Start, End;

        /// <summary>What it is, as the one number in the file.</summary>
        internal readonly int Kind =>
            Mathf.Clamp(Layer + 1, 0, 255) | Mathf.Clamp(Hazard + 1, 0, 15) << HazardShift | Mathf.Clamp(OutOfBounds + 1, 0, 15) << OutOfBoundsShift
            | (IsOutside ? OutsideFlag : 0) | (IsMaybeHazard ? MaybeFlag : 0);

        internal static GroundMark Of(int kind) => new GroundMark
        {
            Layer = (kind & 255) - 1,
            Hazard = (kind >> HazardShift & 15) - 1,
            OutOfBounds = (kind >> OutOfBoundsShift & 15) - 1,
            IsOutside = (kind & OutsideFlag) != 0,
            IsMaybeHazard = (kind & MaybeFlag) != 0,
        };

        /// <summary>Fills the list with the marks at a moment, in the order the game draws them.</summary>
        internal static void At(ScreenTrack screen, int time, List<GroundMark> marks)
        {
            marks.Clear();
            int count = screen.Whole(time, ScreenSlots.MarkCount, 0, ScreenSlots.MostMarks);
            for (int i = 0; i < count; i++)
            {
                int slot = ScreenSlots.Marks + 3 * i;
                if (!screen.Has(time, (byte)slot))
                    continue;
                GroundMark mark = Of(screen.Whole(time, slot, 0, int.MaxValue >> 8));
                mark.Start = Mathf.Clamp(screen.At(time, (byte)(slot + 1)), 0, Highest);
                mark.End = Mathf.Clamp(screen.At(time, (byte)(slot + 2)), 0, Highest);
                marks.Add(mark);
            }
            PutInOrder(marks);
        }

        /// <summary>Puts them in the order the game draws them.</summary>
        internal static void PutInOrder(List<GroundMark> marks)
        {
            for (int i = 1; i < marks.Count; i++)
            {
                GroundMark mark = marks[i];
                int at = i;
                for (; at > 0 && IsOver(marks[at - 1], mark); at--)
                    marks[at] = marks[at - 1];
                marks[at] = mark;
            }
        }

        /// <summary>
        /// They overlap a little, so the order shows. The game sorts them like this
        /// (PlayerGolfer.TerrainLayerNormalizedSwingPowerComparer).
        /// </summary>
        private static bool IsOver(in GroundMark a, in GroundMark b)
        {
            if (a.IsOutside != b.IsOutside)
                return a.IsOutside;
            if (a.IsMaybeHazard != b.IsMaybeHazard)
                return a.IsMaybeHazard;
            if (a.OutOfBounds != b.OutOfBounds)
                return a.OutOfBounds > b.OutOfBounds;
            if (a.Hazard != b.Hazard)
                return a.Hazard > b.Hazard;
            // The same ground on both sides of something else: neither covers the other.
            return a.Layer < b.Layer;
        }
    }
}
