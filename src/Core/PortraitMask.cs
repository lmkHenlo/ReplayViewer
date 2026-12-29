using System;

namespace ReplayViewer
{
    /// <summary>
    /// Makes the shot on white that nobody could take: from the one on black, and from a mask that is white where nothing is and
    /// black where a golfer is. What is only seen through, like glass, isn't in the mask and counts for as much as it shines.
    /// Whether the mask is the right way up, and of the same golfer, is found out by the light in the shot.
    /// </summary>
    internal sealed class PortraitMask
    {
        private const int Shot = PortraitPicture.Shot;
        /// <summary>From here on a pixel of the shot has light in it, and from here on one of the mask is more nothing than golfer.</summary>
        private const int Lit = 16, HalfClear = 128;
        /// <summary>By how much better it has to fit upside down, and how well it has to fit at all.</summary>
        private const float Clearly = .1f, LeastFit = .5f;

        /// <summary>It was upside down, and has been turned.</summary>
        internal bool IsUpsideDown { get; private set; }
        /// <summary>What has light and is in the mask, as a part of what is in either.</summary>
        internal float Fit { get; private set; }
        /// <summary>Why it can't be used, or null when it can.</summary>
        internal string Problem => Fit < LeastFit ? "the mask doesn't fit" : null;

        /// <param name="mask">Becomes the shot on white.</param>
        /// <param name="linear">The screen mixes light, and not the numbers that are saved.</param>
        internal static PortraitMask Fill(byte[] onBlack, byte[] mask, bool linear)
        {
            var found = new PortraitMask { Fit = FitOf(onBlack, mask, false) };
            float turned = FitOf(onBlack, mask, true);
            if (turned > found.Fit + Clearly)
            {
                found.IsUpsideDown = true;
                found.Fit = turned;
                Turn(mask);
            }
            for (int i = 0; i < mask.Length; i++)
                mask[i] = PortraitPicture.Encoded(PortraitPicture.Decoded(onBlack[i], linear) + PortraitPicture.Decoded(mask[i], linear), linear);
            return found;
        }

        private static float FitOf(byte[] onBlack, byte[] mask, bool turned)
        {
            int both = 0, either = 0;
            for (int y = 0; y < Shot; y++)
                for (int x = 0, at = y * Shot * 4, there = (turned ? Shot - 1 - y : y) * Shot * 4; x < Shot; x++, at += 4, there += 4)
                {
                    bool isLit = Math.Max(onBlack[at], Math.Max(onBlack[at + 1], onBlack[at + 2])) >= Lit, isMasked = mask[there + 1] < HalfClear;
                    both += isLit && isMasked ? 1 : 0;
                    either += isLit || isMasked ? 1 : 0;
                }
            // With nobody in either there is nothing to say against the mask.
            return either == 0 ? 1 : (float)both / either;
        }

        /// <summary>Its rows from the last to the first.</summary>
        private static void Turn(byte[] mask)
        {
            const int row = Shot * 4;
            var one = new byte[row];
            for (int low = 0, high = mask.Length - row; low < high; low += row, high -= row)
            {
                Array.Copy(mask, low, one, 0, row);
                Array.Copy(mask, high, mask, low, row);
                Array.Copy(one, 0, mask, high, row);
            }
        }
    }
}
