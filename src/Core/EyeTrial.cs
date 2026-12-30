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

        /// <summary>What is around the body of whoever is looked through isn't drawn: shields, smoke, fire, and what coffee and cold do.</summary>
        internal bool HidesAround { get; private set; }

        /// <returns>What to say of it.</returns>
        internal string SwitchAround() => $"Trial: shields and smoke {((HidesAround = !HidesAround) ? "hidden" : "shown")}";
    }
}
