namespace ReplayViewer
{
    /// <summary>
    /// Ways that first person could be, to be tried one against the other. Only a build made for checking has keys for them; in all
    /// others it stays as it is at first.
    /// </summary>
    internal sealed class EyeTrial
    {
        /// <summary>One for all holes and replays, until the game closes.</summary>
        internal static readonly EyeTrial Now = new EyeTrial();

        private static readonly float[] Shares = { EyeLook.UsualShare, 1, 0 };
        private int _share;

        /// <summary>Whoever is looked through has a body, but for the head. Else there is only its shadow.</summary>
        internal bool HasBody { get; private set; } = true;

        /// <summary>How much of the head's movement the view goes along with, from 0 to 1.</summary>
        internal float Share => Shares[_share];

        /// <summary>In knockouts and dives the camera goes behind the player until they are up again.</summary>
        internal bool StepsOut { get; private set; }

        /// <returns>What to say of it. So do the others.</returns>
        internal string SwitchBody() => "Trial: body " + ((HasBody = !HasBody) ? "shown" : "hidden");

        internal string NextShare()
        {
            _share = (_share + 1) % Shares.Length;
            return $"Trial: head movement {(int)(Share * 100 + .5f)}%";
        }

        internal string SwitchFalls() => $"Trial: {((StepsOut = !StepsOut) ? "third" : "first")} person in knockouts and dives";
    }
}
