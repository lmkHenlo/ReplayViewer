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
            NearTheStart();
            Groups();
            EventsOfBadFiles();
            Phrases();
            EveryIcon();
            Finishes();
            JumpLines();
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

        private static string When(MatchEvent? e) => e == null ? "none" : Ticks.Clock(e.Value.Time);

        private static EventList Three() => new EventList(new[]
        {
            Event("1:01", EventKind.SelfElimination, Pip, 0, InfoFeedIconType.FellIntoWater), Event("1:44", EventKind.ItemHit, Mossy, Henlo), Event("2:05", EventKind.Knockout, Henlo, Pip),
        });

        private static void Jumps()
        {
            EventList list = Three();
            Check(When(list.Next(At("1:02"))) == "1:44.0" && When(list.Next(At("1:39"))) == "2:05.0" && list.Next(At("2:00")) == null, "next, next again, and none after the last");
            Check(When(list.Next(At("1:38.9"))) == "1:44.0", "one is ahead until it is reached");
            Check(When(list.Previous(At("1:50"))) == "1:44.0" && When(list.Previous(At("1:39.5"))) == "1:01.0" && list.Previous(At("0:56")) == null, "previous, and previous again right after landing");
            Check(EventList.JumpTime(Event("1:44", 0)) == At("1:39") && EventList.JumpTime(Event("0:03", 0)) == 0 && EventList.JumpTime(new MatchEvent { Time = int.MinValue }) == 0, "it is reached 5 seconds early, but not before the start");

            // In reverse the clock runs away from where it landed the other way.
            Check(When(list.Next(At("1:38.5"), true)) == "2:05.0" && When(list.Next(At("1:37.9"), true)) == "1:44.0", "in reverse, next again right after landing");
            Check(When(list.Previous(At("1:39"), true)) == "1:01.0" && When(list.Previous(At("1:39.1"), true)) == "1:44.0" && list.Previous(At("0:56"), true) == null, "in reverse, previous again right after landing");
            var none = new EventList(Array.Empty<MatchEvent>());
            Check(none.All.Count == 0 && none.Next(0) == null && none.Previous(int.MaxValue) == null && none.Next(int.MaxValue, true) == null, "a hole without events has none either way");
        }

        /// <summary>Where the clock lands when it goes on from one event to the next, or back, until there are none.</summary>
        private static string Walk(EventList list, int from, bool back, bool reverse = false)
        {
            var landed = new List<string>();
            for (int time = from; landed.Count < 100;)
            {
                MatchEvent? e = back ? list.Previous(time, reverse) : list.Next(time, reverse);
                if (e == null)
                    break;
                time = EventList.JumpTime(e.Value);
                landed.Add($"{Ticks.Clock(time)}+{list.Others(e.Value)}");
                // It plays on a little before the key is pressed again.
                time += reverse ? -100 : 100;
            }
            return string.Join(" ", landed);
        }

        private static void Stops()
        {
            var list = new EventList(new[]
            {
                Event("0:20", EventKind.Knockout), Event("0:20", EventKind.Knockout), Event("0:20", EventKind.Domination), Event("0:20.1", EventKind.QuickChat), Event("0:20.2", EventKind.Popup),
                Event("0:30", EventKind.Knockout), Event("0:30.4", EventKind.Joined), Event("0:30.5", EventKind.Left), Event("0:31.9", EventKind.Popup), Event("0:32", EventKind.Finished),
            });
            Check(Walk(list, 0, false) == "0:15.0+2 0:25.0+1 0:25.5+0 0:27.0+0", "one rocket that hits three is one place to go to, and chat and texts over heads are none: " + Walk(list, 0, false));
            Check(Walk(list, At("1:00"), true) == "0:27.0+0 0:25.5+0 0:15.0+2", "the same places backward, but for one that has only just gone by: " + Walk(list, At("1:00"), true));
            Check(Walk(list, At("1:00"), true, true) == "0:27.0+0 0:25.5+0 0:25.0+1 0:15.0+2", "and in reverse, in one direction: " + Walk(list, At("1:00"), true, true));
            Check(Walk(list, 0, false, true) == "0:15.0+2 0:25.0+1 0:27.0+0", "and in the other: " + Walk(list, 0, false, true));
            var close = new EventList(Enumerable.Range(0, 100).Select(i => new MatchEvent { Time = 100_000 + i * 1000, Kind = EventKind.Knockout, Actor = 1 }).ToArray());
            string[] places = Walk(close, 0, false).Split(' ');
            Check(places.Length == 20 && places.All(place => place.EndsWith("+4")), "a row of them that never ends is many places, half a second apart: " + string.Join(" ", places));
        }

        private static void NearTheStart()
        {
            var list = new EventList(new[] { Event("0:01", EventKind.Knockout), Event("0:04.9", EventKind.ItemHit), Event("0:05.3", EventKind.Left), Event("0:06", EventKind.Knockout), Event("0:09", EventKind.Knockout) });
            Check(Walk(list, 0, false) == "0:01.0+0 0:04.0+0", "the first seconds are where you are at the start already, so next goes past them: " + Walk(list, 0, false));
            Check(Walk(list, At("0:20"), true) == "0:04.0+0 0:01.0+0 0:00.0+2" && Walk(list, At("0:02"), true) == "0:00.0+2" && Walk(list, At("0:00.9"), true) == "", "previous goes there, with all of them: " + Walk(list, At("0:20"), true) + ", " + Walk(list, At("0:02"), true));
            Check(Walk(list, At("0:20"), true, true) == "0:04.0+0 0:01.0+0 0:00.0+2", "in reverse too: " + Walk(list, At("0:20"), true, true));
        }

        private static void Groups()
        {
            EventList three = Three();
            Check(three.Where(Henlo, EventGroup.All).Count() == 2 && three.Where(Mossy, EventGroup.All).Count() == 1, "a player's events include being hit");
            var one = new EventList(((EventKind[])Enum.GetValues(typeof(EventKind))).Select((kind, i) => new MatchEvent { Time = i, Kind = kind, Actor = 1 + i % 2 }).ToArray());
            string Of(EventGroup group, int player = 0) => string.Join(" ", one.Where(player, group).Select(e => e.Kind));
            Check(Of(EventGroup.Hits) == "ItemHit Deflection SelfDeflection", "hits: " + Of(EventGroup.Hits));
            Check(Of(EventGroup.Knockouts) == "Knockout SelfKnockout Elimination SelfElimination Domination Revenge", "knockouts: " + Of(EventGroup.Knockouts));
            Check(Of(EventGroup.Scores) == "Finished" && Of(EventGroup.Chat) == "QuickChat", "scores and chat");
            Check(one.Where(0, EventGroup.All).Count() == 14 && one.Where(-5, EventGroup.All).Count() == 14 && Of(EventGroup.Chat, 2) == "" && Of(EventGroup.Chat, 1) == "QuickChat", "all of everyone's, or one player's");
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
            var list = new EventList(events);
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
            Says("Mossy knocked out Henlo as a giant", EventKind.Knockout, InfoFeedIconType.JumboBurgerGiantCollision);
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
            // As good as no two of them say the same, so none has been given another's words.
            string[] twice = icons.Where(icon => (int)icon < (int)InfoFeedIconType.DuelingPistolBallDeflection || icon == InfoFeedIconType.ReflectedLandmine)
                .GroupBy(icon => Words(EventKind.Knockout, icon)).Where(same => same.Count() > 1).Select(same => string.Join(" = ", same)).ToArray();
            Check(twice.Length == 0, "each its own: " + string.Join(", ", twice));
            twice = icons.Where(icon => (int)icon >= (int)InfoFeedIconType.DuelingPistolBallDeflection && icon != InfoFeedIconType.ReflectedLandmine)
                .GroupBy(icon => Words(EventKind.Deflection, icon)).Where(same => same.Count() > 1).Select(same => string.Join(" = ", same)).ToArray();
            Check(twice.Length == 0, "for balls too: " + string.Join(", ", twice));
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
            Check(EventWords.Line(hit, 0, Name) == "1:44.0  Mossy hit Henlo with a rocket", "one line says when and what: " + EventWords.Line(hit, 0, Name));
            Check(EventWords.Line(hit, 2, Name) == "1:44.0  Mossy hit Henlo with a rocket, and 2 more", "and how many more there are at that moment");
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
