using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>Playing a replay's sounds: from a copy in memory to the 10 ms that go to the speakers. All of it is made up, as the game's sounds are nowhere but in the game.</summary>
    internal static partial class Tests
    {
        private static void SoundPlayTests()
        {
            Clips();
            ClipsAtNormalSpeed();
            ClipsAtOtherSpeeds();
            ClipsWithAClockThatDrifts();
            StretchingIsCheap();
            WhatIsPlayed();
            HowSoundsEnd();
            WhereSoundsAreHeard();
        }

        /// <summary>Sounds that can be told from each other, on both sides alike.</summary>
        private static class Noise
        {
            internal static SoundClip Clip(float[] mono) => new SoundClip(mono, (float[])mono.Clone());

            internal static float[] Hit() => Sound(.55, t => .4 * (Math.Exp(-t / .03) * Math.Cos(2 * Math.PI * 1850 * t) + .7 * Math.Exp(-t / .05) * Math.Cos(2 * Math.PI * 920 * t)));

            internal static float[] Tone(double seconds = 3, double hz = 440) => Sound(seconds, t => .5 * Math.Sin(2 * Math.PI * hz * t));

            internal static float[] Step()
            {
                var noise = new Random(1);
                return Sound(.12, t => (noise.NextDouble() - .5) * Math.Exp(-t / .025));
            }

            internal static float[] Boom()
            {
                var noise = new Random(2);
                double held = 0;
                return Sound(2, t => (held += .2 * (noise.NextDouble() - .5 - held)) * Math.Exp(-t / .5));
            }

            internal static float[] Engine() => Sound(3, t => Enumerable.Range(1, 20).Sum(k => .1 * Math.Sin(2 * Math.PI * 55 * k * t + k * k) / k));

            internal static float[] Sound(double seconds, Func<double, double> at) =>
                Enumerable.Range(0, (int)(seconds * SoundClip.Rate)).Select(i => (float)at(i / (double)SoundClip.Rate)).ToArray();
        }

        /// <summary>
        /// Copies placed in time, played from a slice before the first to the end of the last, or the other way around. The
        /// clock is a slice early, so what comes out begins 10 ms after the time it is for.
        /// </summary>
        private static float[] Stretched((SoundClip Clip, int Start)[] sounds, double speed, int way)
        {
            int length = sounds.Max(one => one.Start + one.Clip.Length - SoundClip.Lead);
            var voices = new Stretcher[sounds.Length];
            float[] left = new float[Stretcher.Hop], right = new float[Stretcher.Hop];
            var all = new List<float>();
            double clock = way > 0 ? -speed * Stretcher.Hop : length + speed * Stretcher.Hop, rest = 2 * Stretcher.Hop * speed;
            while (way > 0 ? clock <= length + rest : clock >= -rest)
            {
                clock += way * speed * Stretcher.Hop;
                Array.Clear(left, 0, left.Length);
                Array.Clear(right, 0, right.Length);
                for (int i = 0; i < sounds.Length; i++)
                {
                    double at = clock - sounds[i].Start + SoundClip.Lead, margin = 2 * Stretcher.Slice * Math.Max(1, speed);
                    if (at <= -margin || at >= sounds[i].Clip.Length + margin)
                        continue;
                    if (voices[i] == null)
                        (voices[i] = new Stretcher()).Begin(sounds[i].Clip, true);
                    voices[i].Add(left, right, at, way, speed);
                }
                all.AddRange(left);
            }
            return all.ToArray();
        }

        private static double Pitch(float[] sound, int from, int count)
        {
            // Rising crossings of zero, with the place between two samples.
            double first = -1, last = 0;
            int crossings = 0;
            for (int i = from + 1; i < from + count; i++)
                if (sound[i - 1] < 0 && sound[i] >= 0)
                {
                    last = i - sound[i] / (sound[i] - sound[i - 1]);
                    if (first < 0)
                        first = last;
                    else
                        crossings++;
                }
            return crossings * SoundClip.Rate / (last - first);
        }

        /// <summary>Near a place: where the energy jumps the most, and by how many dB, from the 5 ms before to the 3 ms after.</summary>
        private static (double Time, double Jump) Sharpest(float[] sound, int near)
        {
            double best = 0;
            int at = near;
            for (int i = Math.Max(240, near - 960); i < Math.Min(sound.Length - 144, near + 960); i += 12)
            {
                double before = 1e-9, after = 1e-9;
                for (int k = i - 240; k < i; k++)
                    before += sound[k] * sound[k];
                for (int k = i; k < i + 144; k++)
                    after += sound[k] * sound[k];
                double jump = 10 * Math.Log10(after / 144 / (before / 240));
                if (jump > best)
                    (best, at) = (jump, i);
            }
            return (at, best);
        }

        private static double Peak(IEnumerable<float> sound) => sound.Max(x => Math.Abs((double)x));

        /// <summary>The most that it moves from one sample to the next. A click moves far more than what it stands in.</summary>
        private static double Roughest(IReadOnlyList<float> sound) => Enumerable.Range(1, sound.Count - 1).Max(i => Math.Abs((double)sound[i] - sound[i - 1]));

        private static void Clips()
        {
            var clip = new SoundClip(new[] { .5f, 1 }, new[] { -1f, .25f });
            Check(clip.Length == SoundClip.Lead + 2 && clip.Left[SoundClip.Lead - 1] == 0 && Math.Abs(clip.Left[SoundClip.Lead] * clip.Gain - .5f) < 1e-4 && Math.Abs(clip.Right[SoundClip.Lead + 1] * clip.Gain - .25f) < 1e-4, "a copy has some silence and then both sides");
            Check(Throws<ArgumentException>(() => new SoundClip(new float[2], new float[3])) && Throws<ArgumentException>(() => new SoundClip(new[] { float.NaN }, new float[1])), "sides of different length and what isn't a number are refused");
            Check(Noise.Clip(Noise.Hit()).Attacks.SequenceEqual(new[] { SoundClip.Lead }), "a hit at the very start is found");
            Check(Noise.Clip(Noise.Engine()).Attacks.Length <= 1, "a steady sound has no hit but its start");
            Check(Noise.Clip(new float[0]).Loudness == 0 && Noise.Clip(new float[500]).Gain == 0 && Noise.Clip(new float[500]).Attacks.Length == 0, "silence is a sound, too");

            float[] loud = Noise.Tone(.5).Select(x => 4.2f * x).ToArray();
            SoundClip kept = Noise.Clip(loud);
            Check(Math.Abs(kept.Left.Max() * kept.Gain - 2.1) < .002, "a copy that is louder than 1 keeps its peak");
            Check(Math.Abs(kept.Loudness - 2.1 / Math.Sqrt(2)) < .02, $"how loud it is: {kept.Loudness}");
            SoundClip apart = new SoundClip(Noise.Boom(), new float[Noise.Boom().Length]);
            Check(Noise.Clip(Noise.Boom()).Bytes < .7 * apart.Bytes, "both sides the same are kept once");
            Check(apart.Right.All(x => x == 0) && Math.Abs(apart.Seconds - 2) < 1e-9, "and different ones apart");
        }

        private static bool Throws<T>(Action act) where T : Exception
        {
            try
            {
                act();
                return false;
            }
            catch (T)
            {
                return true;
            }
        }

        private static void ClipsAtNormalSpeed()
        {
            foreach ((string name, float[] sound) in new[] { ("a hit", Noise.Hit()), ("a boom", Noise.Boom()), ("an engine", Noise.Engine()) })
                foreach (int way in new[] { 1, -1 })
                {
                    float[] played = Stretched(new[] { (Noise.Clip(sound), 0) }, 1, way), wanted = way > 0 ? sound : sound.Reverse().ToArray();
                    // One slice early at both ends.
                    double worst = Enumerable.Range(0, wanted.Length - 1).Max(i => Math.Abs((double)wanted[i] - played[i + Stretcher.Hop + (way > 0 ? 0 : 1)]));
                    Check(worst < Peak(sound) / 32000, $"{name} at normal speed, {(way > 0 ? "forward" : "in reverse")}, is the copy itself, not {worst} off");
                }

            var voice = new Stretcher();
            voice.Begin(Noise.Clip(Noise.Tone()), true);
            float[] left = new float[Stretcher.Hop], right = new float[Stretcher.Hop], after = new float[Stretcher.Hop], other = new float[Stretcher.Hop];
            for (int i = 1; i < 20; i++)
            {
                Array.Clear(left, 0, left.Length);
                voice.Add(left, right, SoundClip.Lead + i * Stretcher.Hop, 1, 1);
            }
            voice.End(after, other);
            Check(voice.Clip == null && Roughest(left.Concat(after).ToArray()) < .035 && Peak(after.Take(100)) > .3 && Math.Abs(after[after.Length - 1]) < .001, "one that ends fades out in 10 ms");
            voice.Begin(Noise.Clip(new float[4800]), true);
            Array.Clear(left, 0, left.Length);
            voice.Add(left, right, 2400, 1, 1);
            Check(Peak(left) == 0, "and leaves nothing for the next");
        }

        private static void ClipsAtOtherSpeeds()
        {
            SoundClip step = Noise.Clip(Noise.Step()), tone = Noise.Clip(Noise.Tone());
            foreach (double speed in new[] { .25, .5, 1.25, 2, 4 })
                foreach (int way in new[] { 1, -1 })
                {
                    string at = $"at {speed}x, {(way > 0 ? "forward" : "in reverse")}";
                    int[] starts = { 0, 14400, 28800, 43200 };
                    int length = starts[3] + step.Length - SoundClip.Lead;
                    float[] steps = Stretched(starts.Select(s => (step, s)).ToArray(), speed, way);
                    if (way < 0)
                        Array.Reverse(steps);
                    foreach (int start in starts)
                    {
                        double wanted = way > 0 ? start / speed + Stretcher.Hop : steps.Length - (length - start) / speed - Stretcher.Hop;
                        (double time, double jump) = Sharpest(steps, (int)wanted);
                        Check(jump > 35 && Math.Abs(time - wanted) < SoundClip.Rate * .006, $"every step is sharp and on time {at}: {jump:0} dB, {(time - wanted) / 48:0.0} ms off");
                    }
                    float[] played = Stretched(new[] { (tone, 0) }, speed, way);
                    double pitch = Pitch(played, played.Length / 3, played.Length / 3), seconds = played.Length / (double)SoundClip.Rate;
                    Check(Math.Abs(pitch - 440) < 6, $"a tone keeps its pitch {at}: {pitch:0.0} Hz");
                    Check(Math.Abs(seconds - 3 / speed) < .09, $"it lasts as long as it should {at}: {seconds:0.000} s");
                }
        }

        private static void ClipsWithAClockThatDrifts()
        {
            var voice = new Stretcher();
            foreach (double drift in new[] { .99, 1.01 })
            {
                voice.Begin(Noise.Clip(Noise.Tone(1.5)), true);
                var all = new List<float>();
                float[] left = new float[Stretcher.Hop], right = new float[Stretcher.Hop];
                for (int i = 0; i < 100; i++)
                {
                    Array.Clear(left, 0, left.Length);
                    voice.Add(left, right, 4800 + i * drift * Stretcher.Hop, 1, 1);
                    all.AddRange(left);
                }
                float[] played = all.Skip(960).ToArray();
                double rough = Roughest(played), alone = Roughest(Noise.Tone(.1)), low = Enumerable.Range(0, played.Length / 480).Min(i => Peak(played.Skip(i * 480).Take(480)));
                Check(rough < 1.5 * alone && low > .4, $"a clock that is off by 1% for a second makes no click and no hole: {rough:0.0000} next to {alone:0.0000}, down to {low:0.00}");
            }
        }

        private static void StretchingIsCheap()
        {
            SoundClip clip = Noise.Clip(Noise.Engine());
            var voices = Enumerable.Range(0, 32).Select(_ => new Stretcher()).ToArray();
            float[] left = new float[Stretcher.Hop], right = new float[Stretcher.Hop];
            foreach (Stretcher one in voices)
                one.Begin(clip, true);
            double Took(int from, int count, double speed)
            {
                var watch = Stopwatch.StartNew();
                for (int i = from; i < from + count; i++)
                    foreach (Stretcher one in voices)
                        one.Add(left, right, 2000 + i * speed * Stretcher.Hop, 1, speed);
                return watch.Elapsed.TotalMilliseconds / count;
            }
            Took(0, 50, 1);
            double usual = Took(50, 150, 1), drifting = Took(200, 90, 1.0099);
            Console.WriteLine($"      32 voices: {usual:0.00} ms for 10 ms of sound, {drifting:0.00} ms while the clock is made up for");
            Check(usual < 5 && drifting < 10, "32 sounds at once are cheap enough");
        }

        private const string Footstep = "event:/SFX/Player/Footstep", Announcer = "event:/SFX/Announcer/In Game/Par", Blink = "event:/SFX/Item/Land Mine/armed blink";
        private static readonly uint _material = NodePath.Hash("MaterialType");

        /// <summary>A few of the game's sounds, as its sound engine would describe them.</summary>
        private static SoundAbout About(string name, SoundNameSample number = default)
        {
            switch (name)
            {
                case Footstep:
                    return new SoundAbout { Name = name, EndsItself = true, HasPlace = true, Farthest = 50, Settings = new[] { new SoundAbout.Setting { Node = _material, Name = "MaterialType", Most = 8 } } };
                case Blink:
                    return new SoundAbout { Name = name, EndsItself = true, HasPlace = true, Farthest = 100, Settings = new[] { new SoundAbout.Setting { Node = _intensity, Name = "intensity", Most = 1 } } };
                case "event:/Ambience/Wind":
                    return new SoundAbout { Name = name };
                case "event:/SFX/Gone":
                    return null;
                default:
                    return new SoundAbout { Name = name, EndsItself = true, HasPlace = !name.Contains("/Announcer/") && !name.Contains("Target acquired") && !name.Contains("/Ambience/"), Farthest = 150 };
            }
        }

        private static SoundBook Book(SegmentData data, double length)
        {
            var book = new SoundBook();
            data.End = Ticks.From(length);
            book.Add(data, new MemoryBudget());
            book.End(data.End);
            return book;
        }

        private static SoundPlan Plan(SegmentData data, double length = 60) => SoundPlan.Of(Book(data, length), Ticks.From(length), About);

        private static void WhatIsPlayed()
        {
            var data = new SegmentData();
            data.Hears(1, 0, SoundChange.GoesOn, "event:/Ambience/Wind", 9);
            data.Hears(2, 3, SoundChange.Starts, Announcer);
            data.Hears(3, 2, SoundChange.Starts, Footstep);
            data.Sets(3, 2, _material, 7);
            data.Hears(4, 2.5, SoundChange.Starts, "event:/SFX/Gone");
            data.Hears(5, 2.6, SoundChange.Starts, "event:/SFX/Gone");
            SoundPlan plan = Plan(data);
            Check(plan.All.Select(s => s.Copy.About.Name).SequenceEqual(new[] { Footstep, Announcer }) && plan.All[0].Copy.Values.SequenceEqual(new[] { 7f }), "short sounds are played in the order they begin, with their settings");
            Check(plan.Kept.Count == 1 && plan.Kept["event:/Ambience/Wind"] == 1, "one that goes on is kept for later");
            Check(plan.Unknown.Count == 1 && plan.Unknown["event:/SFX/Gone"] == 2, "one that this version of the game doesn't have is counted by its name");

            var eighths = new SoundAbout.Setting { Most = 1, First = .25f };
            var whole = new SoundAbout.Setting { Most = 5, First = 2 };
            Check(eighths.ForCopy(.482f) == .5f && eighths.ForCopy(.008f) == 0 && eighths.ForCopy(1) == 1 && eighths.ForCopy(.126f) == .125f, "settings that can be anything go to eighths");
            Check(whole.ForCopy(3) == 3 && whole.ForCopy(2.9999f) == 3 && whole.ForCopy(7) == 5 && whole.ForCopy(-1) == 0 && whole.ForCopy(float.NaN) == 2, "whole ones stay, and what can't be is made to fit");

            foreach ((int times, int most) in new[] { (1, 1), (2, 1), (3, 3), (19, 3), (20, 6), (900, 6) })
            {
                var steps = new SegmentData();
                for (int i = 0; i < times; i++)
                    steps.Hears(10 + i, .05 * i, SoundChange.Starts, Footstep);
                SoundPlan first = Plan(steps), again = Plan(steps);
                int takes = first.All.Select(s => s.Copy.Take).Distinct().Count();
                Check(takes <= most && first.Copies == takes && (times < 20 || takes == most), $"{times} steps have {takes} takes");
                Check(first.All.Select(s => s.Copy.Take).SequenceEqual(again.All.Select(s => s.Copy.Take)), "and always the same ones");
                Check(first.All.Select(s => s.Copy).Distinct(ReferenceComparer).Count() == takes, "a copy is one object, however often it is played");
            }

            var views = new SegmentData();
            string[] own = { "event:/SFX/Projectile/Bullet whizz", "event:/SFX/Item/Railgun/Laser whizz", "event:/SFX/Item/Railgun/Target acquired", "event:/Ambience/Water Camera In" };
            string[] all = { Announcer, Footstep, "event:/SFX/Item/Railgun/Normal impact", "event:/Ambience/Lava rising" };
            string[] names = own.Concat(all).ToArray();
            for (int i = 0; i < names.Length; i++)
                views.Hears(i + 1, i, SoundChange.Starts, names[i]);
            views.Hears(50, 20, SoundChange.Starts, "event:/SFX/Item/Camera/ready");
            views.HearsAt(50, 20, 0, SoundPlaceSample.OnCamera);
            string[] only = Plan(views).All.Where(s => s.OnlyOwn).Select(s => s.Copy.About.Name).ToArray();
            Check(names.Contains("event:/SFX/Item/Railgun/Normal impact") && only.SequenceEqual(own.Append("event:/SFX/Item/Camera/ready")), "only in your own view: " + string.Join(", ", only));
            Check(Plan(new SegmentData()).All.Count == 0, "a hole without sounds has nothing to play");
        }

        private static readonly IEqualityComparer<CopyKey> ReferenceComparer = new SameObject();

        private sealed class SameObject : IEqualityComparer<CopyKey>
        {
            public bool Equals(CopyKey a, CopyKey b) => ReferenceEquals(a, b);
            public int GetHashCode(CopyKey key) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(key);
        }

        private static void HowSoundsEnd()
        {
            SoundClip clip = Noise.Clip(new float[2 * SoundClip.Rate]);
            PlannedSound One(Action<SegmentData> more, double length = 60)
            {
                var data = new SegmentData();
                data.Hears(1, 10, SoundChange.Starts, "event:/SFX/Golf Cart/Car Horn");
                more(data);
                return Plan(data, length).All.Single();
            }
            float Left(PlannedSound sound, double at, double length = 60) => sound.Left(Ticks.From(at), clip, Ticks.From(length));

            PlannedSound told = One(d => { d.Hears(1, 11, SoundChange.Stops); d.Hears(1, 11.3, SoundChange.Over); });
            Check(Left(told, 11) == 1 && Math.Abs(Left(told, 11.15) - .5f) < .01 && Left(told, 11.3) == 0, "one that was told to end fades out until it was over");
            PlannedSound cut = One(d => { d.Hears(1, 11, SoundChange.IsCut); d.Hears(1, 11.1, SoundChange.Over); });
            Check(Left(cut, 11) == 1 && Left(cut, 11.011) == 0, "one that was cut off is gone in 10 ms");
            PlannedSound early = One(d => d.Hears(1, 10.9, SoundChange.Over)), usual = One(d => d.Hears(1, 11.8, SoundChange.Over)), last = One(d => { }, 10.5);
            Check(Left(early, 10.9) == 1 && Left(early, 11) == 0, "one that was over long before its end is, too");
            Check(Left(usual, 11.95) == 1 && Left(last, 10.6, 10.5) == 1, "but not one that was over a little before, or with the hole");
            PlannedSound stillFading = One(d => d.Hears(1, 10.4, SoundChange.Stops), 10.5);
            Check(Left(stillFading, 10.45, 10.5) < 1 && Left(stillFading, 10.45, 10.5) > .5, "one that still fades when the hole ends doesn't stop short");

            foreach ((float set, float heard) in new[] { (.2f, .2f), (0, 0), (-1, 0), (float.NaN, 0), (1000, 4), (float.PositiveInfinity, 4) })
                Check(One(d => d.Sets(1, 10, SoundValueSample.Volume, set)).Volume(Ticks.From(10.5)) == heard, $"a volume of {set} is {heard}");
            Check(One(d => { }).Volume(Ticks.From(11)) == 1, "without one it is as loud as it is");
        }

        private static void WhereSoundsAreHeard()
        {
            bool Near(double a, double b, double by = .001) => Math.Abs(a - b) < by;
            Check(PanLaw.Fall(0, 1, 150, .5f) == 1 && Near(PanLaw.Fall(0, 1, 150, 75), .2534) && PanLaw.Fall(0, 1, 150, 150) == 0 && PanLaw.Fall(0, 1, 150, 900) == 0, "most sounds are gone at their farthest distance");
            Check(Near(PanLaw.Fall(2, 1, 150, 10), .1) && Near(PanLaw.Fall(2, 1, 150, 900), 1 / 150.0) && Near(PanLaw.Fall(1, 1, 101, 51), .5), "the engine's other curves");
            Check(PanLaw.Fall(0, 1, 150, float.NaN) == 0 && PanLaw.Fall(0, float.NaN, 150, 2) == 0 && PanLaw.Fall(0, 5, 5, 6) == 0 && PanLaw.Fall(2, 0, 0, 3) == 0, "nonsense is silent");

            Vector3[] points = PanLaw.Points().ToArray();
            Check(points.Length == 364 && points[0] == Vector3.zero && Near(points[points.Length - 1].y, 16), "where the engine is asked");
            // A law in which every point can be told from the others.
            Gains Strange(Vector3 p) => new Gains { LL = p.z, LR = p.x, RL = 100 + p.y, RR = 100 + p.magnitude };
            PanLaw usual = PanLaw.Usual(), strange = new PanLaw(points.Select(Strange).ToArray());
            Check(!usual.IsMeasured && strange.IsMeasured && Throws<ArgumentException>(() => new PanLaw(new Gains[5])), "a law has all of its points");
            double off = points.Skip(52).Where((_, i) => i % 7 == 0).Max(p => { Gains a = strange.At(p, 1), b = Strange(p); return Math.Max(Math.Abs(a.LL - b.LL), Math.Max(Math.Abs(a.LR - b.LR), Math.Max(Math.Abs(a.RL - b.RL), Math.Abs(a.RR - b.RR)))); });
            Check(off < .01, $"at its points it is what was measured, {off} off");
            Gains between = strange.At(new Vector3(0, 0, 3), 1), beyond = strange.At(new Vector3(0, 0, 500), 1);
            Check(Near(between.LL, 3) && Near(between.RR, 103) && Near(beyond.LL, 16, .01), "between them it blends, and after the last nothing changes");
            strange.ByNearest = true;
            Check(Near(strange.At(new Vector3(0, 0, 60), 30).LL, 2), "it can go by a sound's nearest distance");

            foreach (PanLaw law in new[] { usual, strange })
            {
                Gains right = law.At(new Vector3(3, 1, 4), 1), left = law.At(new Vector3(-3, 1, 4), 1), up = law.At(new Vector3(3, -1, 4), 1);
                Check(right.LL == left.RR && right.LR == left.RL && right.RL == left.LR && right.RR == left.LL && up.LL == right.LL, "the left is the mirror of the right, and below of above");
            }
            Gains side = usual.At(new Vector3(10, 0, 0), 1), here = usual.At(Vector3.zero, 1), above = usual.At(new Vector3(0, 5, 0), 1);
            Check(side.LR + side.RR > 10 * (side.LL + side.RL), "what is to the right is heard on the right");
            Check(Near(here.LL, .95) && Near(here.LR, .31) && Near(above.LL + above.RL, above.LR + above.RR), "at the listener and right above there is no side");
            Check(new[] { new Vector3(float.NaN, 0, 0), new Vector3(float.PositiveInfinity, 0, 0), new Vector3(3e30f, 0, 1) }.All(p => usual.At(p, 1).Strength == 0), "nowhere is silent");
            double quiet = points.Min(p => usual.At(p, 1).Strength), loud = points.Max(p => usual.At(p, 1).Strength);
            Check(loud / quiet < 1.5, $"turning around doesn't change how loud something is: {quiet:0.00} to {loud:0.00}");
        }
    }
}
