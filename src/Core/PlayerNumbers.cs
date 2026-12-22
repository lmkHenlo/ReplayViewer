namespace ReplayViewer
{
    /// <summary>
    /// The numbers of the player's animator that a replay holds, by the animator's own names. A number's place here is its
    /// slot in the files: add new ones at the end only.
    /// </summary>
    internal static partial class PlayerNumbers
    {
        /// <summary>
        /// A half turn is for an angle, which goes on at minus that after that: 180 in degrees, 1 as a share of 180
        /// degrees. It is 0 for a plain number.
        /// </summary>
        internal static readonly (string Name, float HalfTurn)[] Slots =
        {
            ("Item aim pitch", 0),
            ("Golf cart forward acceleration", 0),
            ("Golf cart right acceleration", 0),
            ("Golf cart steering", 0),
            ("Smooth input forward", 0),
            ("Smooth input right", 0),
            ("Smoothed horizontal speed", 0),
            ("Movement local yaw", 180),
            ("Last grounded leading foot float", 0),
            ("Strafe strength", 0),
            ("Wading in water float", 0),
            ("Water wading speed", 0),
            ("Knockout hit flinch", 0),
            ("Knockout roll normalized yaw", 1),
            ("Knockout groundedness", 0),
            ("Is grounded float", 0),
            ("Swing charge", 0),
        };

        /// <summary>The half turn of a slot; 0 also for a slot there is none of.</summary>
        internal static float HalfTurn(int slot) => slot >= 0 && slot < Slots.Length ? Slots[slot].HalfTurn : 0;
    }
}
