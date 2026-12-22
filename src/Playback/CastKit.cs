using System;

namespace ReplayViewer
{
    /// <summary>What the doubles of a hole share.</summary>
    internal sealed class CastKit
    {
        internal readonly HoleTimeline Hole;
        internal readonly ModelShop Models = new ModelShop();
        internal readonly PartLoads Loads;
        internal readonly Gaps Gaps;
        /// <summary>Whether players have their team's colours.</summary>
        private readonly bool _teams;
        /// <summary>Null when this version of the game has no such thing.</summary>
        internal readonly NearFade Fade;
        /// <summary>Known from the first body on.</summary>
        internal AnimationSets Sets;

        internal CastKit(HoleTimeline hole, PartLoads loads, Gaps gaps)
        {
            Hole = hole;
            _teams = hole.Info.Mode == HoleInfo.Teams;
            Loads = loads;
            Gaps = gaps;
            Fade = NearFade.Find(gaps);
        }

        /// <summary>The team whose colours a player has. A file can hold any number.</summary>
        internal Team TeamOf(PlayerRecord player) =>
            _teams && Enum.IsDefined(typeof(Team), player.Team) ? (Team)player.Team : Team.None;
    }
}
