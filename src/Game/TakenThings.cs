using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What the game has taken from one of its pools and not put back yet. It keeps no list of that itself, so whoever
    /// listens to its methods tells this. That is in the middle of the game's code, up to hundreds of times a second, so it
    /// only touches the list and looks at the clock.
    /// </summary>
    internal sealed class TakenThings : TakenList<Component>
    {
        /// <summary>The game's time, by which its effects play.</summary>
        internal override double Now => Time.timeAsDouble;

        protected override bool IsGone(Component thing) => thing == null;
    }
}
