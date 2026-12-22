namespace ReplayViewer
{
    /// <summary>
    /// What a replay shows of a player at a moment. All but <see cref="Shown"/> is left out when they aren't shown.
    /// </summary>
    internal struct PlayerLook
    {
        internal bool Shown;
        /// <summary>Hidden by smoke: a replay shows them all the same, as a faint figure.</summary>
        internal bool Faint;
        internal bool Blinded, KnockedOut, SpringBoots;
        /// <summary>What is in each hand, by the game's own numbers. A file can hold any number.</summary>
        internal int Right, Left;
        /// <summary>The name of the set of animations the body uses. Empty when the file doesn't say.</summary>
        internal string Animations;

        internal static PlayerLook At(EntityTrack player, int time)
        {
            var look = new PlayerLook { Animations = "" };
            StepTrack looks = player.Step(StepKind.Look, 0);
            if (!player.Here(time) || !HasPlace(player) || looks == null || looks.Find(time) < 0)
                return look;
            var now = (Look)looks.At(time);
            // What carries them isn't shown yet, and their place says nothing without it.
            if ((now & (Look.Visible | Look.SmokeHidden)) == 0 || player.Pose.CarrierAt(time) != 0)
                return look;
            look.Shown = true;
            look.Faint = (now & Look.SmokeHidden) != 0;
            look.Blinded = (now & Look.Blinded) != 0;
            look.KnockedOut = (now & Look.KnockedOut) != 0;
            look.SpringBoots = (now & Look.SpringBoots) != 0;
            look.Right = player.Step(StepKind.RightHand, 0)?.At(time) ?? 0;
            look.Left = player.Step(StepKind.LeftHand, 0)?.At(time) ?? 0;
            look.Animations = player.Step(StepKind.Animations, 0)?.TextAt(time) ?? "";
            return look;
        }

        /// <summary>Whether a ball shows at a moment.</summary>
        internal static bool OfBall(EntityTrack ball, int time) =>
            ball.Here(time) && HasPlace(ball) && ball.Step(StepKind.Shown, 0)?.At(time) == 1;

        /// <summary>Someone who joined to watch was in the match without a body.</summary>
        internal static bool HasPlace(EntityTrack thing) => thing.Pose != null && thing.Pose.Count > 0;
    }
}
