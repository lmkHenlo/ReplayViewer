using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What the doubles of a hole share.</summary>
    internal sealed class CastKit
    {
        /// <summary>How often a player can take the same item in hand. A file can claim more.</summary>
        private const int MostTimes = 1000;

        internal readonly HoleTimeline Hole;
        internal readonly EffectPlayer Effects;
        internal readonly ModelShop Models = new ModelShop();
        internal readonly PartLoads Loads;
        internal readonly Gaps Gaps;
        /// <summary>Null when reports are off.</summary>
        internal readonly WatchedHole Watched;
        /// <summary>Whether players have their team's colours.</summary>
        private readonly bool _teams;
        /// <summary>Null when this version of the game has no such thing.</summary>
        internal readonly NearFade Fade;
        /// <summary>Known from the first body on.</summary>
        internal AnimationSets Sets;
        /// <summary>What players held, by player and key. Null until it is asked for.</summary>
        private Dictionary<(int Player, string Key), List<EntityTrack>> _held;

        internal CastKit(HoleTimeline hole, EffectPlayer effects, PartLoads loads, Gaps gaps, WatchedHole watched)
        {
            Hole = hole;
            Effects = effects;
            _teams = hole.Info.Mode == HoleInfo.Teams;
            Loads = loads;
            Gaps = gaps;
            Watched = watched;
            Fade = NearFade.Find(gaps);
        }

        /// <summary>
        /// What was recorded of an item in a player's hand, each time they had it there. Null when nothing was: it is one that
        /// always looks the same.
        /// </summary>
        internal List<EntityTrack> Held(int player, string key)
        {
            if (_held == null)
            {
                _held = new Dictionary<(int, string), List<EntityTrack>>();
                foreach (EntityTrack thing in Hole.Entities)
                {
                    if (thing.Kind != EntityKind.Held)
                        continue;
                    if (!_held.TryGetValue((thing.Owner, thing.Key), out List<EntityTrack> times))
                        _held.Add((thing.Owner, thing.Key), times = new List<EntityTrack>());
                    if (times.Count < MostTimes)
                        times.Add(thing);
                }
            }
            return _held.TryGetValue((player, key), out List<EntityTrack> found) ? found : null;
        }

        /// <summary>The team whose colours a player has. A file can hold any number.</summary>
        internal Team TeamOf(PlayerRecord player) =>
            _teams && Enum.IsDefined(typeof(Team), player.Team) ? (Team)player.Team : Team.None;
    }
}
