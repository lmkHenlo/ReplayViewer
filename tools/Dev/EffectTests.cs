using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>Effects and particles, as far as they need no engine: what plays when, how old it is, and what is saved of it.</summary>
    internal static partial class Tests
    {
        private static void EffectTests()
        {
            Ages();
            LongLoops();
            Windows();
            WhoFits();
            CarriedSmoke();
            Runs();
            RunsOfOthers();
            RunsFromBadFiles();
            ManyStarts();
            Units();
            WhoIsThere();
            BurstsAndOnce();
            BurstBlocks();
            BurstsOfAHole();
            PartsOfEffects();
            TakenFromAPool();
            EffectsInTheReport();
        }

        private const float Never = float.MaxValue;

        private static bool Is(AgeStep step, bool restart, float emit, float fade) =>
            step.Restart == restart && Math.Abs(step.Emit - emit) < 1e-4f && Math.Abs(step.Fade - fade) < 1e-4f;

        private static void Ages()
        {
            Check(Is(AgePlan.For(1.00f, 1.02f, Never, false, 2), restart: false, emit: .02f, fade: 0), "playing on simulates only what passed");
            Check(Is(AgePlan.For(1.0f, 0.9f, Never, false, 2), restart: true, emit: .9f, fade: 0), "reverse starts over");
            Check(Is(AgePlan.For(1.9f, 2.1f, stoppedAt: 2, false, 5), restart: false, emit: .1f, fade: .1f), "an effect that stopped fades out");
            Check(Is(AgePlan.For(9.1f, 9.0f, Never, loops: true, 2), restart: true, emit: 3, fade: 0), "a loop starts from 6 s: one 2 s window before the one it is in");
            Check(Is(AgePlan.For(-1, 1.5f, Never, false, 2), true, 1.5f, 0), "one that shows nothing yet starts");
            Check(Is(AgePlan.For(1, 1, Never, false, 2), false, 0, 0), "at the same age there is nothing to do");
            Check(Is(AgePlan.For(1, 2, Never, false, 2), false, 1, 0) && Is(AgePlan.For(1, 2.01f, Never, false, 2), true, 2.01f, 0), "a jump of over a second starts over");
            Check(Is(AgePlan.For(2.5f, 2.6f, 2, false, 5), false, 0, .1f), "what has stopped emits nothing more");
        }

        private static void LongLoops()
        {
            Check(Is(AgePlan.For(-1, 1.5f, Never, true, 2), true, 1.5f, 0) && Is(AgePlan.For(-1, 3.9f, Never, true, 2), true, 3.9f, 0), "a loop in its first two windows starts at its start");
            Check(Is(AgePlan.For(-1, 4, Never, true, 2), true, 2, 0), "one whole window is always played");
            Check(Is(AgePlan.For(-1, 5.4f, Never, true, 1, delay: 1), true, 2.4f, 0), "one that waits first has to wait again when it starts over");
            // While it fades its start mustn't move on, or the pattern would change and in the end nothing would have been emitted.
            Check(Is(AgePlan.For(-1, 9, 7, true, 2), true, 3, 2) && Is(AgePlan.For(-1, 25, 7, true, 2), true, 3, 18), "one that stopped is counted back from when it did");
        }

        private static void Windows()
        {
            bool At(float duration, float life, float window) => Math.Abs(AgePlan.Window(duration, life) - window) < 1e-3f;
            Check(At(1, 1, 1) && At(1, .5f, 1) && At(1, 1.2f, 2) && At(.35f, .4f, .7f) && At(.35f, .3f, .35f), "a window is as many rounds as the longest particle lives");
            Check(At(999, 999, 10) && At(10000, 1.5f, 10) && At(1, 999, 10) && At(3, 30, 9), "but 10 s at most, in whole rounds if they are shorter");
            Check(At(0, 0, .1f) && At(float.NaN, float.NaN, .1f) && At(.03f, .01f, .12f) && AgePlan.Window(0, 3) >= 3, "and never nothing");
            float Shared(float life, params float[] rounds) => AgePlan.SharedWindow(rounds, life);
            Check(Shared(1, 1, .5f) == 1 && Shared(3, .5f, 1) == 3 && Shared(2, 2, 2) == 2 && Shared(999, 999, 999) == 10, "several share one that is whole rounds of each");
            Check(Shared(1, 1, .3f) == 3 && Shared(1, 999, 1) == 0 && Shared(1, 1, .7071f) == 0, "if there is one within 10 s");
        }

        private static void WhoFits()
        {
            Check(AgePlan.Affordable(new[] { 1f, 1, 1, 1, 1 }, limitMs: 3) == 3, "newest first when time is short");
            Check(AgePlan.Affordable(new[] { 5f, 1 }, 3) == 1, "the newest always plays");
            Check(AgePlan.Affordable(new float[0], 3) == 0 && AgePlan.Affordable(new[] { 1f, 1 }, 3) == 2, "all of them when there is time");
        }

        private static void CarriedSmoke()
        {
            const int cart = 1;
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => { d.Comes(cart, 0, EntityKind.Spawned); d.Comes(2, 0, EntityKind.Effect); }),
                Part(0, 6, d => { d.Is(cart, 1, 5); d.Rides(2, 1, cart, new Vector3(0, 1, 0)); d.Goes(cart, 2, EntityKind.Spawned); }),
            });
            Check(hole.CarrierTime(cart, Ticks.From(3)) == Ticks.From(2), "a cart that blew up at 0:02 still places its smoke at 0:03");
            Check(hole.PlaceOf(hole.Entity(2), Ticks.From(3), out Vector3 p, out _) && Same(p, new Vector3(5, 1, 0)), "which is where the cart was: " + p);
        }

        /// <summary>The steps of one particle system: when, how often it had started, and whether it emits (E), stopped (S) or was cleared (C).</summary>
        private static StepTrack Particles(params (double At, int Starts, char State)[] steps)
        {
            var track = new StepTrack { Kind = StepKind.Particles };
            foreach ((double at, int starts, char state) in steps)
                track.Add(Ticks.From(at), new StepSample { Kind = StepKind.Particles, Value = starts * 4 + (state == 'C' ? 2 : 0) + (state == 'E' ? 1 : 0) }, new MemoryBudget());
            return track;
        }

        private static StepTrack Shown(params (double At, bool On)[] steps)
        {
            var track = new StepTrack { Kind = StepKind.Shown };
            foreach ((double at, bool on) in steps)
                track.Add(Ticks.From(at), new StepSample { Kind = StepKind.Shown, Value = on ? 1 : 0 }, new MemoryBudget());
            return track;
        }

        private static ParticleFacts Plays(float duration, float life, bool loops = false, float delay = 0, bool draws = true) =>
            new ParticleFacts { Duration = duration, Life = life, Loops = loops, Delay = delay, Draws = draws, FedBy = -1 };

        private static string Text(ParticleRun[] runs)
        {
            string At(int time) => time == ParticleRun.Never ? "-" : FormattableString.Invariant($"{Ticks.ToSeconds(time):0.###}");
            return string.Join(" | ", runs.Select(run => $"{At(run.Start)} {At(run.Stop)} {At(run.End)}"));
        }

        private static void Runs()
        {
            string Of(StepTrack steps, ParticleFacts facts, params StepTrack[] shown) => Text(ParticleRun.Of(steps, facts, shown, null));
            void Same(string got, string wanted, string what) => Check(got == wanted, $"{what}: {got}");

            ParticleFacts once = Plays(1, .5f), loop = Plays(1, .5f, loops: true);
            Same(Of(null, once), "", "one that never played has no run");
            Same(Of(Particles((2, 1, 'E')), once), "2 - 3.5", "one that plays once is over when its last particle is");
            Same(Of(Particles((2, 1, 'E'), (3.01, 1, 'S')), once), "2 - 3.5", "that it emits no more at its end is no stop");
            Same(Of(Particles((2, 1, 'E'), (2.97, 1, 'C')), once), "2 - 3.5", "nor when it was seen a little late");
            Same(Of(Particles((2, 1, 'E'), (2.4, 1, 'S')), once), "2 2.4 2.9", "one that is stopped fades");
            Same(Of(Particles((2, 1, 'E'), (2.4, 1, 'C')), once), "2 2.4 2.4", "one that is cleared is gone");
            Same(Of(Particles((2, 1, 'E'), (2.4, 2, 'E')), once), "2 - 2.4 | 2.4 - 3.9", "a second start ends the first run");
            Same(Of(Particles((2, 1, 'E')), loop), "2 - -", "a loop goes on");
            Same(Of(Particles((2, 1, 'E'), (5, 1, 'S'), (7, 2, 'E')), loop), "2 5 5.5 | 7 - -", "until it is stopped");
            Same(Of(Particles((2, 1, 'E')), Plays(1, .5f, delay: .25f)), "2 - 3.75", "a delay comes on top");
            Same(Of(Particles((2, 1, 'E')), loop, Shown((4, false), (6, true))), "2 - 4", "what is switched off is cleared, and doesn't come back");
            Same(Of(Particles((2, 1, 'E'), (6, 2, 'E')), loop, null, Shown((1, true), (4, false), (6, true))), "2 - 4 | 6 - -", "unless it starts again");
            Same(Of(Particles((2, 1, 'E')), loop, Shown((1, false))), "", "and nothing plays on what is off");
            Check(ParticleRun.At(ParticleRun.Of(Particles((2, 1, 'E'), (5, 1, 'S'), (7, 2, 'E')), loop, null, null), Ticks.From(5.2)) == 0
                  && ParticleRun.At(ParticleRun.Of(Particles((2, 1, 'E'), (5, 1, 'S'), (7, 2, 'E')), loop, null, null), Ticks.From(6)) == -1
                  && ParticleRun.At(ParticleRun.Of(Particles((2, 1, 'E'), (5, 1, 'S'), (7, 2, 'E')), loop, null, null), Ticks.From(7)) == 1, "at a time there is one run or none");
            ParticleRun[] two = ParticleRun.Of(Particles((2, 1, 'E'), (5, 1, 'S'), (7, 2, 'E')), loop, null, null);
            Check(new[] { 0, 2, 4, 5, 5.2, 6, 7, 8 }.Select(at => ParticleRun.NextChange(two, Ticks.From(at))).SequenceEqual(
                new[] { 2, 5, 5, 5.5, 5.5, 7 }.Select(Ticks.From).Concat(new[] { ParticleRun.Never, ParticleRun.Never })), "and it is known when that changes next");
        }

        private static void RunsOfOthers()
        {
            string Below(double parent, double child, float delay)
            {
                ParticleRun[] above = ParticleRun.Of(Particles((parent, 1, 'E')), Plays(1, 1), null, null);
                return Text(ParticleRun.Of(Particles((child, 1, 'E')), Plays(1, .5f, delay: delay), null, above));
            }
            Check(Below(2, 2, .25f) == "2 - 3.75" && Below(2, 2.28, .25f) == "2 - 3.75", "whether or not one emits while it is delayed, it started with the one above: " + Below(2, 2.28, .25f));
            Check(Below(2, 2.5, .25f) == "2.5 - 4.25", "one that starts later started by itself: " + Below(2, 2.5, .25f));
            Check(Below(2, 1.5, .25f) == "1.5 - 3.25", "and so did one that started before");
        }

        private static void RunsFromBadFiles()
        {
            ParticleRun[] Of(StepTrack steps, ParticleFacts facts) => ParticleRun.Of(steps, facts, null, null);
            Check(Of(Particles((2, 1, 'S')), Plays(1, 1)).Length == 0 && Of(Particles((2, 1, 'S'), (3, 1, 'E')), Plays(1, 1)).Length == 0, "a stop without a start is nothing");
            Check(Text(Of(Particles((2, 5, 'E'), (3, 1, 'E')), Plays(9, 1))) == "2 - 3 | 3 - 13", "starts can be counted any way");
            Check(Text(Of(Particles((2, 1, 'E')), Plays(float.NaN, float.NaN))) == "2 - 2" && Text(Of(Particles((2, 1, 'E')), Plays(1e30f, 1e30f))) == "2 - -", "and times be anything");
            var many = new (double, int, char)[4000];
            for (int i = 0; i < many.Length; i++)
                many[i] = (i / 1000.0, i + 1, 'E');
            ParticleRun[] runs = Of(Particles(many), Plays(1, 1));
            Check(runs.Length == 4000 && ParticleRun.At(runs, Ticks.From(2)) == 2000, "thousands of starts are as many runs");
        }

        /// <summary>A small file can claim any number of starts, and that something was switched at each of them.</summary>
        private static void ManyStarts()
        {
            StepTrack Steps(StepKind kind, int count, Func<int, int> time, Func<int, int> value)
            {
                var track = new StepTrack { Kind = kind };
                var budget = new MemoryBudget();
                for (int i = 0; i < count; i++)
                    track.Add(time(i), new StepSample { Kind = kind, Value = value(i) }, budget);
                return track;
            }
            StepTrack Starts(int count, Func<int, int> time) => Steps(StepKind.Particles, count, time, i => (i + 1) * 4 + 1);
            ParticleFacts loop = Plays(1, 1, loops: true), brief = Plays(.001f, .001f), fed = Plays(.001f, .001f);
            fed.FedBy = 0;

            StepTrack starts = Starts(10_000, i => i * 40);
            var on = new[] { Steps(StepKind.Shown, 400_000, i => i, _ => 1) };
            Stopwatch watch = Stopwatch.StartNew();
            ParticleRun[] runs = ParticleRun.Of(starts, loop, on, null);
            double alone = watch.Elapsed.TotalMilliseconds;
            Check(runs.Length == 10_000 && alone < 300, $"many starts and many steps are gone through side by side: {runs.Length} runs in {alone:0} ms");
            ParticleNode below = Node(0, fed, null);
            below.Shown = on;
            runs = ParticleRun.Of(starts, brief, null, null);
            watch.Restart();
            ParticleUnit[] units = ParticleUnit.Of(new[] { Node(-1, brief, runs), below });
            alone = watch.Elapsed.TotalMilliseconds;
            Check(units.Length == 1 && alone < 300, $"also for what another's particles emit: {alone:0} ms");
            Check(ParticleRun.Of(Starts(50_000, i => i), loop, null, null).Length == ParticleRun.Most, "and more than any match has aren't told apart");

            // The same, worked out the slow way.
            var random = new System.Random(6);
            bool right = true;
            for (int round = 0; round < 50; round++)
            {
                int[] Times() => Enumerable.Range(0, 60).Select(_ => random.Next(1000)).Distinct().OrderBy(t => t).ToArray();
                int[] at = Times();
                StepTrack[] shown = Enumerable.Range(0, 2).Select(_ => Times()).Select(times => Steps(StepKind.Shown, times.Length, i => times[i], _ => random.Next(2))).ToArray();
                int Off(int time) => Enumerable.Range(time, 1100 - time).Where(t => shown.Any(track => track.Find(t) is var i && i >= 0 && track.Values[i].Value == 0)).DefaultIfEmpty(ParticleRun.Never).First();
                int[] kept = at.Where(time => Off(time) > time).ToArray();
                right &= ParticleRun.Of(Starts(at.Length, i => at[i]), loop, shown, null).Select(run => (run.Start, run.End)).SequenceEqual(
                    kept.Select((time, i) => (time, Math.Min(Off(time), i + 1 < kept.Length ? kept[i + 1] : ParticleRun.Never))));
            }
            Check(right, "each ends when any of what it is in goes off");
        }

        /// <summary>Particle systems as they hang in a thing, each with what is above it and when it played.</summary>
        private static ParticleNode Node(int above, ParticleFacts facts, ParticleRun[] runs, bool isOff = false, bool isApart = false) =>
            new ParticleNode { Above = above, Facts = facts, Runs = runs, IsOff = isOff, IsApart = isApart };

        private static ParticleRun[] Run(double start, double stop = -1, double end = -1) =>
            new[] { new ParticleRun(Ticks.From(start), stop < 0 ? ParticleRun.Never : Ticks.From(stop), end < 0 ? ParticleRun.Never : Ticks.From(end)) };

        private static void Units()
        {
            string Of(params ParticleNode[] nodes)
            {
                return string.Join(", ", ParticleUnit.Of(nodes).Select(unit => FormattableString.Invariant(
                    $"{unit.Top}{(unit.WithBelow ? "+" : "")}{(unit.Loops ? FormattableString.Invariant($" loops {unit.Window:0.##}") : "")}{(unit.Fed == null ? "" : " feeds " + string.Join("&", unit.Fed))}: {Text(unit.Runs)}")));
            }
            void Same(string got, string wanted, string what) => Check(got == wanted, $"{what}: {got}");
            ParticleFacts once = Plays(1, .5f), shorter = Plays(.25f, .1f), loop = Plays(1, 1, loops: true), hidden = Plays(1, 1, loops: true, draws: false);

            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, shorter, Run(2, end: 2.35)), Node(0, once, Run(2, end: 3.5))), "0+: 2 - 3.5", "all that start together are one");
            Same(Of(Node(-1, hidden, Run(2)), Node(0, once, Run(2, end: 3.5))), "0+: 2 - 3.5", "one that never shows doesn't count, but takes the others along");
            Same(Of(Node(-1, once, Run(2, 2.5, 3)), Node(0, shorter, Run(2, end: 2.35))), "0+: 2 2.5 3", "one that was over already was stopped with them");
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, shorter, null), Node(0, once, Run(2, end: 3.5))), "0: 2 - 3.5, 2: 2 - 3.5", "one that didn't start isn't started with them");
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, shorter, null, isOff: true)), "0+: 2 - 3.5", "unless it is off all along");
            Same(Of(Node(-1, hidden, Run(2)), Node(0, once, Run(2, end: 3.5)), Node(0, once, Run(4, end: 5.5))), "1: 2 - 3.5, 2: 4 - 5.5", "one that started another time is on its own");
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, once, Run(2, end: 3.5), isApart: true)), "0: 2 - 3.5, 1: 2 - 3.5", "and so is one that isn't told");
            Same(Of(Node(-1, loop, Run(2)), Node(0, Plays(.5f, .5f, true), Run(2))), "0+ loops 1: 2 - -", "loops that share a window are one");
            Same(Of(Node(-1, loop, Run(2)), Node(0, Plays(.3f, .5f, true, draws: true), Run(2)), Node(0, Plays(.7071f, .5f, true), Run(2))), "0 loops 1: 2 - -, 1 loops 0.6: 2 - -, 2 loops 0.71: 2 - -",
                "others have one each");
            Same(Of(Node(-1, loop, Run(2)), Node(0, once, Run(2, end: 3.5))), "0 loops 1: 2 - -, 1: 2 - 3.5", "a loop would start over what plays once");
            Same(Of(Node(-1, loop, Run(0))), "0 loops 1: -1 - -", "a loop that was there from the start has been for one window");
            Same(Of(Node(-1, once, null)), "", "what never plays is nothing");

            ParticleFacts feeds = Plays(1, .5f, draws: false), fed = Plays(.5f, .9f);
            fed.FedBy = 1;
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, feeds, Run(2, end: 3.5)), Node(1, fed, null)), "0+: 2 - 4.9", "what another's particles emit plays with that, and longer");
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, feeds, Run(4, end: 5.5)), Node(1, fed, null)), "0: 2 - 3.5, 1+: 4 - 6.9", "also when that is on its own");
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, feeds, Run(4, end: 5.5)), Node(1, fed, null), Node(1, once, Run(6, end: 7.5))), "0: 2 - 3.5, 1 feeds 2: 4 - 6.9, 3: 6 - 7.5",
                "and is aged along with it when something else hangs there");
            ParticleNode off = Node(1, fed, null);
            off.Shown = new[] { Shown((4.5, false)) };
            Same(Of(Node(-1, once, Run(2, end: 3.5)), Node(0, feeds, Run(2, end: 3.5)), off), "0+: 2 - 4.5", "until it is switched off");
        }

        private static void WhoIsThere()
        {
            // 0 to 2, 1 to 3, 5 to 9, 5 to 6, and one that lasts no time at all.
            var stays = new Stays(new[] { 0, 1, 5, 5, 7 }, new[] { 2, 3, 9, 6, 7 });
            string At(int time)
            {
                stays.Move(time);
                return string.Join(" ", stays.Now) + " / " + string.Join(" ", stays.Left.OrderBy(i => i));
            }
            Check(At(0) == "0 / " && At(1) == "0 1 / " && At(2) == "1 / 0" && At(4) == " / 1", "forward they come and go");
            Check(At(5) == "2 3 / " && At(8) == "2 / 3" && At(100) == " / 2", "in the order they came");
            Check(At(8) == "2 / " && At(5) == "2 3 / " && At(1) == "0 1 / 2 3" && At(-5) == " / 0 1", "in reverse as well");
            Check(At(100) == " / " && At(1) == "0 1 / " && At(5) == "2 3 / 0 1" && At(5) == "2 3 / ", "a jump lists only who is there at its end");

            var random = new System.Random(3);
            int[] from = Enumerable.Range(0, 500).Select(_ => random.Next(1000)).OrderBy(t => t).ToArray(), to = from.Select(t => t + random.Next(60)).ToArray();
            var many = new Stays(from, to);
            bool right = true;
            for (int i = 0; i < 2000; i++)
            {
                int time = random.Next(1100);
                if (i % 2 == 0)
                    time = (i / 2) % 1100;
                many.Move(time);
                right &= many.Now.SequenceEqual(Enumerable.Range(0, 500).Where(j => from[j] <= time && time < to[j]));
            }
            Check(right, "whatever way the time goes");
        }

        private static void BurstsAndOnce()
        {
            EffectTraits Of(bool other, bool trail, params ParticleFacts[] systems) => new EffectTraits(systems, other, trail, false);
            ParticleFacts once = Plays(1, .5f), loop = Plays(1, 1, loops: true), hidden = Plays(1, 1, loops: true, draws: false);
            Check(Of(false, false, once) is { IsOnce: true, IsBurst: true, Length: 1.5f }, "what plays once with nothing else on it is a burst");
            Check(Of(false, false, hidden, once) is { IsOnce: true, IsBurst: true, Length: 1.5f }, "a loop that never shows changes nothing");
            Check(Of(true, false, once) is { IsOnce: true, IsBurst: false }, "with a script that does something it is followed until it is over");
            Check(Of(false, true, once) is { IsOnce: false, IsBurst: false } && Of(false, false, once, loop) is { IsOnce: false, IsBurst: false }, "a trail or a loop is there until the game takes it back");
            Check(new EffectTraits(new[] { Plays(1, 5, draws: false) }, true, false, true) is { IsOnce: true, IsBurst: false, Length: 6 }, "a scorch mark is there as long as the particles that nobody sees");
            Check(new EffectTraits(new[] { hidden, once }, false, false, true) is { IsOnce: false }, "or until the game takes it back");
            ParticleFacts fed = Plays(.5f, .9f);
            fed.FedBy = 0;
            Check(Math.Abs(Of(false, false, Plays(1, .4f, delay: .5f), fed).Length - 3.3f) < 1e-4f, "what comes from particles starts as late as they end");
            Check(Of(false, false, Plays(1, .4f, loops: true, draws: false), fed) is { IsOnce: false }, "and goes on when they do, seen or not");
            Check(Of(false, false, Plays(1, 999)).Length == 30 && Of(false, false).Length == 0, "at most 30 s, and nothing at least");
            fed.FedBy = 1;
            Check(Of(false, false, Plays(1, 1), fed).Length <= 30, "one that feeds itself comes to an end");
        }

        private static BurstSample Burst(double at, string key, float x = 1, float size = 1) =>
            new BurstSample { Time = Ticks.From(at), Key = key, P = new Vector3(x, 2, 3), R = QuarterTurn, S = new Vector3(-size, size, size) };

        private static byte[] PackBursts(int start, int end, params BurstSample[] bursts)
        {
            var data = new SegmentData { Start = Ticks.From(start), End = Ticks.From(end) };
            data.Bursts.AddRange(bursts);
            var to = new ByteWriter();
            SegmentCodec.PackBursts(data, to);
            return to.Buffer.Take(to.Length).ToArray();
        }

        private static void BurstBlocks()
        {
            byte[] packed = PackBursts(2, 4, Burst(2.5, "CharacterFootprint"), Burst(2.4, "DirectionalPoofMesh", 7), Burst(3, "CharacterFootprint", -900, 1.25f), Burst(9, "CharacterFootprint"),
                Burst(3, "CharacterFootprint", float.NaN), Burst(3.5, "DirectionalPoofMesh", size: 99));
            var back = new List<BurstSample>();
            SegmentCodec.UnpackBursts(new ByteReader(packed), back);
            Check(back.Count == 4 && back[0].Key == "CharacterFootprint" && back[0].Time == Ticks.From(2.5) && back[1].Key == "DirectionalPoofMesh" && back[1].Time == Ticks.From(2.4),
                "bursts come back in the order they were saved, without those that are nowhere or too big: " + back.Count);
            Check(Same(back[2].P, new Vector3(-900, 2, 3)) && Rotation.Angle(back[2].R, QuarterTurn) < .02 && Same(back[2].S, new Vector3(-1.25f, 1.25f, 1.25f)), "at their place, turned, and mirrored as they were");
            Check(back[3].Time == Ticks.From(4), "a time outside of the block moves to its edge");

            bool Refused(byte[] bytes)
            {
                try
                {
                    var to = new List<BurstSample>();
                    SegmentCodec.UnpackBursts(new ByteReader(bytes), to);
                    // Damage that gives something sensible can't be told.
                    return to.TrueForAll(b => SegmentCodec.CanSave(b.P, b.R) && SegmentCodec.IsSize(b.S) && b.Key != null);
                }
                catch (ReplayFormatException)
                {
                    return true;
                }
            }
            Check(Enumerable.Range(0, packed.Length).All(length => Refused(packed.Take(length).ToArray())), "what is cut off is refused");
            Check(Enumerable.Range(0, 3000).All(i => Refused(Flip(packed, i))), "and what is damaged, or it makes sense");
        }

        private static void BurstsOfAHole()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => d.Bursts.Add(Burst(0, "A"))),
                Part(0, 2, d => { d.Bursts.Add(Burst(1.5, "B")); d.Bursts.Add(Burst(1.2, "A", 5)); }),
                Part(2, 4, d => d.Bursts.Add(Burst(3, "A"))),
            });
            Check(hole.Bursts.Count == 4 && hole.Bursts.Keys.SequenceEqual(new[] { "A", "B" }), "a hole has all of them");
            Check(hole.Bursts.All.Take(4).Select(b => b.Time).SequenceEqual(new[] { 0, 1.2, 1.5, 3 }.Select(Ticks.From)) && hole.Bursts.All[1].P.x == 5, "in order of time");

            HoleTimeline few = Build(new[] { Part(0, 2, d => d.Bursts.AddRange(Enumerable.Repeat(Burst(1, "A"), BurstTrack.Most + 10))) });
            Check(few.Bursts.Count == BurstTrack.Most && few.Bytes >= BurstTrack.Most * 40L, "no file can bring more than so many");

            // In a file they are in blocks of their own.
            byte[] file = FileOf(new[] { Part(0, 0, d => { d.Comes(1, 0); d.Bursts.Add(Burst(0, "A")); }), Part(0, 2, d => d.Bursts.Add(Burst(1.5, "B"))), Part(2, 4, d => d.Is(1, 3, 1)) });
            ReadBack(file, (reader, index) =>
            {
                Check(index.Chunks.Count(c => c.Type == ChunkType.Bursts) == 2, "a segment without any has no such block");
                HoleTimeline read = HoleTimeline.Load(reader, index);
                Check(read.Bursts.Count == 2 && read.LostBlocks == 0 && read.Length == Ticks.From(4), "they are read with the rest");
            });
            ReadBack(file, (reader, index) =>
            {
                int at = index.Chunks.FindIndex(c => c.Type == ChunkType.Bursts);
                ChunkRef lost = index.Chunks[at];
                lost.Offset += 3;
                index.Chunks[at] = lost;
                HoleTimeline read = HoleTimeline.Load(reader, index);
                Check(read.Bursts.Count == 1 && read.LostBlocks == 1 && read.Entity(1) != null, "a damaged one costs only what is in it, and is told of");
            });
        }

        private static byte[] FileOf(SegmentData[] parts)
        {
            var file = new System.IO.MemoryStream();
            // The pump takes the parts for its own, and empties them for other uses once they are saved.
            int end = parts[parts.Length - 1].End;
            using (var pump = new SegmentPump(() => file, new ReplayInfo()))
            {
                pump.StartHole(0, new HoleInfo(), parts[0], new ReplayInfo());
                foreach (SegmentData part in parts.Skip(1))
                    pump.Send(0, part);
                pump.EndHole(0, end, new ReplayInfo());
                pump.Finish(new ReplayInfo());
            }
            return file.ToArray();
        }

        private static void ReadBack(byte[] file, Action<ReplayReader, HoleIndex> look)
        {
            string path = Sample.TempPath("bursts");
            System.IO.File.WriteAllBytes(path, file);
            using ReplayReader reader = ReplayReader.Open(path);
            look(reader, reader.ReadIndex(out _)[0]);
        }

        private sealed class Pooled
        {
            internal bool IsGone;
        }

        private sealed class TakenPooled : TakenList<Pooled>
        {
            internal double Clock;
            internal override double Now => Clock;
            protected override bool IsGone(Pooled thing) => thing.IsGone;
        }

        private static void TakenFromAPool()
        {
            Pooled a = new Pooled(), b = new Pooled(), c = new Pooled();
            var taken = new TakenPooled();
            taken.Take(a, 5);
            taken.Clock = 2;
            taken.Take(b, 6);
            taken.Take(c, 7);
            Check(taken.All.Count == 3 && taken.Last == 3 && taken.Has(a, 1) && taken.Has(c, 3) && !taken.Has(a, 2), "what was taken is known by its number");
            taken.Return(a);
            taken.Return(a);
            Check(!taken.Has(a, 1) && taken.Has(b, 2) && taken.Has(c, 3) && taken.All.Count == 2 && taken.All.TrueForAll(one => one.Kind == (one.Thing == b ? 6 : 7)), "until it is put back");
            taken.Clock = 5;
            taken.Take(a, 5);
            Check(taken.All.TrueForAll(one => one.At == (one.Thing == a ? 5 : 2)), "and so is when it was");
            taken.Take(c, 7);
            Check(!taken.Has(a, 1) && taken.Has(a, 4) && !taken.Has(c, 3) && taken.Has(c, 5) && taken.All.Count == 3, "the same one taken again is another");
            taken.Take(null);
            taken.Return(null);
            b.IsGone = true;
            for (int i = 0; i < 3; i++)
                taken.Take(a, 5);
            Check(!taken.Has(b, 2) && taken.All.Count == 2, "one that was destroyed goes by itself");
            for (int i = 0; i < 1000; i++)
            {
                var one = new Pooled();
                taken.Take(one);
                one.IsGone = true;
            }
            Check(taken.All.Count < 100, "however many there are: " + taken.All.Count);
        }

        private static void EffectsInTheReport()
        {
            var stats = new HoleStats(1);
            stats.AddThings(0, 0);
            stats.AddEffects(0, 0);
            stats.CountEffects("SwingSlash", 0, 3);
            stats.CountEffects("CharacterFootprint", 1200, 1);
            stats.CountEffects("WallHit", 0, 0);
            Check(stats.Effects() == "Effects: 2 kinds, 1,200 bursts, 4 others. They cost 0.000 ms a frame on average and 0.00 ms at worst after the first, at 0:00. CharacterFootprint 1,201, SwingSlash 3.", stats.Effects());
            Check(NodePath.IsSmokeCopy("Stealth renderer") && NodePath.IsSmokeCopy("Outline renderer") && !NodePath.IsSmokeCopy("Bomb") && !NodePath.IsSmokeCopy(null), "what is drawn instead of a hidden item isn't a part of it");
            Check(NodePath.IsPooled("Dust (pooled)") && NodePath.IsPooled("Dust(Clone)") && !NodePath.IsPooled("Dust") && !NodePath.IsPooled(null), "effects from the pool are told by their name");
        }

        private static void PartsOfEffects()
        {
            // Earlier recordings have effects that hung on a thing as if they were parts of it.
            HoleTimeline hole = Build(new[]
            {
                Part(0, 6, d =>
                {
                    d.Comes(1, 0, EntityKind.Spawned);
                    d.Steps.Add(new StepSample { Id = 1, Time = 1, Kind = StepKind.Particles, Node = 77, Value = 5, Text = "" });
                    d.Steps.Add(new StepSample { Id = 1, Time = 1, Kind = StepKind.Drawn, Node = 77, Value = 0, Text = "" });
                    d.Steps.Add(new StepSample { Id = 1, Time = 1, Kind = StepKind.Drawn, Node = 78, Value = 0, Text = "" });
                    d.Nodes.Add(new NodeSample { Id = 1, Time = 1, Node = 77, R = Quaternion.identity, S = Vector3.one });
                }),
            });
            var shape = new[] { new RigPart { Node = 0, End = 1 } };
            var tracks = new RigTracks(hole.Entity(1), shape, RigTracks.PlacesOf(shape), null);
            Check(tracks.NotFound == 2 && tracks.NotFoundWithParticles == 1, "parts with particles that the model doesn't have are told apart from others");

            // What only shows through a scope plays in every match, and of others it is recorded as not drawn.
            int Units(bool isInScope)
            {
                HoleTimeline charge = Build(new[]
                {
                    Part(0, 6, d =>
                    {
                        d.Comes(1, 0, EntityKind.Effect);
                        d.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Particles, Node = 5, Value = 5, Text = "" });
                        d.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Drawn, Node = 5, Value = 0, Text = "" });
                    }),
                });
                var parts = new[] { new RigPart { Node = 0, End = 2, Up = -1 }, new RigPart { Node = 5, End = 2 } };
                var systems = new[] { new ParticleNode { At = 1, Above = -1, IsInScope = isInScope, Facts = new ParticleFacts { Draws = true, Loops = true, Duration = 1, Life = 1, FedBy = -1 } } };
                return new RigTracks(charge.Entity(1), parts, RigTracks.PlacesOf(parts), systems).Particles.Length;
            }
            Check(Units(false) == 0 && Units(true) == 1, $"particles that are never drawn cost nothing, but those that a scope shows are played: {Units(false)}, {Units(true)}");
        }
    }
}
