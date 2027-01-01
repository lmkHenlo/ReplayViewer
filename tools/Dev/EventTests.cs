using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace ReplayViewer.Dev
{
    /// <summary>What happened in a hole: the list of it, going from one event to another, and the words.</summary>
    internal static partial class Tests
    {
        private const int Mossy = 1, Henlo = 2, Pip = 3;

        private static void EventTests()
        {
            Jumps();
            Stops();
            NearTheEnds();
            Groups();
            EventsOfBadFiles();
            Phrases();
            EveryIcon();
            Finishes();
            JumpLines();
            WhoOfAnEvent();
            NoTypedChat();
            EventsInTheReport();
            EventsInTheFile();
        }

        private static string Name(int id) => id == Mossy ? "Mossy" : id == Henlo ? "Henlo" : id == Pip ? "Pip" : null;

        /// <summary>"1:39.5" in ticks.</summary>
        private static int At(string clock)
        {
            string[] parts = clock.Split(':');
            return Ticks.From(int.Parse(parts[0]) * 60 + double.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        private static MatchEvent Event(string clock, EventKind kind, int actor = Mossy, int target = 0, InfoFeedIconType icon = 0) =>
            new MatchEvent { Time = At(clock), Kind = kind, Actor = actor, Target = target, Icon = (int)icon, Text = "" };

        /// <summary>A clock over 5 minutes that is at a time.</summary>
        private static Transport ClockAt(string time, bool reverse = false, bool playing = true, float speed = 1)
        {
            var clock = new Transport { Length = At("5:00"), Reverse = reverse, Playing = playing, Speed = speed };
            clock.Seek(At(time));
            return clock;
        }

        private static string When(EventPlace place) => place == null ? "none" : Ticks.Clock(place.First.Time);

        private static EventList Events(params MatchEvent[] events) => new EventList(events, At("5:00"));

        private static EventList Three() => Events(
            Event("1:01", EventKind.SelfElimination, Pip, 0, InfoFeedIconType.FellIntoWater), Event("1:44", EventKind.ItemHit, Mossy, Henlo), Event("2:05", EventKind.Knockout, Henlo, Pip));

        /// <summary>Whose view an event leads to.</summary>
        private static void WhoOfAnEvent()
        {
            foreach (EventKind kind in Enum.GetValues(typeof(EventKind)))
            {
                Check(EventView.WhoOf(Event("1:00", kind, Mossy, Henlo)) == Mossy, $"{kind}: who did it");
                Check(EventView.WhoOf(Event("1:00", kind, 0, Henlo)) == Henlo, $"{kind}: whom it happened to, when it isn't known who did it");
                Check(EventView.WhoOf(Event("1:00", kind, 0)) == 0 && EventView.WhoOf(Event("1:00", kind, -5, int.MinValue)) == 0, $"{kind}: nobody");
            }
            Check(EventView.WhoOf(Event("1:00", EventKind.Knockout, -1, Pip)) == Pip, "a number that only a made-up file has is nobody");
        }

        private static void Jumps()
        {
            EventList list = Three();
            string Next(string time, bool reverse = false) => When(list.Next(ClockAt(time, reverse)));
            string Previous(string time, bool reverse = false) => When(list.Previous(ClockAt(time, reverse)));
            Check(Next("1:02") == "1:44.0" && Next("1:39") == "2:05.0" && Next("2:00") == "none", "next, next again, and none after the last");
            Check(Next("1:38.9") == "1:44.0", "one is ahead until it is reached");
            Check(Previous("1:50") == "1:44.0" && Previous("1:39.5") == "1:01.0" && Previous("0:56") == "none", "previous, and previous again right after landing");
            Check(Next("1:02", true) == "1:01.0" && Next("1:05.5", true) == "1:44.0" && Next("1:48.5", true) == "2:05.0" && Next("2:09.5", true) == "none", "in reverse, next, and next again right after landing");
            Check(Previous("2:30", true) == "2:05.0" && Previous("2:10", true) == "1:44.0" && Previous("1:49", true) == "1:01.0" && Previous("1:06", true) == "none", "in reverse, previous, and previous again");
            Check(Next("1:46", true) == "1:44.0" && Previous("1:46", true) == "1:01.0" && Previous("1:42") == "1:44.0" && Next("1:42") == "2:05.0", "after turning round, one that is about to be seen is passed over by the key that goes its way");

            int Lands(string time, bool reverse) => list.Landing(Event(time, 0), ClockAt("0:00", reverse));
            Check(Lands("1:44", false) == At("1:39") && Lands("0:03", false) == 0 && Lands("4:59", false) == At("4:54"), "it is reached 5 seconds early, but not before the start");
            Check(Lands("1:44", true) == At("1:49") && Lands("0:03", true) == At("0:08") && Lands("4:59", true) == At("5:00"), "in reverse 5 seconds after it, but not after the end");
            Check(list.Landing(new MatchEvent { Time = int.MinValue }, ClockAt("0:00", true)) == 0 && list.Landing(new MatchEvent { Time = int.MaxValue }, ClockAt("0:00")) == At("5:00"), "and always in the hole");
            foreach (bool reverse in new[] { false, true })
                foreach (string time in new[] { "0:00", "5:00" })
                    Check(Events().Next(ClockAt(time, reverse)) == null && Events().Previous(ClockAt(time, reverse)) == null && Events().All.Count == 0, "a hole without events has none either way");
        }

        /// <summary>Where the clock lands when a key is pressed again and again, half a second apart, until nothing is left.</summary>
        private static string Walk(EventList list, string from, bool back, bool reverse = false, bool playing = true, float speed = 1)
        {
            Transport clock = ClockAt(from, reverse, playing, speed);
            var landed = new List<string>();
            while (landed.Count < 100 && (back ? list.Previous(clock) : list.Next(clock)) is EventPlace place)
            {
                clock.Seek(place.Landing);
                landed.Add($"{Ticks.Clock(place.Landing)}+{place.Others}");
                clock.Advance(.5);
            }
            return string.Join(" ", landed);
        }

        private static void Stops()
        {
            EventList list = Events(
                Event("0:20", EventKind.Knockout), Event("0:20", EventKind.Knockout), Event("0:20", EventKind.Domination), Event("0:20.1", EventKind.QuickChat), Event("0:20.2", EventKind.Popup),
                Event("0:30", EventKind.Knockout), Event("0:30.4", EventKind.Joined), Event("0:30.5", EventKind.Left), Event("0:31.9", EventKind.Popup), Event("0:40", EventKind.Finished));
            const string Forward = "0:15.0+2 0:25.0+1 0:25.5+0 0:35.0+0", Back = "0:45.0+0 0:35.5+1 0:35.0+0 0:25.0+2";
            string Turned(string places) => string.Join(" ", places.Split(' ').Reverse());
            Check(Walk(list, "0:00", false, playing: false) == Forward && Walk(list, "0:00", false, speed: .25f) == Forward, "one rocket that hits three is one place to go to, and chat and texts over heads are none: " + Walk(list, "0:00", false, playing: false));
            Check(Walk(list, "1:00", true, playing: false) == Turned(Forward), "paused, the same places backward, however near each other: " + Walk(list, "1:00", true, playing: false));
            Check(Walk(list, "1:00", true) == "0:35.0+0 0:25.5+0 0:15.0+2", "while it plays, but for one that has only just gone by: " + Walk(list, "1:00", true));
            Check(Walk(list, "1:00", true, true, false) == Back && Walk(list, "0:00", false, true, false) == Turned(Back), "in reverse they are counted from their end, with the last one first: " + Walk(list, "1:00", true, true, false) + " / " + Walk(list, "0:00", false, true, false));
            Check(When(list.Previous(ClockAt("0:36", true))) == "0:30.5" && list.Previous(ClockAt("0:36", true)).Others == 1, "so that one is said to come which does");

            EventList far = Events(Event("0:20", EventKind.Knockout), Event("0:40", EventKind.Knockout), Event("1:00", EventKind.Knockout), Event("1:20", EventKind.Knockout));
            foreach (float speed in new[] { .25f, 1, 4 })
            {
                Check(Walk(far, "2:00", true, speed: speed) == "1:15.0+0 0:55.0+0 0:35.0+0 0:15.0+0" && Walk(far, "0:00", false, speed: speed) == "0:15.0+0 0:35.0+0 0:55.0+0 1:15.0+0", $"at {speed}x every press goes on: " + Walk(far, "2:00", true, speed: speed));
                Check(Walk(far, "2:00", true, true, speed: speed) == "1:25.0+0 1:05.0+0 0:45.0+0 0:25.0+0" && Walk(far, "0:00", false, true, speed: speed) == "0:25.0+0 0:45.0+0 1:05.0+0 1:25.0+0", $"in reverse, too: " + Walk(far, "0:00", false, true, speed: speed));
            }

            EventList close = Events(Enumerable.Range(0, 100).Select(i => new MatchEvent { Time = 100_000 + i * 1000, Kind = EventKind.Knockout, Actor = 1 }).ToArray());
            string[] places = Walk(close, "0:00", false, playing: false).Split(' '), back = Walk(close, "5:00", true, true, false).Split(' ');
            Check(places.Length == 20 && places.All(place => place.EndsWith("+4")) && back.Length == 20 && back.All(place => place.EndsWith("+4")), "a row of them that never ends is many places, half a second apart: " + string.Join(" ", places));
        }

        private static void NearTheEnds()
        {
            EventList list = Events(
                Event("0:01", EventKind.Knockout), Event("0:04.9", EventKind.ItemHit), Event("0:05.3", EventKind.Left), Event("0:20", EventKind.Knockout),
                Event("4:40", EventKind.Knockout), Event("4:54.8", EventKind.Knockout), Event("4:56", EventKind.Knockout), Event("5:00", EventKind.Finished));
            Check(Walk(list, "0:00", false) == "0:15.0+0 4:35.0+0 4:49.8+0 4:51.0+0 4:55.0+0", "the first seconds are where you are at the start already, so next goes past them: " + Walk(list, "0:00", false));
            Check(Walk(list, "5:00", true, playing: false) == "4:55.0+0 4:51.0+0 4:49.8+0 4:35.0+0 0:15.0+0 0:00.0+2", "previous goes there, with all of them: " + Walk(list, "5:00", true, playing: false));
            Check(Walk(list, "5:00", true, true) == "4:45.0+0 0:25.0+0 0:10.3+1 0:06.0+0", "in reverse the last seconds are where you are at the end: " + Walk(list, "5:00", true, true));
            Check(Walk(list, "0:00", false, true, false) == "0:06.0+0 0:10.3+1 0:25.0+0 4:45.0+0 5:00.0+2", "and next goes there, with all of them, and no further: " + Walk(list, "0:00", false, true, false));
            Check(When(list.Next(ClockAt("4:50", true))) == "5:00.0", "the last of them is named");
            foreach (bool reverse in new[] { false, true })
                foreach (float speed in new[] { .25f, 1, 4 })
                    Check(new[] { true, false }.All(back => new[] { "0:00", "0:06", "4:50", "5:00" }.All(from => Walk(list, from, back, reverse, speed: speed).Split(' ') is var landed && landed.Length < 9 && landed.Distinct().Count() == landed.Length)), "it never goes to the same place forever");
            var late = new EventList(new[] { Event("0:20", EventKind.Knockout), Event("0:50", EventKind.Knockout) }, At("0:30"));
            Check(late.All.Count == 1 && late.Next(ClockAt("0:20")) == null, "what a file has after the end of the hole is left out");
            // A clock that runs backward would leave for the hole before as soon as it landed there.
            var early = new EventList(new[] { new MatchEvent { Time = -At("0:06"), Kind = EventKind.Joined, Actor = 1 }, new MatchEvent { Time = 0, Kind = EventKind.Joined, Actor = 1 } }, At("1:00"));
            Check(early.All.Count == 1 && early.All[0].Time == 0, "and what it has from before the beginning");
        }

        private static void Groups()
        {
            EventList three = Three();
            Check(three.Where(Henlo, EventGroup.All).Count() == 2 && three.Where(Mossy, EventGroup.All).Count() == 1, "a player's events include being hit");
            var one = new EventList(((EventKind[])Enum.GetValues(typeof(EventKind))).Select((kind, i) => new MatchEvent { Time = i, Kind = kind, Actor = 1 + i % 2 }).ToArray(), 100);
            string Of(EventGroup group, int player = 0) => string.Join(" ", one.Where(player, group).Select(e => e.Kind));
            Check(Of(EventGroup.Hits) == "ItemHit Deflection SelfDeflection", "hits: " + Of(EventGroup.Hits));
            Check(Of(EventGroup.Knockouts) == "Knockout SelfKnockout Elimination SelfElimination Domination Revenge", "knockouts: " + Of(EventGroup.Knockouts));
            Check(Of(EventGroup.Scores) == "Finished" && Of(EventGroup.Chat) == "QuickChat", "scores and chat");
            Check(one.Where(0, EventGroup.All).Count() == 14 && one.Where(-5, EventGroup.All).Count() == 14 && Of(EventGroup.Chat, 2) == "" && Of(EventGroup.Chat, 1) == "QuickChat", "all of everyone's, or one player's");
            // The list of events and the time line leave those texts out, so what is said must not count them.
            Check(Events().IsBare && Events(Event("0:10", EventKind.Popup), Event("0:20", EventKind.Popup)).IsBare, "a hole with nothing but texts over heads has no events to tell of");
            Check(!Events(Event("0:10", EventKind.Popup), Event("0:20", EventKind.QuickChat)).IsBare && !Three().IsBare, "one with chat has, like any other");
        }

        private static void EventsOfBadFiles()
        {
            var random = new System.Random(5);
            int Odd() => random.Next(4) switch { 0 => int.MinValue, 1 => int.MaxValue, 2 => random.Next(-5, 100), _ => random.Next() };
            string[] texts = { null, "", ";", ";;", "1;2;3;4;5", "NaN;Infinity;-Infinity", "1e99;1e99;1e99", "99999999999;x;{0}", "{0}{5}", "a\nb", "<size=900>" };
            MatchEvent[] events = Enumerable.Range(0, 20_000).Select(i => new MatchEvent
            {
                Time = i, Kind = (EventKind)random.Next(256), Actor = Odd(), Target = Odd(), Icon = Odd(), Number = Odd(), Text = texts[random.Next(texts.Length)],
            }).ToArray();
            var list = new EventList(events, int.MaxValue);
            Check(list.All.Count == events.Count(e => e.Kind >= EventKind.ItemHit && e.Kind <= EventKind.Left), "kinds that a newer version may have are left out");
            Check(list.All.All(e => !string.IsNullOrWhiteSpace(EventWords.For(e, Name)) && !string.IsNullOrWhiteSpace(EventWords.For(e, _ => null))), "all others have words, whatever else is in them");
            Check(events.All(e => EventWords.For(e, Name) != null), "and even those that are left out do no harm");
        }

        private static string Words(EventKind kind, InfoFeedIconType icon = 0, int target = Henlo) =>
            EventWords.For(new MatchEvent { Kind = kind, Actor = Mossy, Target = target, Icon = (int)icon }, Name);

        private static void Phrases()
        {
            void Says(string words, EventKind kind, InfoFeedIconType icon = 0) => Check(Words(kind, icon) == words, $"\"{words}\": {Words(kind, icon)}");
            Says("Mossy hit Henlo with a flash camera", EventKind.ItemHit, InfoFeedIconType.FlashCamera);
            Says("Mossy hit Henlo with a rocket", EventKind.ItemHit, InfoFeedIconType.Rocket);
            Says("Mossy knocked out Henlo with a golf club", EventKind.Knockout, InfoFeedIconType.SwingHit);
            Says("Mossy knocked out Henlo by running into them as a giant", EventKind.Knockout, InfoFeedIconType.JumboBurgerGiantCollision);
            Says("Mossy eliminated Henlo with a railgun", EventKind.Elimination, InfoFeedIconType.RailgunDirectHit);
            Says("Mossy eliminated Henlo", EventKind.Elimination, InfoFeedIconType.Elimination);
            Says("Mossy was hit by traffic", EventKind.SelfKnockout, InfoFeedIconType.TrafficVehicle);
            Says("Mossy was knocked out by a landmine", EventKind.SelfKnockout, InfoFeedIconType.Landmine);
            Says("Mossy was eliminated by a pendulum", EventKind.SelfElimination, InfoFeedIconType.PendulumHazard);
            Says("Mossy fell into the water", EventKind.SelfElimination, InfoFeedIconType.FellIntoWater);
            Says("Mossy ran out of time", EventKind.SelfElimination, InfoFeedIconType.TimedOut);
            Says("Mossy went out of bounds", EventKind.SelfElimination, InfoFeedIconType.OutOfBounds);
            Says("Mossy's shield threw Henlo's ball back", EventKind.Deflection, InfoFeedIconType.ElectromagnetShieldHitBallDeflection);
            Says("Mossy's ball hit Henlo's ball", EventKind.Deflection, InfoFeedIconType.BallCollisionBallDeflection);
            Says("Mossy deflected Henlo's ball with a landmine", EventKind.Deflection, InfoFeedIconType.LandmineBallDeflection);
            Says("Mossy deflected their own ball with a landmine", EventKind.SelfDeflection, InfoFeedIconType.LandmineBallDeflection);
            Says("Mossy froze their own ball", EventKind.SelfDeflection, InfoFeedIconType.FreezingBallDeflection);
            Says("Mossy is dominating Henlo", EventKind.Domination);
            Says("Mossy got revenge on Henlo", EventKind.Revenge);
            Says("Mossy joined", EventKind.Joined);
            Says("Mossy left", EventKind.Left);
            Check(EventWords.For(new MatchEvent { Kind = EventKind.QuickChat, Actor = Pip, Icon = (int)QuickChatMessageType.GoodGame }, Name) == "Pip: Good game!", "quick chat");
            Check(EventWords.For(new MatchEvent { Kind = EventKind.QuickChat, Actor = Pip, Icon = 99 }, Name) == "Pip used the quick chat", "also with what a newer version may have");
            Check(((QuickChatMessageType[])Enum.GetValues(typeof(QuickChatMessageType))).All(m => EventWords.For(new MatchEvent { Kind = EventKind.QuickChat, Actor = Pip, Icon = (int)m }, Name).StartsWith("Pip: ")), "every quick message has words");
            Check(EventWords.For(new MatchEvent { Kind = EventKind.Popup, Actor = Pip, Text = "Birdie +20" }, Name) == "Pip: Birdie +20", "a text over a head");

            Check(Words(EventKind.Knockout, InfoFeedIconType.Rocket, 0) == "Mossy knocked out someone with a rocket", "someone whom nobody knows");
            string noActor = EventWords.For(new MatchEvent { Kind = EventKind.Joined, Actor = 99 }, Name), noOwner = Words(EventKind.Deflection, InfoFeedIconType.PlayerPlacedWallCollisionBallDeflection, 99);
            Check(noActor == "Someone joined" && noOwner == "Someone's ball bounced off Mossy's wall", "also at the beginning: " + noActor + ", " + noOwner);
            Check(EventWords.For(new MatchEvent { Kind = EventKind.Left, Actor = 1 }, _ => "someone") == "someone left", "a name stays as it is");
            Check(EventWords.For(new MatchEvent { Kind = EventKind.ItemHit, Actor = 1, Target = 2, Icon = (int)InfoFeedIconType.Rocket }, id => id == 1 ? "{1}" : "<b>{0}") == "{1} hit <b>{0} with a rocket", "whatever is in it");
        }

        /// <summary>Each with each kind that the game has an icon for: nothing is only its number or its name in the code.</summary>
        private static void EveryIcon()
        {
            InfoFeedIconType[] icons = ((InfoFeedIconType[])Enum.GetValues(typeof(InfoFeedIconType))).Where(icon => icon != InfoFeedIconType.None).ToArray();
            Check(icons.Length == 75, "the game has 75 icons: " + icons.Length);
            EventKind[] kinds = { EventKind.ItemHit, EventKind.Knockout, EventKind.Elimination, EventKind.SelfKnockout, EventKind.SelfElimination, EventKind.Deflection, EventKind.SelfDeflection };
            foreach (EventKind kind in kinds)
            {
                string bare = Words(kind);
                string[] wrong = icons.Select(icon => (icon, words: Words(kind, icon)))
                    .Where(one => !Regex.IsMatch(one.words, "^(Mossy|Henlo)[a-zA-Z', ]+$") || Regex.IsMatch(one.words, "[a-z][A-Z]|  |icon") || one.icon != InfoFeedIconType.Elimination && one.words == bare)
                    .Select(one => one.icon + ": " + one.words).ToArray();
                Check(wrong.Length == 0, $"every icon has a phrase for {kind}: " + string.Join(" | ", wrong));
                bool both = kind == EventKind.ItemHit || kind == EventKind.Knockout || kind == EventKind.Elimination || kind == EventKind.Deflection;
                Check(icons.All(icon => Words(kind, icon).Contains("Mossy") && Words(kind, icon).Contains("Henlo") == both), "with who did it and to whom, " + kind);
            }
            // Every one with the words it has to have: done to somebody else, and to oneself.
            var knockouts = new (InfoFeedIconType Icon, string Other, string Self)[]
            {
                (InfoFeedIconType.Elimination, "Mossy knocked out Henlo", "Mossy was knocked out"),
                (InfoFeedIconType.SwingHit, "Mossy knocked out Henlo with a golf club", "Mossy was knocked out by a golf club"),
                (InfoFeedIconType.ProjectileHit, "Mossy knocked out Henlo with a shot", "Mossy was knocked out by a shot"),
                (InfoFeedIconType.FallKnockout, "Mossy knocked out Henlo by making them fall", "Mossy was knocked out by a fall"),
                (InfoFeedIconType.TimedOut, "Mossy knocked out Henlo as time ran out", "Mossy ran out of time"),
                (InfoFeedIconType.FellIntoWater, "Mossy knocked out Henlo in the water", "Mossy fell into the water"),
                (InfoFeedIconType.OutOfBounds, "Mossy knocked out Henlo out of bounds", "Mossy went out of bounds"),
                (InfoFeedIconType.ReturnedBallKnockout, "Mossy knocked out Henlo with a returning ball", "Mossy was knocked out by their own ball coming back"),
                (InfoFeedIconType.DuelingPistol, "Mossy knocked out Henlo with a dueling pistol", "Mossy was knocked out by a dueling pistol"),
                (InfoFeedIconType.Dive, "Mossy knocked out Henlo with a dive", "Mossy was knocked out by a dive"),
                (InfoFeedIconType.ElephantGun, "Mossy knocked out Henlo with an elephant gun", "Mossy was knocked out by an elephant gun"),
                (InfoFeedIconType.GolfCart, "Mossy knocked out Henlo with a golf cart", "Mossy was knocked out by a golf cart"),
                (InfoFeedIconType.Rocket, "Mossy knocked out Henlo with a rocket", "Mossy was knocked out by a rocket"),
                (InfoFeedIconType.RocketBackBlast, "Mossy knocked out Henlo with the back blast of a rocket launcher", "Mossy was knocked out by the back blast of a rocket launcher"),
                (InfoFeedIconType.Landmine, "Mossy knocked out Henlo with a landmine", "Mossy was knocked out by a landmine"),
                (InfoFeedIconType.ReflectedSwingProjectile, "Mossy knocked out Henlo with a reflected shot", "Mossy was knocked out by a reflected shot"),
                (InfoFeedIconType.ReflectedRocket, "Mossy knocked out Henlo with a reflected rocket", "Mossy was knocked out by a reflected rocket"),
                (InfoFeedIconType.DeflectedDuelingPistolShot, "Mossy knocked out Henlo with a deflected pistol shot", "Mossy was knocked out by a deflected pistol shot"),
                (InfoFeedIconType.DeflectedElephantGunShot, "Mossy knocked out Henlo with a deflected elephant gun shot", "Mossy was knocked out by a deflected elephant gun shot"),
                (InfoFeedIconType.FellIntoFog, "Mossy knocked out Henlo in the fog", "Mossy fell into the fog"),
                (InfoFeedIconType.OrbitalLaserCenter, "Mossy knocked out Henlo with an orbital laser", "Mossy was knocked out by an orbital laser"),
                (InfoFeedIconType.OrbitalLaserPeriphery, "Mossy knocked out Henlo with the edge of an orbital laser", "Mossy was knocked out by the edge of an orbital laser"),
                (InfoFeedIconType.FellIntoHole, "Mossy knocked out Henlo in the hole", "Mossy fell into the hole"),
                (InfoFeedIconType.RocketDriverSwing, "Mossy knocked out Henlo with a rocket driver", "Mossy was knocked out by a rocket driver"),
                (InfoFeedIconType.RocketDriverSwingPostHitSpin, "Mossy knocked out Henlo with the spin of a rocket driver", "Mossy was knocked out by the spin of a rocket driver"),
                (InfoFeedIconType.FreezeBomb, "Mossy knocked out Henlo with a freeze bomb", "Mossy was knocked out by a freeze bomb"),
                (InfoFeedIconType.RocketDriverSwingProjectile, "Mossy knocked out Henlo with a rocket driver shot", "Mossy was knocked out by a rocket driver shot"),
                (InfoFeedIconType.FlashCamera, "Mossy knocked out Henlo with a flash camera", "Mossy was knocked out by a flash camera"),
                (InfoFeedIconType.Airhorn, "Mossy knocked out Henlo with an airhorn", "Mossy was knocked out by an airhorn"),
                (InfoFeedIconType.ReflectedFreezeBomb, "Mossy knocked out Henlo with a reflected freeze bomb", "Mossy was knocked out by a reflected freeze bomb"),
                (InfoFeedIconType.ThunderstormDirectHit, "Mossy knocked out Henlo with a thunderstorm", "Mossy was knocked out by a thunderstorm"),
                (InfoFeedIconType.ThunderstormPeripheralHit, "Mossy knocked out Henlo with lightning striking nearby", "Mossy was knocked out by lightning striking nearby"),
                (InfoFeedIconType.RailgunDirectHit, "Mossy knocked out Henlo with a railgun", "Mossy was knocked out by a railgun"),
                (InfoFeedIconType.TrafficVehicle, "Mossy knocked out Henlo with traffic", "Mossy was hit by traffic"),
                (InfoFeedIconType.RailgunElectromagnetShieldHit, "Mossy knocked out Henlo with a railgun, through a shield", "Mossy was knocked out by a railgun, through a shield"),
                (InfoFeedIconType.JumboBurgerGiantSwing, "Mossy knocked out Henlo with a giant's swing", "Mossy was knocked out by a giant's swing"),
                (InfoFeedIconType.JumboBurgerGiantSwingProjectile, "Mossy knocked out Henlo with a giant's shot", "Mossy was knocked out by a giant's shot"),
                (InfoFeedIconType.JumboBurgerGiantCollision, "Mossy knocked out Henlo by running into them as a giant", "Mossy was knocked out by a giant running into them"),
                (InfoFeedIconType.OrbitalLaserElectromagnetShieldDirectHit, "Mossy knocked out Henlo with an orbital laser, through a shield", "Mossy was knocked out by an orbital laser, through a shield"),
                (InfoFeedIconType.ThunderstormElectromagnetShieldDirectHit, "Mossy knocked out Henlo with a thunderstorm, through a shield", "Mossy was knocked out by a thunderstorm, through a shield"),
                (InfoFeedIconType.ElectromagnetShieldExplosion, "Mossy knocked out Henlo with an exploding shield", "Mossy was knocked out by an exploding shield"),
                (InfoFeedIconType.OrbitalLaserJumboBurgerGiantDirectHit, "Mossy knocked out Henlo with an orbital laser, giant and all", "Mossy was knocked out by an orbital laser, giant and all"),
                (InfoFeedIconType.ThunderstormJumboBurgerGiantDirectHit, "Mossy knocked out Henlo with a thunderstorm, giant and all", "Mossy was knocked out by a thunderstorm, giant and all"),
                (InfoFeedIconType.RailgunJumboBurgerGiantDirectHit, "Mossy knocked out Henlo with a railgun, giant and all", "Mossy was knocked out by a railgun, giant and all"),
                (InfoFeedIconType.RailgunOverloadedExplosionHit, "Mossy knocked out Henlo with an overloaded railgun", "Mossy was knocked out by an overloaded railgun"),
                (InfoFeedIconType.Fireball, "Mossy knocked out Henlo with a fireball", "Mossy was knocked out by a fireball"),
                (InfoFeedIconType.ReflectedFireball, "Mossy knocked out Henlo with a reflected fireball", "Mossy was knocked out by a reflected fireball"),
                (InfoFeedIconType.Switcheroo, "Mossy knocked out Henlo with a switcheroo", "Mossy was knocked out by a switcheroo"),
                (InfoFeedIconType.ReflectedSwitcheroo, "Mossy knocked out Henlo with a reflected switcheroo", "Mossy was knocked out by a reflected switcheroo"),
                (InfoFeedIconType.Wall, "Mossy knocked out Henlo with a wall", "Mossy was knocked out by a wall"),
                (InfoFeedIconType.FellIntoLava, "Mossy knocked out Henlo in the lava", "Mossy fell into the lava"),
                (InfoFeedIconType.GolfCartExplosion, "Mossy knocked out Henlo with an exploding golf cart", "Mossy was knocked out by an exploding golf cart"),
                (InfoFeedIconType.PendulumHazard, "Mossy knocked out Henlo with a pendulum", "Mossy was knocked out by a pendulum"),
                (InfoFeedIconType.LavaHazard, "Mossy knocked out Henlo with lava", "Mossy was knocked out by lava"),
                (InfoFeedIconType.LavaSpitterHazardProjectile, "Mossy knocked out Henlo with a lava spitter", "Mossy was knocked out by a lava spitter"),
                (InfoFeedIconType.ReflectedLandmine, "Mossy knocked out Henlo with a reflected landmine", "Mossy was knocked out by a reflected landmine"),
            };
            var deflections = new (InfoFeedIconType Icon, string Other, string Self)[]
            {
                (InfoFeedIconType.DuelingPistolBallDeflection, "Mossy deflected Henlo's ball with a dueling pistol", "Mossy deflected their own ball with a dueling pistol"),
                (InfoFeedIconType.LandmineBallDeflection, "Mossy deflected Henlo's ball with a landmine", "Mossy deflected their own ball with a landmine"),
                (InfoFeedIconType.PlayerHitBallDeflection, "Mossy was in the way of Henlo's ball", "Mossy was in the way of their own ball"),
                (InfoFeedIconType.PlayerDiveBallDeflection, "Mossy dived into Henlo's ball", "Mossy dived into their own ball"),
                (InfoFeedIconType.ElectromagnetShieldHitBallDeflection, "Mossy's shield threw Henlo's ball back", "Mossy's shield threw their own ball back"),
                (InfoFeedIconType.GolfCartHitBallDeflection, "Mossy deflected Henlo's ball with a golf cart", "Mossy deflected their own ball with a golf cart"),
                (InfoFeedIconType.ElephantGunBallDeflection, "Mossy deflected Henlo's ball with an elephant gun", "Mossy deflected their own ball with an elephant gun"),
                (InfoFeedIconType.RocketLauncherBallDeflection, "Mossy deflected Henlo's ball with a rocket", "Mossy deflected their own ball with a rocket"),
                (InfoFeedIconType.RocketLauncherBackblastBallDeflection, "Mossy deflected Henlo's ball with the back blast of a rocket launcher", "Mossy deflected their own ball with the back blast of a rocket launcher"),
                (InfoFeedIconType.RailgunBallDeflection, "Mossy deflected Henlo's ball with a railgun", "Mossy deflected their own ball with a railgun"),
                (InfoFeedIconType.ThunderstormBallDeflection, "Mossy deflected Henlo's ball with a thunderstorm", "Mossy deflected their own ball with a thunderstorm"),
                (InfoFeedIconType.OrbitalLaserBallDeflection, "Mossy deflected Henlo's ball with an orbital laser", "Mossy deflected their own ball with an orbital laser"),
                (InfoFeedIconType.RocketDriverPirouetteBallDeflection, "Mossy deflected Henlo's ball with the spin of a rocket driver", "Mossy deflected their own ball with the spin of a rocket driver"),
                (InfoFeedIconType.FireballBallDeflection, "Mossy deflected Henlo's ball with a fireball", "Mossy deflected their own ball with a fireball"),
                (InfoFeedIconType.PlayerPlacedWallCollisionBallDeflection, "Henlo's ball bounced off Mossy's wall", "Mossy's ball bounced off their own wall"),
                (InfoFeedIconType.BallCollisionBallDeflection, "Mossy's ball hit Henlo's ball", "Mossy's ball hit another of their own"),
                (InfoFeedIconType.ItemCollisionBallDeflection, "Henlo's ball bounced off Mossy's item", "Mossy's ball bounced off their own item"),
                (InfoFeedIconType.FreezingBallDeflection, "Mossy froze Henlo's ball", "Mossy froze their own ball"),
                (InfoFeedIconType.GolfCartExplosionBallDeflection, "Mossy deflected Henlo's ball with an exploding golf cart", "Mossy deflected their own ball with an exploding golf cart"),
            };
            Check(knockouts.Concat(deflections).Select(row => row.Icon).OrderBy(icon => icon).SequenceEqual(icons.OrderBy(icon => icon)), "all of them are looked at, once");
            foreach ((var rows, EventKind other, EventKind self) in new[] { (knockouts, EventKind.Knockout, EventKind.SelfKnockout), (deflections, EventKind.Deflection, EventKind.SelfDeflection) })
                foreach ((InfoFeedIconType icon, string byOther, string bySelf) in rows)
                    Check(Words(other, icon) == byOther && Words(self, icon) == bySelf, $"{icon}: {Words(other, icon)} / {Words(self, icon)}");
            Check(knockouts.All(row => Words(EventKind.Elimination, row.Icon) == row.Other.Replace("knocked out", "eliminated") && Words(EventKind.ItemHit, row.Icon) == row.Other.Replace("knocked out", "hit") && Words(EventKind.SelfElimination, row.Icon) == row.Self.Replace("knocked out", "eliminated")), "the same for the other ways that it can end");
        }

        private static void Finishes()
        {
            string Says(StrokesUnderParType type, int place, string text) => EventWords.For(new MatchEvent { Kind = EventKind.Finished, Actor = Pip, Icon = (int)type, Number = place, Text = text }, Name);
            Check(Says(StrokesUnderParType.Birdie, 2, "1;;") == "Pip finished 2nd, birdie", "a finish: " + Says(StrokesUnderParType.Birdie, 2, "1;;"));
            Check(Says(StrokesUnderParType.HoleInOne, 1, "0;42.4;12.3") == "Pip finished 1st, hole in one, chipped in from 42 m, in 12.3 seconds", "with all there can be: " + Says(StrokesUnderParType.HoleInOne, 1, "0;42.4;12.3"));
            Check(Says(StrokesUnderParType.None, 11, "-2;;") == "Pip finished 11th, 2 over par" && Says(StrokesUnderParType.Par, 3, "0;;") == "Pip finished 3rd, par", "over par, and on it");
            Check(Says(StrokesUnderParType.None, 0, "") == "Pip finished" && Says((StrokesUnderParType)77, 4, "nothing;x;y") == "Pip finished 4th", "what can't be read is left out");
            Check(Says(StrokesUnderParType.None, 4, "0;NaN;Infinity") == "Pip finished 4th" && Says(StrokesUnderParType.None, 4, "0;-3;1e30") == "Pip finished 4th", "and so is what can't be");
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Check(FinishDetails.Of(-1, 35.26f, 12.34f) == "-1;35.3;12.3" && FinishDetails.Of(2, null, null) == "2;;" && FinishDetails.Of(0, float.NaN, float.PositiveInfinity) == "0;;", "it is saved the same everywhere: " + FinishDetails.Of(-1, 35.26f, 12.34f));
                FinishDetails.Read("-1;35.3;12.3", out int under, out float chip, out float seconds);
                Check(under == -1 && Near(chip, 35.3, 1e-4) && Near(seconds, 12.3, 1e-4) && Says(StrokesUnderParType.Eagle, 1, "2;;59.9").EndsWith("in 59.9 seconds"), "and read the same");
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        private static void JumpLines()
        {
            MatchEvent hit = Event("1:44", EventKind.ItemHit, Mossy, Henlo, InfoFeedIconType.Rocket);
            string Line(int others) => EventWords.Line(new EventPlace(hit, 0) { Others = others }, Name);
            Check(Line(0) == "1:44.0  Mossy hit Henlo with a rocket", "one line says when and what: " + Line(0));
            Check(Line(2) == "1:44.0  Mossy hit Henlo with a rocket, and 2 more", "and how many more there are at that moment");
        }

        private static MatchEvent Text(double at, int player, string text, bool isPenalty = false) =>
            new MatchEvent { Time = Ticks.From(at), Kind = EventKind.Popup, Actor = player, Text = text, Number = isPenalty ? 1 : 0 };

        /// <summary>What people type is nobody's business: nothing here may listen to it.</summary>
        private static void NoTypedChat()
        {
            string[] listens = GameAccess.Needs.Where(need => need.Type.Contains("Chat") && need.Member != null).Select(need => need.Member).ToArray();
            Check(listens.Contains("UserCode_RpcDisplayQuickChatMessage__QuickChatMessageType__PlayerInfo") && listens.All(member => member.Contains("Quick") || member == "CanDisplayMessageFrom"), "only the quick chat is listened to: " + string.Join(", ", listens));
        }

        private static void EventsInTheReport()
        {
            var stats = new HoleStats(1);
            var data = new SegmentData();
            data.Events.AddRange(new[] { Text(1, 1, "Birdie +20"), Text(2, 1, "Par"), Event("0:03", EventKind.Knockout, 1, 2), new MatchEvent { Kind = (EventKind)202 } });
            stats.Count(data);
            stats.Count(data);
            Check(stats.Samples().Contains("Events 8,") && stats.Samples().EndsWith(", events by kind: Knockout 2, Popup 4, 202 2"), "the report counts them by kind and holds no text: " + stats.Samples());
        }

        private static void EventsInTheFile()
        {
            var part = new SegmentData { End = 10_000 };
            part.Events.Add(Text(.5, 1, new string('x', SegmentCodec.MaxText - 1) + "🚀 and more"));
            string kept = Again(part).Events[0].Text;
            Check(kept == new string('x', SegmentCodec.MaxText - 1), "a text that is too long is cut, not in the middle of a sign: " + kept.Length);

            // A busy hole of 5 minutes with 16 players: a hit or knockout every 2 seconds with its text, chat and finishes.
            var random = new System.Random(7);
            int bytes = 0, events = 0;
            for (int second = 0; second < 300; second += 2)
            {
                var data = new SegmentData { Start = Ticks.From(second), End = Ticks.From(second + 2) };
                int Someone() => 1 + random.Next(16);
                void Add(EventKind kind, int icon, int number, string text) =>
                    data.Events.Add(new MatchEvent { Time = data.Start + data.Events.Count * 3000 + random.Next(3000), Kind = kind, Actor = Someone(), Target = Someone(), Icon = icon, Number = number, Text = text });
                Add(EventKind.Knockout, 2 + random.Next(58), 0, "");
                Add(EventKind.Popup, 0, 0, "Knockout +5");
                if (second % 6 == 0)
                    Add(EventKind.Deflection, 60 + random.Next(20), 0, "");
                if (second % 10 == 0)
                    Add(EventKind.QuickChat, random.Next(12), 0, "");
                if (second >= 260 && second % 4 == 0)
                    Add(EventKind.Finished, random.Next(7), second - 258, FinishDetails.Of(random.Next(4), 42, 35));
                events += data.Events.Count;
                int with = PackedLength(data);
                data.Events.Clear();
                bytes += with - PackedLength(data);
            }
            Check(events > 350 && bytes < 12_000, $"the {events} events of a busy hole take {bytes / 1000.0:F1} KB");
        }

        private static int PackedLength(SegmentData data)
        {
            var bytes = new ByteWriter();
            SegmentCodec.Pack(data, bytes);
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, true))
                deflate.Write(bytes.Buffer, 0, bytes.Length);
            return (int)packed.Length;
        }
    }
}
