namespace ReplayViewer
{
    /// <summary>When a player dives. Their animator says so, and that is saved of everyone.</summary>
    internal static class Falls
    {
        /// <summary>The states of the body in a dive, from the jump until they stand.</summary>
        private static readonly int[] Diving = SwingStates.Of("Base Layer.In air.Dive.",
            "Regular dive.Into dive.Regular dive", "Regular dive.Into dive.Rocket driver swing miss dive", "Regular dive.Regular dive fall cycle", "Regular dive.Regular dive landing",
            "Regular dive.Regular dive ground cycle", "Regular dive.Regular dive get up", "Elephant gun dive.Elephant gun dive", "Elephant gun dive.Elephant gun dive fall cycle",
            "Elephant gun dive.Elephant gun dive landing", "Elephant gun dive.Elephant gun dive ground cycle", "Elephant gun dive.Elephant gun dive get up.Regular elephant gun dive get up",
            "Elephant gun dive.Elephant gun dive get up.Final shot elephant gun dive get up");

        internal static bool Dives(EntityTrack player, int time)
        {
            if (!(player.Anim(0, SwingStates.Body) is AnimTrack body))
                return false;
            body.At(time, out AnimPose pose);
            return SwingStates.Is(Diving, pose.State, pose.Next);
        }
    }
}
