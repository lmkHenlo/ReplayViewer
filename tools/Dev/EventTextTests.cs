using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer.Dev
{
    /// <summary>The texts that pop up over heads: which are there at a moment, and how each looks by then.</summary>
    internal static partial class Tests
    {
        private static void EventTextsTests()
        {
            PopupLooks();
            TextsOverHeads();
        }

        private static readonly PopupStyle Popping = new PopupStyle
        {
            FadeStart = 30, FadeEnd = 34, MinScale = .6666667f, MinSizeDistance = 34, MaxSizeDistance = 5, Pop = 1.6f, PopSeconds = .2f, Seconds = 1.75f, FadeSeconds = .25f, Rise = .75f, RiseSeconds = 1.75f,
        };

        private static void PopupLooks()
        {
            PopupState At(float age, float distance = 5) => PopupState.At(Popping, age, distance);
            float Rise(float age) => PopupState.Rise(Popping, age);
            Check(Rise(0) == 0 && Near(Rise(.875f), .375, 1e-5) && Near(Rise(1.75f), .75, 1e-5) && Near(Rise(1.9f), .75 * 1.9 / 1.75, 1e-5), "it rises as long as it is there");
            Check(Near(At(0).Scale, 1.6, 1e-5) && Near(At(.1f).Scale, 1.6 - .6 * .25, 1e-5) && At(.2f).Scale == 1 && At(1).Scale == 1, "it pops up at first");
            Check(Near(At(1, 34).Scale, .66667, 1e-4) && Near(At(1, 19.5f).Scale, .83333, 1e-4) && At(1, 2).Scale == 1 && Near(At(1, 90).Scale, .66667, 1e-4), "and is smaller further away");
            Check(At(1).Alpha == 1 && At(1.75f).Alpha == 1 && Near(At(1.875f).Alpha, .25, 1e-4) && At(2).Alpha == 0 && At(-1).Alpha == 0, "it fades at its end, and isn't there before it came");
            Check(Near(At(1, 32).Alpha, .5, 1e-4) && At(1, 34).Alpha == 0 && At(1, 100).Alpha == 0 && At(1, 30).Alpha == 1, "and far away");
            PopupState odd = PopupState.At(default, 1, 5);
            Check(odd.Alpha == 0 && !float.IsNaN(PopupState.Rise(default, 1)) && !float.IsNaN(odd.Scale), "a style with nothing in it shows nothing");
        }

        private static void TextsOverHeads()
        {
            HoleTimeline hole = HoleTimeline.Build(new HoleInfo(), Recorded(
                Part(0, 0, d =>
                {
                    d.Comes(1, 0, EntityKind.Player);
                    d.Is(1, 0, 0);
                    d.Looks(1, 0, Look.Visible);
                    d.Comes(2, 0, EntityKind.Player);
                    d.Is(2, 0, 5);
                    d.Looks(2, 0, Look.Visible);
                }),
                Part(0, 20, d =>
                {
                    d.Looks(1, 5.5, 0);
                    d.Looks(1, 6, Look.Visible);
                    d.Goes(2, 11, EntityKind.Player);
                    d.Comes(2, 11.5, EntityKind.Player);
                    d.Events.AddRange(new[]
                    {
                        Text(1, 1, "Birdie +20"), Text(1.7, 1, "Chip-in +10"), Text(2, 2, "+1 Penalty", true), new MatchEvent { Time = 20_500, Kind = EventKind.Knockout, Actor = 1, Target = 2 },
                        Text(5, 1, "Hidden"), Text(10.5, 2, "Left"), Text(12, 0, "Nobody's"), Text(12, 77, "Nobody's"), Text(12, 1, ""), Text(15, 1, "Later"),
                    });
                })));
            Check(OverheadTexts.Any(hole) && !OverheadTexts.Any(HoleTimeline.Build(new HoleInfo(), new[] { new SegmentData() })), "whether a hole has any");
            var texts = new OverheadTexts(hole, Ticks.From(2), Ticks.From(1));
            var now = new List<OverheadText>();
            string Shown(double at)
            {
                texts.At(Ticks.From(at), now);
                return string.Join(", ", now.Select(one => FormattableString.Invariant($"{one.Player.Id} {one.Text} {one.Age:F1}{(one.IsPenalty ? "!" : "")}")));
            }
            Check(Shown(.99) == "" && Shown(1) == "1 Birdie +20 0.0" && Shown(1.5) == "1 Birdie +20 0.5", "one from when it popped up: " + Shown(1));
            Check(Shown(2.2) == "1 Birdie +20 1.2, 1 Chip-in +10 0.5, 2 +1 Penalty 0.2!", "over each of them, with its age: " + Shown(2.2));
            Check(Shown(3) == "1 Chip-in +10 1.3" && Shown(3.7) == "", "each for as long as its kind stays: " + Shown(3));
            Check(Shown(5.4) == "1 Hidden 0.4" && Shown(5.5) == "" && Shown(6.2) == "", "who is hidden loses theirs, and it doesn't come back");
            Check(Shown(10.9) == "2 Left 0.4" && Shown(11) == "" && Shown(11.6) == "", "and so does who leaves");
            Check(Shown(12.1) == "", "what is over nobody, and no text, isn't shown");
            Check(Shown(16) == "1 Later 1.0" && Shown(2.2).StartsWith("1 Birdie") && Shown(16) == "1 Later 1.0", "whatever was asked for before");

            var data = new SegmentData { End = 100_000 };
            var first = new SegmentData();
            first.Comes(1, 0, EntityKind.Player);
            for (int i = 0; i < 50_000; i++)
                data.Events.Add(new MatchEvent { Time = 50_000, Kind = EventKind.Popup, Actor = 1, Text = "x" });
            texts = new OverheadTexts(HoleTimeline.Build(new HoleInfo(), new[] { first, data }), 20_000, 20_000);
            texts.At(50_000, now);
            Check(now.Count == OverheadTexts.Most, "no file fills the screen with them: " + now.Count);
        }
    }
}
