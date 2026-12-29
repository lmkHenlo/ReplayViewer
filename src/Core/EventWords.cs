using System;
using System.Collections.Generic;
using System.Globalization;
using Icon = InfoFeedIconType;

namespace ReplayViewer
{
    /// <summary>
    /// Says in plain words what happened. The game shows most of it as a small picture between two names, so there are words
    /// here for each of the pictures, by the game's number of it. Whatever a file has in an event, it gives some words.
    /// </summary>
    internal static class EventWords
    {
        /// <summary>For someone whose name isn't known.</summary>
        private const string Nobody = "someone";

        /// <summary>How something happened: as what somebody did, and as what was done to them by nobody in particular.</summary>
        private readonly struct Way
        {
            /// <summary>Goes after "Mossy hit Henlo".</summary>
            internal readonly string With;
            /// <summary>Goes after "Henlo was knocked out". Empty when it says nothing.</summary>
            internal readonly string By;
            /// <summary>Goes after "Henlo", in place of being knocked out or eliminated. Null when there is nothing better to say.</summary>
            internal readonly string Alone;
            /// <summary>The same in a word or two, to stand by itself. Null when nobody knows it.</summary>
            internal readonly string Name;

            internal Way(string with, string by, string alone, string name)
            {
                With = with;
                By = by;
                Alone = alone;
                Name = name;
            }
        }

        /// <param name="name">What it is called by itself. Null for the thing without its article.</param>
        private static Way Thing(string thing, string name = null, string alone = null) =>
            new Way(" with " + thing, " by " + thing, alone, name ?? Capital(thing.Substring(thing.IndexOf(' ') + 1)));

        /// <summary>For how a round ends for someone with nobody else to blame. That others had a part in it is never said of these.</summary>
        private static Way End(string with, string alone, string name) => new Way(with, "", alone, name);

        private static string Capital(string words) => char.ToUpperInvariant(words[0]) + words.Substring(1);

        // As numbers, so that this can be read whatever becomes of the game's own list.
        private static readonly Dictionary<int, Way> _ways = new Dictionary<int, Way>
        {
            { (int)Icon.SwingHit, Thing("a golf club", "Swing") },
            // Whatever was hit by a club and flew into somebody: mostly a ball.
            { (int)Icon.ProjectileHit, Thing("a shot") },
            { (int)Icon.FallKnockout, new Way(" by making them fall", " by a fall", null, "Fall") },
            { (int)Icon.TimedOut, End(" as time ran out", "ran out of time", "Time") },
            { (int)Icon.FellIntoWater, End(" in the water", "fell into the water", "Water") },
            { (int)Icon.OutOfBounds, End(" out of bounds", "went out of bounds", "Out of bounds") },
            { (int)Icon.ReturnedBallKnockout, new Way(" with a returning ball", " by their own ball coming back", null, "Returning ball") },
            { (int)Icon.DuelingPistol, Thing("a dueling pistol") },
            { (int)Icon.Dive, Thing("a dive") },
            { (int)Icon.ElephantGun, Thing("an elephant gun") },
            { (int)Icon.GolfCart, Thing("a golf cart") },
            { (int)Icon.Rocket, Thing("a rocket") },
            { (int)Icon.RocketBackBlast, Thing("the back blast of a rocket launcher", "Back blast") },
            { (int)Icon.Landmine, Thing("a landmine") },
            { (int)Icon.ReflectedSwingProjectile, Thing("a reflected shot", "Shot") },
            { (int)Icon.ReflectedRocket, Thing("a reflected rocket", "Rocket") },
            { (int)Icon.DeflectedDuelingPistolShot, Thing("a deflected pistol shot", "Dueling pistol") },
            { (int)Icon.DeflectedElephantGunShot, Thing("a deflected elephant gun shot", "Elephant gun") },
            { (int)Icon.FellIntoFog, End(" in the fog", "fell into the fog", "Fog") },
            { (int)Icon.OrbitalLaserCenter, Thing("an orbital laser") },
            { (int)Icon.OrbitalLaserPeriphery, Thing("the edge of an orbital laser", "Orbital laser") },
            { (int)Icon.FellIntoHole, End(" in the hole", "fell into the hole", "Hole") },
            { (int)Icon.RocketDriverSwing, Thing("a rocket driver") },
            // The driver goes on turning whoever holds it.
            { (int)Icon.RocketDriverSwingPostHitSpin, Thing("the spin of a rocket driver", "Rocket driver") },
            { (int)Icon.FreezeBomb, Thing("a freeze bomb") },
            { (int)Icon.RocketDriverSwingProjectile, Thing("a rocket driver shot", "Rocket driver") },
            { (int)Icon.FlashCamera, Thing("a flash camera") },
            { (int)Icon.Airhorn, Thing("an airhorn") },
            { (int)Icon.ReflectedFreezeBomb, Thing("a reflected freeze bomb", "Freeze bomb") },
            { (int)Icon.ThunderstormDirectHit, Thing("a thunderstorm") },
            { (int)Icon.ThunderstormPeripheralHit, Thing("lightning striking nearby", "Lightning") },
            { (int)Icon.RailgunDirectHit, Thing("a railgun") },
            { (int)Icon.TrafficVehicle, Thing("traffic", alone: "was hit by traffic") },
            // The shield is that of whoever was hit, and so with being a giant: it turns what would eliminate them into a knockout.
            { (int)Icon.RailgunElectromagnetShieldHit, Thing("a railgun, through a shield", "Railgun") },
            { (int)Icon.JumboBurgerGiantSwing, Thing("a giant's swing", "Giant") },
            { (int)Icon.JumboBurgerGiantSwingProjectile, Thing("a giant's shot", "Giant") },
            { (int)Icon.JumboBurgerGiantCollision, new Way(" by running into them as a giant", " by a giant running into them", null, "Giant") },
            { (int)Icon.OrbitalLaserElectromagnetShieldDirectHit, Thing("an orbital laser, through a shield", "Orbital laser") },
            { (int)Icon.ThunderstormElectromagnetShieldDirectHit, Thing("a thunderstorm, through a shield", "Thunderstorm") },
            { (int)Icon.ElectromagnetShieldExplosion, Thing("an exploding shield", "Shield") },
            { (int)Icon.OrbitalLaserJumboBurgerGiantDirectHit, Thing("an orbital laser, giant and all", "Orbital laser") },
            { (int)Icon.ThunderstormJumboBurgerGiantDirectHit, Thing("a thunderstorm, giant and all", "Thunderstorm") },
            { (int)Icon.RailgunJumboBurgerGiantDirectHit, Thing("a railgun, giant and all", "Railgun") },
            { (int)Icon.RailgunOverloadedExplosionHit, Thing("an overloaded railgun", "Railgun") },
            { (int)Icon.Fireball, Thing("a fireball") },
            { (int)Icon.ReflectedFireball, Thing("a reflected fireball", "Fireball") },
            { (int)Icon.Switcheroo, Thing("a switcheroo") },
            { (int)Icon.ReflectedSwitcheroo, Thing("a reflected switcheroo", "Switcheroo") },
            { (int)Icon.Wall, Thing("a wall") },
            { (int)Icon.FellIntoLava, End(" in the lava", "fell into the lava", "Lava") },
            { (int)Icon.GolfCartExplosion, Thing("an exploding golf cart", "Golf cart") },
            { (int)Icon.PendulumHazard, Thing("a pendulum") },
            { (int)Icon.LavaHazard, Thing("lava") },
            { (int)Icon.LavaSpitterHazardProjectile, Thing("a lava spitter") },
            { (int)Icon.ReflectedLandmine, Thing("a reflected landmine", "Landmine") },
            // The rest are for balls that were knocked off their way.
            { (int)Icon.DuelingPistolBallDeflection, Thing("a dueling pistol") },
            { (int)Icon.LandmineBallDeflection, Thing("a landmine") },
            { (int)Icon.PlayerHitBallDeflection, Thing("a ball") },
            { (int)Icon.PlayerDiveBallDeflection, Thing("a dive") },
            { (int)Icon.ElectromagnetShieldHitBallDeflection, Thing("a shield") },
            { (int)Icon.GolfCartHitBallDeflection, Thing("a golf cart") },
            { (int)Icon.ElephantGunBallDeflection, Thing("an elephant gun") },
            { (int)Icon.RocketLauncherBallDeflection, Thing("a rocket") },
            { (int)Icon.RocketLauncherBackblastBallDeflection, Thing("the back blast of a rocket launcher", "Back blast") },
            { (int)Icon.RailgunBallDeflection, Thing("a railgun") },
            { (int)Icon.ThunderstormBallDeflection, Thing("a thunderstorm") },
            { (int)Icon.OrbitalLaserBallDeflection, Thing("an orbital laser") },
            { (int)Icon.RocketDriverPirouetteBallDeflection, Thing("the spin of a rocket driver", "Rocket driver") },
            { (int)Icon.FireballBallDeflection, Thing("a fireball") },
            { (int)Icon.PlayerPlacedWallCollisionBallDeflection, Thing("a wall") },
            { (int)Icon.BallCollisionBallDeflection, Thing("another ball") },
            { (int)Icon.ItemCollisionBallDeflection, Thing("an item") },
            { (int)Icon.FreezingBallDeflection, Thing("ice") },
            { (int)Icon.GolfCartExplosionBallDeflection, Thing("an exploding golf cart", "Golf cart") },
        };

        /// <summary>Where "deflected with" would be odd: for somebody else's ball, {1}, and for their own.</summary>
        private static readonly Dictionary<int, (string Other, string Own)> _deflections = new Dictionary<int, (string, string)>
        {
            { (int)Icon.PlayerHitBallDeflection, ("{0} was in the way of {1}'s ball", "{0} was in the way of their own ball") },
            { (int)Icon.PlayerDiveBallDeflection, ("{0} dived into {1}'s ball", "{0} dived into their own ball") },
            { (int)Icon.ElectromagnetShieldHitBallDeflection, ("{0}'s shield threw {1}'s ball back", "{0}'s shield threw their own ball back") },
            { (int)Icon.PlayerPlacedWallCollisionBallDeflection, ("{1}'s ball bounced off {0}'s wall", "{0}'s ball bounced off their own wall") },
            { (int)Icon.BallCollisionBallDeflection, ("{0}'s ball hit {1}'s ball", "{0}'s ball hit another of their own") },
            { (int)Icon.ItemCollisionBallDeflection, ("{1}'s ball bounced off {0}'s item", "{0}'s ball bounced off their own item") },
            { (int)Icon.FreezingBallDeflection, ("{0} froze {1}'s ball", "{0} froze their own ball") },
        };

        /// <summary>By the game's numbers of them.</summary>
        private static readonly string[] _chat =
        {
            "Hello!", "Wow!", "Watch this!", "Fore!", "Thanks!", "Oops!", "Lucky!", "Wait for me!", "Good game!", "Well played!", "That was fun!", "Rematch?",
        };
        private static readonly string[] _scores = { null, "par", "birdie", "eagle", "albatross", "condor", "hole in one" };

        /// <param name="name">Gives a player's name by their id in the hole, or null when nobody knows it.</param>
        internal static string For(MatchEvent e, Func<int, string> name)
        {
            string actor = NameOf(e.Actor, name), target = NameOf(e.Target, name);
            string pattern = Pattern(e), words = string.Format(CultureInfo.InvariantCulture, pattern, actor ?? Nobody, target ?? Nobody, e.Text);
            bool startsWithNobody = pattern.StartsWith("{0}", StringComparison.Ordinal) ? actor == null : pattern.StartsWith("{1}", StringComparison.Ordinal) && target == null;
            return startsWithNobody ? Capital(words) : words;
        }

        /// <summary>A player's round just ends, or they fall, and nobody and nothing hit them.</summary>
        internal static bool IsNobodysDoing(in MatchEvent e) =>
            (e.Kind == EventKind.SelfKnockout || e.Kind == EventKind.SelfElimination) && WayOf(e.Icon) is Way way && way.Alone != null && way.By.Length == 0;

        /// <summary>One line for going to a place: when its first event is, what it is, and how many more there are.</summary>
        internal static string Line(EventPlace place, Func<int, string> name) =>
            Ticks.Clock(place.First.Time) + "  " + For(place.First, name) + (place.Others > 0 ? ", and " + place.Others.ToString(CultureInfo.InvariantCulture) + " more" : "");

        /// <summary>
        /// The parts of an event in which somebody did something to somebody with something, for whoever shows them apart from
        /// each other. An event of another kind has only its sentence, and so has one that lacks a part.
        /// </summary>
        /// <param name="actor">Who did it, and to whom.</param>
        /// <param name="with">What with, in a word or two.</param>
        /// <param name="way">How it happened, as a sentence that names neither of them.</param>
        internal static bool Parts(in MatchEvent e, Func<int, string> name, out string actor, out string target, out string with, out string way)
        {
            actor = target = way = null;
            Way how = WayOf(e.Icon);
            with = how.Name;
            string did = e.Kind == EventKind.ItemHit ? "Hit" : e.Kind == EventKind.Knockout ? "Knocked out" : e.Kind == EventKind.Elimination ? "Eliminated" : null;
            if (did == null || with == null || e.Actor <= 0 || e.Target <= 0)
                return false;
            actor = NameOf(e.Actor, name) ?? Capital(Nobody);
            target = NameOf(e.Target, name) ?? Capital(Nobody);
            way = did + how.With;
            return true;
        }

        private static string NameOf(int id, Func<int, string> name)
        {
            string found = id > 0 ? name(id) : null;
            return string.IsNullOrWhiteSpace(found) ? null : found;
        }

        /// <summary>The sentence, with {0} for who did it, {1} for whom it happened to and {2} for the event's text.</summary>
        private static string Pattern(in MatchEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.ItemHit: return "{0} hit {1}" + WayOf(e.Icon).With;
                case EventKind.Knockout: return "{0} knocked out {1}" + WayOf(e.Icon).With;
                case EventKind.Elimination: return "{0} eliminated {1}" + WayOf(e.Icon).With;
                case EventKind.SelfKnockout: return "{0} " + (WayOf(e.Icon).Alone ?? "was knocked out" + WayOf(e.Icon).By);
                case EventKind.SelfElimination: return "{0} " + (WayOf(e.Icon).Alone ?? "was eliminated" + WayOf(e.Icon).By);
                case EventKind.Deflection: return _deflections.TryGetValue(e.Icon, out var way) ? way.Other : "{0} deflected {1}'s ball" + WayOf(e.Icon).With;
                case EventKind.SelfDeflection: return _deflections.TryGetValue(e.Icon, out way) ? way.Own : "{0} deflected their own ball" + WayOf(e.Icon).With;
                case EventKind.Domination: return "{0} is dominating {1}";
                case EventKind.Revenge: return "{0} got revenge on {1}";
                case EventKind.Finished: return "{0} finished" + Finish(e);
                case EventKind.QuickChat: return e.Icon >= 0 && e.Icon < _chat.Length ? "{0}: " + _chat[e.Icon] : "{0} used the quick chat";
                case EventKind.Popup: return "{0}: {2}";
                case EventKind.Joined: return "{0} joined";
                case EventKind.Left: return "{0} left";
                default: return "Something happened";
            }
        }

        /// <summary>One that only a newer version knows adds nothing.</summary>
        private static Way WayOf(int icon) => _ways.TryGetValue(icon, out Way way) ? way : new Way("", "", null, null);

        private static string Finish(in MatchEvent e)
        {
            FinishDetails.Read(e.Text, out int underPar, out float chipIn, out float speedrun);
            string words = e.Number > 0 ? " " + ResultWords.Place(e.Number) : "";
            if (e.Icon > 0 && e.Icon < _scores.Length)
                words += ", " + _scores[e.Icon];
            else if (underPar < 0 && underPar > -1000)
                words += Text($", {-underPar} over par");
            if (chipIn > 0)
                words += Text($", chipped in from {chipIn:F0} m");
            if (speedrun > 0)
                words += Text($", in {speedrun:F1} seconds");
            return words;
        }

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }

    /// <summary>What the viewer's panels call people and views.</summary>
    internal static class PanelWords
    {
        /// <summary>For a button that shows an event through somebody's eyes.</summary>
        internal static string WatchFrom(string name, bool isMe) => "Watch from " + (isMe ? "you" : Named(name, "them"));

        /// <summary>For the button of a player's own view.</summary>
        /// <param name="name">Null when nobody is followed.</param>
        internal static string ViewOf(string name, bool isMe) => name == null ? "Player's view" : isMe ? "Your view" : Named(name, "Player") + "'s view";

        /// <summary>For somebody whose name the replay doesn't have.</summary>
        internal static string Named(string name, string otherwise = "Someone") => string.IsNullOrWhiteSpace(name) ? otherwise : name;
    }
}
