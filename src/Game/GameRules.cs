namespace ReplayViewer
{
    /// <summary>What a replay needs of the game's own settings.</summary>
    internal static class GameRules
    {
        internal static ChargeRules Charges()
        {
            GolfSettings golf = GameManager.GolfSettings;
            ItemSettings items = GameManager.ItemSettings;
            return new ChargeRules
            {
                SwingSeconds = golf.SwingChargeRiseDuration, SwingRest = golf.SwingRegularFullChargeCoyoteTime, SwingOver = golf.MaxSwingOvercharge,
                RocketLeast = items.RocketDriverBaseNormalizedSwingPower, RocketFull = items.RocketDriverFullNormalizedSwingPower,
                GiantLeast = items.JumboBurgerGiantFormBaseNormalizedSwingPower, GiantFull = items.JumboBurgerGiantFormFullNormalizedSwingPower,
                RailgunSeconds = items.RailgunChargeDuration, FireballSeconds = items.FireballChargeDuration,
            };
        }
    }
}
