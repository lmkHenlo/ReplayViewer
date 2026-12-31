using System.Collections;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the parts have to know of the view that is shown.</summary>
    internal sealed class ShownView
    {
        /// <summary>It is what the player who recorded the replay saw.</summary>
        internal bool IsOwn = true;
        /// <summary>The player whom it is of, or 0.</summary>
        internal int Of;
        /// <summary>The player through whose eyes it is, or 0.</summary>
        internal int EyesOf;
        /// <summary>The other player through whose railgun's scope it is, or 0. Nothing of their body shows then.</summary>
        internal int ScopeOf;
        /// <summary>Into whose scope the camera glides, and out of whose. 0 for nobody.</summary>
        internal int ScopeTo, ScopeLeft;
        /// <summary>Whose eyes the camera is near to while it glides there, or away from them.</summary>
        internal CloseTo To, Left;

        /// <summary>What a player charges is seen from the scope, or from close to it on the way there or back.</summary>
        internal bool IsAtScopeOf(int player) => player != 0 && (player == ScopeOf || player == ScopeTo || player == ScopeLeft);

        /// <summary>How near the camera is to somebody's eyes, see <see cref="NearEyes"/>: 1 at them, and 0 for all but two at most.</summary>
        internal float ClosenessOf(int player) =>
            player == 0 ? 0 : player == EyesOf ? 1 : Mathf.Max(player == To.Player ? To.Closeness : 0, player == Left.Player ? Left.Closeness : 0);
    }

    /// <summary>
    /// What is put on a hole once its scene is up: its players and balls, or its carts, items and hazards. The session
    /// treats all of them alike, and goes on without one that fails.
    /// </summary>
    internal abstract class StagePart
    {
        /// <summary>Whether all is there that can be.</summary>
        internal bool IsBuilt { get; private protected set; }

        /// <summary>For stepped work behind the loading screen. Gives up when it is told to stop.</summary>
        internal abstract IEnumerator Build();

        /// <summary>To be called before the animations run.</summary>
        internal abstract void Move(int time);

        /// <summary>To be called every frame once the animations have run.</summary>
        internal abstract void Finish(int time);

        /// <summary>To be called every frame once the camera is where it is in it, for whatever goes by what is in front of it.</summary>
        internal virtual void Film(int time) { }

        /// <summary>The chest of a player's double. Null for one who isn't shown, or isn't here.</summary>
        internal virtual Transform ChestOf(int player) => null;

        /// <summary>To be called while the hole's scene is still there. Whatever goes wrong, all of it is let go of.</summary>
        internal abstract void LetGo();
    }
}
