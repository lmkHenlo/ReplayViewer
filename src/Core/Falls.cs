namespace ReplayViewer
{
    /// <summary>When a player is knocked out or dives, until they are up again. Their animator says so, and that is saved of everyone.</summary>
    internal static class Falls
    {
        /// <summary>The states of the body in a dive, from the jump until they stand.</summary>
        private static readonly int[] Diving = SwingStates.Of("Base Layer.In air.Dive.",
            "Regular dive.Into dive.Regular dive", "Regular dive.Into dive.Rocket driver swing miss dive", "Regular dive.Regular dive fall cycle", "Regular dive.Regular dive landing",
            "Regular dive.Regular dive ground cycle", "Regular dive.Regular dive get up", "Elephant gun dive.Elephant gun dive", "Elephant gun dive.Elephant gun dive fall cycle",
            "Elephant gun dive.Elephant gun dive landing", "Elephant gun dive.Elephant gun dive ground cycle", "Elephant gun dive.Elephant gun dive get up.Regular elephant gun dive get up",
            "Elephant gun dive.Elephant gun dive get up.Final shot elephant gun dive get up");
        /// <summary>Those while they are knocked out and get up from it. The game calls the second no knockout any more.</summary>
        private static readonly int[] KnockedOut = SwingStates.Of("Base Layer.Knocked out.",
            "Knockout flail", "Knockout leg sweep", "Knockout recovery.Knockout recovery from back", "Knockout recovery.Knockout recovery from front",
            "Knockout recovery.Knockout recovery from left", "Knockout recovery.Knockout recovery from right");

        internal static bool Dives(EntityTrack player, int time) => IsBodyIn(Diving, player, time);

        internal static bool IsDown(EntityTrack player, int time) =>
            ((Look)(player.Step(StepKind.Look, 0)?.At(time) ?? 0) & Look.KnockedOut) != 0 || Dives(player, time) || IsBodyIn(KnockedOut, player, time);

        private static bool IsBodyIn(int[] states, EntityTrack player, int time)
        {
            if (!(player.Anim(0, SwingStates.Body) is AnimTrack body))
                return false;
            body.At(time, out AnimPose pose);
            return SwingStates.Is(states, pose.State, pose.Next);
        }
    }
}
