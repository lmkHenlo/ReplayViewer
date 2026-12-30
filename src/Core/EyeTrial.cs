namespace ReplayViewer
{
    /// <summary>
    /// Ways that first person could be, to be tried one against the other. Only a build made for checking has a key for that; in all
    /// others it stays as it is at first.
    /// </summary>
    internal sealed class EyeTrial
    {
        /// <summary>One for all holes and replays, until the game closes.</summary>
        internal static readonly EyeTrial Now = new EyeTrial();

        /// <summary>In knockouts and dives the camera goes behind the player until they are up again.</summary>
        internal bool StepsOut { get; private set; }

        /// <returns>What to say of it.</returns>
        internal string SwitchFalls() => $"Trial: {((StepsOut = !StepsOut) ? "third" : "first")} person in knockouts and dives";
    }
}
