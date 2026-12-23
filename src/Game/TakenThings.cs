using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What the game has taken from one of its pools and not put back yet. It keeps no list of that itself, so whoever
    /// listens to its methods tells this. That is in the middle of the game's code, up to hundreds of times a second, so it
    /// only touches the list.
    /// </summary>
    internal sealed class TakenThings : TakenList<Component>
    {
        protected override bool IsGone(Component thing) => thing == null;
    }
}
