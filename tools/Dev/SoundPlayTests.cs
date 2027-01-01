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
            ClipsThatRing();
            ClipsWithAClockThatDrifts();
            ClipsThatGoRound();
            StretchingIsCheap();
            WhatIsPlayed();
            HowSoundsEnd();
            WhereSoundsAreHeard();
            CopiesOnTheShelf();
            SoundsInTime();
            SoundsAfterAJump();
            SoundsAtEverySpeed();
            WhenItIsOff();
            HitsAtAnyMoment();
            SoundsThatTurnAround();
            HitsAfterAChange();
            SoundsInReverse();
            SoundsAroundTheCamera();
            ManySoundsAtOnce();
            SoundsOfAnotherHole();
            MixingIsCheap();
            FeedingTheSpeakers();
            WhatIsTooLoud();
            WhatIsCounted();
            WhatTheReportSays();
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

        /// <summary>How loud it is for 2 ms around a sample.</summary>
        private static double Level(float[] sound, int at) => Math.Sqrt(Enumerable.Range(at - 48, 96).Sum(i => (double)sound[i] * sound[i]) / 96);

        private static void ClipsThatRing()
        {
            foreach (double speed in new[] { .25, .5, .75, 1.5, 2, 4 })
                foreach (int way in new[] { 1, -1 })
                {
                    var holes = new List<double>();
                    for (double hz = 500; hz < 4000; hz *= 1.09)
                    {
                        float[] played = Stretched(new[] { (Noise.Clip(Noise.Sound(.8, t => .5 * Math.Exp(-t / .25) * Math.Sin(2 * Math.PI * hz * t))), 0) }, speed, way);
                        if (way < 0)
                            Array.Reverse(played);
                        // Each moment after the hit, next to what is 6 ms before and after it.
                        holes.Add(Enumerable.Range(100, 220).Min(i => Level(played, 24 * i) / Math.Min(Level(played, 24 * i - 288), Level(played, 24 * i + 288))));
                    }
                    holes.Sort();
                    double usual = 20 * Math.Log10(holes[holes.Count / 2]), worst = 20 * Math.Log10(holes[2]);
                    Check(usual > -1.5 && worst > -4.5, $"what rings after a hit has no hole at {speed}x, {(way > 0 ? "forward" : "in reverse")}: {usual:0.0} dB, at worst {worst:0.0}");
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

        /// <summary>A sound that goes on, such as an engine: a tone with its overtones, and some noise.</summary>
        private static (float[] Left, float[] Right) Hum(double hz, double seconds, double noise)
        {
            var random = new System.Random(7);
            var left = new float[(int)(seconds * SoundClip.Rate)];
            var right = new float[left.Length];
            for (int i = 0; i < left.Length; i++)
            {
                double angle = 2 * Math.PI * hz * i / SoundClip.Rate, tone = .3 * Math.Sin(angle) + .1 * Math.Sin(2 * angle);
                left[i] = (float)(tone + noise * (random.NextDouble() - .5));
                right[i] = (float)(.5 * tone + noise * (random.NextDouble() - .5));
            }
            return (left, right);
        }

        private static void ClipsThatGoRound()
        {
            foreach (double noise in new[] { 0, .5 })
            {
                (float[] left, float[] right) = Hum(83.7, 6, noise);
                double level = Math.Sqrt(left.Average(x => (double)x * x)), rough = Roughest(left);
                SoundClip clip = SoundClip.GoingRound(left, right);
                Check(clip.Loop > 4 * SoundClip.Rate && clip.LoopFrom < 2 * SoundClip.Rate && Math.Abs(clip.Seconds - 6.1) < .01, $"most of it comes again: {clip.Loop / 48000.0:0.00} s from {clip.LoopFrom / 48000.0:0.00}");
                foreach (double rate in new[] { 1, .25, 4, -1, -.5, -4 })
                {
                    var voice = new Stretcher();
                    voice.Begin(clip, false);
                    int way = Math.Sign(rate), hops = (int)(40 / Math.Abs(rate) * 100);
                    var heard = new float[hops * Stretcher.Hop];
                    var hop = new float[Stretcher.Hop];
                    var other = new float[Stretcher.Hop];
                    for (int i = 0; i < hops; i++)
                    {
                        Array.Clear(hop, 0, hop.Length);
                        voice.Add(hop, other, (rate > 0 ? 0 : 40 * 48000) + SoundClip.Lead + (i + 1) * Stretcher.Hop * rate, way, Math.Abs(rate));
                        hop.CopyTo(heard, i * Stretcher.Hop);
                    }
                    const int Part = 4800;
                    double least = double.MaxValue, most = 0;
                    for (int at = Part; at + 2 * Part < heard.Length; at += Part)
                    {
                        double now = Math.Sqrt(heard.Skip(at).Take(Part).Average(x => (double)x * x)) / level;
                        least = Math.Min(least, now);
                        most = Math.Max(most, now);
                    }
                    // At other speeds noise is laid over noise, which is never quite as even.
                    double worst = noise == 0 ? .1 : rate == 1 ? .15 : .35;
                    Check(least > 1 - worst && most < 1 + worst, $"with noise {noise} at {rate}x for 40 s it is always as loud: {least:0.000} to {most:0.000}");
                    Check(Roughest(heard) < 1.4 * rough + .001, $"and never jumps: {Roughest(heard):0.000}, itself {rough:0.000}");
                    if (noise == 0)
                        Check(Enumerable.Range(1, 9).All(i => Math.Abs(Pitch(heard, heard.Length / 10 * i, 9600) - 83.7) < 2), $"nor is its pitch another at {rate}x");
                }
            }
            (float[] little, float[] same) = Hum(200, .8, 0);
            Check(SoundClip.GoingRound(little, same).Loop == 0, "too short a one is a clip that ends");
            var silence = new float[96000];
            Check(SoundClip.GoingRound(silence, new float[96000]).Loop > 0, "silence can go round");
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
        private const string Engine = "event:/SFX/Golf Cart/Engine", Stars = "event:/SFX/Player/Knocked out", Charging = "event:/SFX/Player/Swing Charge Loop";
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
                case Engine:
                    return new SoundAbout { Name = name, HasPlace = true, Farthest = 200, Settings = new[] { new SoundAbout.Setting { Node = _intensity, Name = "intensity", Most = 1 } } };
                case Stars:
                    return new SoundAbout { Name = name, HasPlace = true, Farthest = 50 };
                case Charging:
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
            Check(plan.All.Where(s => !s.GoesOn).Select(s => s.Copy.About.Name).SequenceEqual(new[] { Footstep, Announcer }) && plan.All.First(s => !s.GoesOn).Copy.Values.SequenceEqual(new[] { 7f }), "short sounds are played in the order they begin, with their settings");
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

            Vector3[] points = PanLaw.Points;
            Check(points.Length == 364 && points[0] == Vector3.zero && Near(points[points.Length - 1].y, 16), "where the engine is asked");
            // A law in which every point can be told from the others.
            Gains Strange(Vector3 p) => new Gains { LL = p.z, LR = p.x, RL = 100 + p.y, RR = 100 + p.magnitude };
            var noise = new Random(4);
            float[] l = Noise.Sound(.01, _ => noise.NextDouble() - .5), r = Noise.Sound(.01, _ => noise.NextDouble() - .5);
            Gains told = Gains.Between(l, r, l.Zip(r, (a, b) => .7f * a + .2f * b).ToArray(), l.Zip(r, (a, b) => .1f * a - .4f * b).ToArray());
            Check(Near(told.LL, .7) && Near(told.RL, .2) && Near(told.LR, .1) && Near(told.RR, -.4) && Gains.Between(l, l, l, l).Strength == 0, "what an effect does can be told from what goes in and comes out");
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

        private static void CopiesOnTheShelf()
        {
            SegmentData Steps(params (double At, int On)[] steps)
            {
                var data = new SegmentData();
                for (int i = 0; i < steps.Length; i++)
                {
                    data.Hears(i + 1, steps[i].At, SoundChange.Starts, Footstep);
                    data.Sets(i + 1, steps[i].At, _material, steps[i].On);
                }
                return data;
            }
            SoundClip Second() => Noise.Clip(new float[SoundClip.Rate]);
            long one = Second().Bytes;

            SoundPlan plan = Plan(Steps((1, 1), (5, 2), (9, 3), (20, 1), (30, 4), (40, 5)));
            var shelf = new ClipShelf(3 * one);
            Check(shelf.Next() == null && shelf.Find(plan.All[0].Copy) == null, "without a hole nothing is missing");
            shelf.Want(plan);
            var order = new List<float>();
            shelf.GoTo(Ticks.From(8), false);
            while (shelf.Next() is CopyKey next && order.Count < 10)
            {
                order.Add(next.Values[0]);
                shelf.Fail(next);
            }
            Check(order.SequenceEqual(new[] { 3f, 1, 4, 5, 2 }), "what comes next is copied first, then what was before: " + string.Join(", ", order));
            Check(shelf.Find(plan.All[0].Copy) == null, "one that can't be copied isn't there, and nobody asks for it again");

            foreach ((double from, float[] wanted) in new[] { (10.0, new[] { 3f, 2, 1, 5, 4 }), (.5, new[] { 5f, 4, 1, 3, 2 }), (60, new[] { 5f, 4, 1, 3, 2 }) })
            {
                shelf = new ClipShelf(3 * one);
                shelf.Want(plan);
                order.Clear();
                shelf.GoTo(Ticks.From(from), true);
                while (shelf.Next() is CopyKey next && order.Count < 10)
                {
                    order.Add(next.Values[0]);
                    shelf.Fail(next);
                }
                Check(order.SequenceEqual(wanted), $"in reverse from {from} s, what came before is copied first, and then from the end: " + string.Join(", ", order));
            }

            shelf = new ClipShelf(3 * one);
            shelf.Want(plan);
            int made = 0;
            for (; shelf.Next() is CopyKey next && made < 20; made++)
                shelf.Put(next, Second());
            Check(made == 4 && shelf.IsFull && shelf.Size == 3 * one && shelf.Count == 3, $"a hole that needs more than there is room for gets what fits, and nothing is made over and over: {made}");

            SoundPlan other = Plan(Steps((1, 1), (2, 7), (3, 8)));
            shelf.Find(plan.All[1].Copy);
            shelf.Want(other);
            made = 0;
            for (; shelf.Next() is CopyKey next && made < 20; made++)
                shelf.Put(next, Second());
            Check(made == 2 && !shelf.IsFull && shelf.Size == 3 * one && other.All.All(s => shelf.Find(s.Copy) != null), "the next hole keeps what it needs, too, and the rest makes room");
            shelf.Want(null);
            Check(shelf.Next() == null && shelf.Count == 3, "copies stay when no hole is there");

            shelf = new ClipShelf(9 * one);
            shelf.Want(plan);
            shelf.GoTo(Ticks.From(10), true);
            shelf.Want(plan);
            Check(shelf.Next().Values[0] == 1 && Fails(shelf).Values[0] == 2, "a hole that is wanted anew is asked for from its start on");
        }

        /// <summary>What is asked for after the next one couldn't be copied.</summary>
        private static CopyKey Fails(ClipShelf shelf)
        {
            shelf.Fail(shelf.Next());
            return shelf.Next();
        }

        /// <summary>A replay that is heard without a game: its picture comes in frames, and its sound 60 ms ahead of it in steps of 10 ms.</summary>
        private sealed class Heard
        {
            internal const double Ahead = .06;
            internal readonly ClipShelf Shelf = new ClipShelf();
            internal readonly SoundMixer Mixer;
            internal readonly SoundCounts Counts = new SoundCounts();
            internal readonly List<float> Left = new List<float>(), Right = new List<float>();
            /// <summary>The replay's time in seconds for one of the real time, and how fast it goes on from there.</summary>
            internal Func<double, (double Time, double Rate)> Replay = wall => (wall, 1);
            /// <summary>How long each frame takes, by its number.</summary>
            internal Func<int, double> Frame = n => .004;
            /// <summary>Called with every frame.</summary>
            internal Action<double> Each = wall => { };
            internal readonly HoleTimeline Hole;
            internal readonly SoundPlan Plan;
            private double _next;
            private int _frames, _hops;

            internal Heard(HoleTimeline hole, Func<CopyKey, SoundClip> copies)
            {
                Mixer = new SoundMixer(Shelf);
                Hole = hole;
                Plan = SoundPlan.Of(hole.Sounds, hole.Length, About);
                foreach (CopyKey key in Plan.All.Select(s => s.Copy).Distinct())
                    if (copies(key) is SoundClip clip)
                        Shelf.Put(key, clip);
                Mixer.Play(hole, Plan, Counts);
            }

            private static long Stamp(double wall) => (long)((100 + wall) * Stopwatch.Frequency);

            /// <summary>What is heard up to a moment of real time. The first sample is for the moment 0.</summary>
            internal Heard Until(double end)
            {
                var hop = new float[2 * SoundMixer.Hop];
                for (; _hops * .01 < end; _hops++)
                {
                    double heard = _hops * .01;
                    while (_next <= heard - Ahead + 1e-9 || _frames == 0)
                    {
                        // The first frame came just before the first sound.
                        if (_frames == 0)
                            _next = -Ahead;
                        (double time, double rate) = Replay(_next);
                        Each(_next);
                        Mixer.Clock.Post(Stamp(_next), Ticks.PerSecond * time, rate);
                        _next += Frame(_frames++);
                    }
                    Mixer.Render(hop, Stamp(heard), false);
                    for (int i = 0; i < SoundMixer.Hop; i++)
                    {
                        Left.Add(hop[2 * i]);
                        Right.Add(hop[2 * i + 1]);
                    }
                }
                return this;
            }

            /// <summary>The first sample that isn't silent from a moment on, in seconds, or -1.</summary>
            internal double Begins(double from, double least = .01)
            {
                for (int i = (int)(from * SoundClip.Rate); i < Left.Count; i++)
                    if (Math.Abs(Left[i]) > least || Math.Abs(Right[i]) > least)
                        return i / (double)SoundClip.Rate;
                return -1;
            }

            internal double PeakIn(double from, double to, bool right = false) =>
                Peak((right ? Right : Left).Skip((int)(from * SoundClip.Rate)).Take((int)((to - from) * SoundClip.Rate)));
        }

        /// <summary>A hole of ten minutes with the sounds and things of a block.</summary>
        private static HoleTimeline HoleWith(SegmentData data, double length = 600)
        {
            data.End = Ticks.From(length);
            return HoleTimeline.Build(new HoleInfo(), new[] { new SegmentData(), data });
        }

        private static readonly float[] _click = { 1 };

        private static void SoundsInTime()
        {
            var data = new SegmentData();
            double[] starts = { .5, 1, 1.007, 3.3333, 7.25 };
            for (int i = 0; i < starts.Length; i++)
                data.Hears(i + 1, starts[i], SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data);
            foreach ((string name, Func<int, double> frame) in new (string, Func<int, double>)[] { ("240 frames a second", n => 1 / 240.0), ("60", n => 1 / 60.0), ("20", n => .05), ("uneven ones", n => n % 7 == 0 ? .03 : .005) })
            {
                Heard heard = new Heard(hole, _ => Noise.Clip(_click)) { Frame = frame }.Until(8);
                double worst = starts.Max(at => Math.Abs(heard.Begins(at - .003, .3) - at) * SoundClip.Rate);
                Check(worst <= 5 && heard.Mixer.Clock.Starts == 1, $"with {name}, every sound is there within a tenth of a millisecond: {worst:0.0} samples");
                Check(Math.Abs(heard.PeakIn(.4, .6) - SoundLevels.Usual.Overall) < .01, "and as loud as it should be");
            }

            // What a frame says comes a little late, sometimes more and sometimes less.
            var noise = new Random(5);
            Heard uneven = new Heard(hole, _ => Noise.Clip(_click)) { Replay = wall => (wall - .003 * noise.NextDouble(), 1) }.Until(8);
            Check(starts.All(at => Math.Abs(uneven.Begins(at - .003, .2) - at) < .005) && uneven.Mixer.Clock.Starts == 1, "frames that aren't on the dot move it by a few milliseconds at most");

            var steady = new SegmentData();
            for (int i = 0; i < 60; i++)
                steady.Hears(i + 1, i + .5, SoundChange.Starts, Announcer);
            foreach (double rate in new[] { .995, 1.005 })
            {
                Heard drifting = new Heard(HoleWith(steady), _ => Noise.Clip(Noise.Hit())) { Replay = wall => (wall * rate, 1) }.Until(59);
                double off = Enumerable.Range(1, 55).Max(i => Math.Abs(drifting.Begins((i + .5) / rate - .02, .1) - (i + .5) / rate));
                Check(off < .008 && drifting.Mixer.Clock.Starts == 1, $"a clock that runs at {rate} is followed without a stop, at most {off * 1000:0.0} ms off");
            }

            var early = new SegmentData();
            early.Hears(1, 0, SoundChange.GoesOn, Announcer, .5);
            Heard before = new Heard(HoleWith(early), _ => Noise.Clip(Noise.Sound(1, t => t < .75 ? 0 : .5))).Until(.6);
            Check(Math.Abs(before.Begins(0, .2) - .25) < .001, "one that began before the hole goes on from its middle");
        }

        private static void SoundsAfterAJump()
        {
            var data = new SegmentData();
            data.Hears(1, 10, SoundChange.Starts, Announcer);
            data.Hears(2, 40, SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data);
            // How loud it is says how far it is.
            SoundClip rising = Noise.Clip(Noise.Sound(2, t => t / 2 * Math.Sin(2 * Math.PI * 440 * t)));
            double tone = SoundLevels.Usual.Overall * Roughest(Noise.Tone(.1)) / .5;

            Heard paused = new Heard(hole, _ => rising) { Replay = wall => wall < 1 ? (9.5 + wall, 1) : wall < 3 ? (10.5, 0) : (7.5 + wall, 1) }.Until(4);
            Check(Math.Abs(paused.PeakIn(.9, 1) / SoundLevels.Usual.Overall - .25) < .02 && paused.PeakIn(1.08, 3) == 0, "a pause is silent, as soon as what was made ahead is over");
            Check(Math.Abs(paused.PeakIn(3.1, 3.2) / SoundLevels.Usual.Overall - .35) < .02 && Roughest(paused.Left) < 1.2 * tone, $"after it a sound goes on from where it was, without a click: {Roughest(paused.Left):0.0000}");

            Heard jumped = new Heard(hole, _ => rising) { Replay = wall => wall < 1 ? (9.5 + wall, 1) : (40.2 + wall, 1) }.Until(1.7);
            Check(Math.Abs(jumped.PeakIn(1.2, 1.3) / SoundLevels.Usual.Overall - .75) < .02 && jumped.Mixer.Clock.Starts == 2 && Roughest(jumped.Left) < 1.5 * tone, "a jump into the middle of another sound plays its middle");
            Check(jumped.Counts.Played == 2 && jumped.Counts.Late == 0, "and both were heard");

            // The game's thread says nothing for a second, and then goes on a tenth later than before.
            Heard stalled = new Heard(hole, _ => rising) { Frame = n => n == 200 ? 1 : .005, Replay = wall => wall < .95 ? (10 + wall, 1) : (9.15 + wall, 1) }.Until(3);
            Check(stalled.PeakIn(.8, 1) > 0 && stalled.PeakIn(1.4, 1.9) == 0 && stalled.PeakIn(2.1, 2.3) > .1, "a picture that stands still has no sound until it goes on");
        }

        private static readonly double[] _rates = { .25, .5, .75, 1, 1.25, 1.5, 1.75, 2, 4, -.25, -.5, -.75, -1, -1.25, -1.5, -1.75, -2, -4 };

        /// <summary>A replay that begins at a time and goes on at one speed, below 0 in reverse.</summary>
        private static Func<double, (double, double)> At(double time, double rate) => wall => (time + wall * rate, rate);

        private static void SoundsAtEverySpeed()
        {
            var data = new SegmentData();
            double[] starts = { 4, 4.4, 5.0333, 6.2 };
            for (int i = 0; i < starts.Length; i++)
                data.Hears(i + 1, starts[i], SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data);
            var tones = new SegmentData();
            tones.Hears(1, 3, SoundChange.Starts, Announcer);
            HoleTimeline tone = HoleWith(tones);
            foreach (double rate in _rates)
            {
                double speed = Math.Abs(rate), from = rate > 0 ? 3.5 : 7, length = 3.5 / speed;
                foreach ((string name, Func<int, double> frame) in new (string, Func<int, double>)[] { ("240 frames a second", n => 1 / 240.0), ("20", n => .05), ("uneven ones", n => n % 7 == 0 ? .03 : .005) })
                {
                    Heard heard = new Heard(hole, _ => Noise.Clip(Noise.Step())) { Replay = At(from, rate), Frame = frame }.Until(length);
                    float[] left = heard.Left.ToArray();
                    if (rate < 0)
                        Array.Reverse(left);
                    double worst = 0, least = 99;
                    foreach (double at in starts)
                    {
                        double wanted = (at - from) / rate * SoundClip.Rate;
                        (double time, double jump) = Sharpest(left, (int)(rate < 0 ? left.Length - wanted : wanted));
                        worst = Math.Max(worst, Math.Abs((rate < 0 ? left.Length - time : time) - wanted) / 48);
                        least = Math.Min(least, jump);
                    }
                    Check(least > 35 && worst < 5 && heard.Mixer.Clock.Starts == 1 && heard.Counts.Played == 4, $"at {rate}x with {name}, every step is sharp and on time: {least:0} dB, {worst:0.0} ms off at most, begun {heard.Mixer.Clock.Starts} times");
                }

                // A clip of 2 s that begins at 3.
                Heard played = new Heard(tone, _ => Noise.Clip(Noise.Tone(2))) { Replay = At(rate > 0 ? 2.9 : 5.1, rate) }.Until(2.2 / speed);
                double begins = played.Begins(0), ends = 2.2 / speed - Enumerable.Reverse(played.Left).TakeWhile(x => Math.Abs(x) < .01f).Count() / (double)SoundClip.Rate;
                double pitch = Pitch(played.Left.ToArray(), (int)(.8 / speed * SoundClip.Rate), (int)(.6 / speed * SoundClip.Rate));
                Check(Math.Abs(begins - .1 / speed) < .015 && Math.Abs(ends - 2.1 / speed) < .02 && Math.Abs(pitch - 440) < 6, $"at {rate}x a tone is as long as its part of the replay, at its own pitch: from {begins:0.000} to {ends:0.000} s, {pitch:0.0} Hz");
                Check(Roughest(played.Left) < 1.3 * SoundLevels.Usual.Overall * Roughest(Noise.Tone(.1)), $"and without a click: {Roughest(played.Left):0.0000}");
            }
        }

        private static void WhenItIsOff()
        {
            long Stamp(double at) => (long)((100 + at) * Stopwatch.Frequency);
            foreach (double rate in _rates)
            {
                var clock = new SoundClock();
                clock.Post(Stamp(0), Ticks.From(50), rate);
                for (int i = 0; i < 5; i++)
                    clock.Next(Stamp(.01 * i), out _, out _);
                bool Off(double late, double other)
                {
                    clock.Post(Stamp(.02), Ticks.PerSecond * (50 + rate * (.02 + late)), other);
                    return clock.IsOff(Stamp(.05));
                }
                Check(!Off(0, rate) && !Off(.05, rate) && !Off(-.05, rate) && Off(.07, rate) && Off(-.07, rate), $"at {rate}x a picture that is 70 ms off is a jump, and one that is 50 ms off isn't");
                Check(Off(0, -rate) && Off(0, rate * 1.25) && Off(0, 0), "another direction, another speed and a pause are known at once");
            }
        }

        /// <summary>How much of a sound's first 3 ms is there around a sample, 1 when all of it is, and how many ms it is off.</summary>
        private static (double Whole, double Off) Found(float[] played, float[] sound, int from, double wanted)
        {
            const int Count = 144, Far = 480;
            double power = Enumerable.Range(from, Count).Sum(i => (double)sound[i] * sound[i]), most = 0;
            int best = 0;
            for (int at = Math.Max(0, (int)wanted - Far); at <= Math.Min(played.Length - Count, (int)wanted + Far); at++)
            {
                double product = 0;
                for (int i = 0; i < Count; i++)
                    product += (double)played[at + i] * sound[from + i];
                if (product > most)
                    (most, best) = (product, at);
            }
            return (most / power / SoundLevels.Usual.Overall, Math.Abs(best - wanted) / 48);
        }

        /// <summary>A step, and another a fifth of a second later.</summary>
        private static float[] TwoSteps()
        {
            float[] step = Noise.Step(), two = new float[(int)(.32 * SoundClip.Rate)];
            Array.Copy(step, two, step.Length);
            for (int i = 0; i < step.Length; i++)
                two[SecondStep + i] += step[i];
            return two;
        }

        private const int SecondStep = SoundClip.Rate / 5;

        private static void HitsAtAnyMoment()
        {
            float[] two = TwoSteps();
            foreach (double rate in _rates)
                foreach (double off in new[] { 1, 1.005 })
                {
                    // Twenty of them, each a little later in its 10 ms than the one before, by a clock that may be a little fast.
                    var data = new SegmentData();
                    double speed = Math.Abs(rate), apart = .6 * Math.Max(1, speed) + .00053 * speed, from = rate > 0 ? 1 : 2 + 21 * apart, worst = 0, least = 9;
                    double[] starts = Enumerable.Range(0, 20).Select(i => 2 + i * apart).ToArray();
                    for (int i = 0; i < starts.Length; i++)
                        data.Hears(i + 1, starts[i], SoundChange.Starts, Announcer);
                    Heard heard = new Heard(HoleWith(data), _ => Noise.Clip(two)) { Replay = wall => (from + wall * rate * off, rate), Frame = n => 1 / 60.0 }.Until(((rate > 0 ? starts[19] - from : from - starts[0]) + .8) / speed / off);
                    float[] left = heard.Left.ToArray();
                    if (rate < 0)
                        Array.Reverse(left);
                    foreach (double start in starts)
                        for (int hit = 0; hit <= SecondStep; hit += SecondStep)
                        {
                            double wanted = (start + hit / (double)SoundClip.Rate - from) / rate / off * SoundClip.Rate;
                            (double whole, double late) = Found(left, two, hit, rate < 0 ? left.Length - wanted : wanted);
                            worst = Math.Max(worst, late);
                            least = Math.Min(least, whole);
                        }
                    Check(least > .9 && worst < (off == 1 ? 3.5 : 9) && heard.Mixer.Clock.Starts == 1, $"at {rate}x by a clock that runs at {off}, every hit is whole and on time: {least:0.00}, {worst:0.0} ms off at most, begun {heard.Mixer.Clock.Starts} times");
                }
        }

        /// <summary>What is heard on the left with all that <see cref="SoundOut"/> does: a buffer that goes round, played in blocks, and what is made anew when the replay does something else.</summary>
        private static float[] Aloud(Heard heard, double end)
        {
            const int Hop = SoundMixer.Hop, Length = SoundClip.Rate, Block = 512;
            var feed = new SoundFeed(Length, Hop, 6 * Hop);
            float[] hop = new float[2 * Hop], written = new float[Length];
            var played = new List<float>();
            long NextAt() => (long)(feed.NextAt * Stopwatch.Frequency);
            void Write(bool isAnew)
            {
                int at = feed.WriteAt;
                heard.Mixer.Render(hop, NextAt(), isAnew);
                for (int i = 0; i < Hop; i++)
                    written[at + i] = hop[2 * i] + (isAnew ? (1 - (i + 1f) / Hop) * written[at + i] : 0);
                feed.Wrote();
            }
            double frame = 0;
            for ((int frames, double now) = (0, 0); now < end; now += .005)
            {
                for (; frame <= now; frame += heard.Frame(frames++))
                {
                    (double time, double rate) = heard.Replay(frame);
                    heard.Mixer.Clock.Post((long)((100 + frame) * Stopwatch.Frequency), Ticks.PerSecond * time, rate);
                }
                int position = (int)(now * SoundClip.Rate) / Block * Block;
                while (played.Count < position)
                    played.Add(written[played.Count % Length]);
                feed.Look(position % Length, 100 + now);
                if (heard.Mixer.IsOff(NextAt()) && feed.TakeBack(Block + Hop / 2) > 0)
                    Write(true);
                while (feed.IsDue)
                    Write(false);
            }
            Check(feed.Gaps == 0, "nothing is missing on the way");
            return played.ToArray();
        }

        private static void HitsAfterAChange()
        {
            float[] two = TwoSteps();
            SoundClip clip = Noise.Clip(two);
            foreach ((double before, double after) in new[] { (1.0, 4.0), (4, 1), (1, -1), (-1, 1), (4, -4), (-.25, 4), (.25, -4), (0, 2), (2, -.5), (1, .5) })
                foreach (double later in new[] { .07, .11, .15 })
                {
                    // The second step comes a little after the key is pressed at half a second, and the whole clip was heard once before.
                    double second = 50 + later * after, start = second - SecondStep / (double)SoundClip.Rate;
                    var data = new SegmentData();
                    data.Hears(1, start, SoundChange.Starts, Announcer);
                    var heard = new Heard(HoleWith(data), _ => clip) { Frame = n => 1 / 100.0, Replay = wall => wall < .5 - 1e-9 ? (50 + before * (wall - .5), before) : (50 + after * (wall - .5), after) };
                    float[] played = Aloud(heard, 1.2);
                    double wanted = (.5 + later) * SoundClip.Rate;
                    if (after < 0)
                        Array.Reverse(played);
                    (double whole, double off) = Found(played, two, SecondStep, after < 0 ? played.Length - wanted : wanted);
                    Check(whole > .9 && off < 4, $"a hit {later * 1000:0} ms after going from {before}x to {after}x is whole and on time: {whole:0.00}, {off:0.0} ms off");
                }
        }

        private static void SoundsThatTurnAround()
        {
            var data = new SegmentData();
            data.Hears(1, 10, SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data);
            // How loud it is says how far it is.
            SoundClip rising = Noise.Clip(Noise.Sound(2, t => t / 2 * Math.Sin(2 * Math.PI * 440 * t)));
            double tone = SoundLevels.Usual.Overall * Roughest(Noise.Tone(.1)) / .5;
            double Far(Heard heard, double at) => 2 * heard.PeakIn(at, at + .02) / SoundLevels.Usual.Overall;

            Heard turned = new Heard(hole, _ => rising) { Replay = wall => wall < 1.5 ? (9.5 + wall, 1) : (11 - (wall - 1.5), -1) }.Until(3);
            Check(Math.Abs(Far(turned, 1.4) - .91) < .02 && Math.Abs(Far(turned, 1.7) - .8) < .03 && Math.Abs(Far(turned, 2.2) - .3) < .03 && turned.PeakIn(2.53, 3) == 0, "a sound turns around where it is, and is over where it began");
            Check(turned.Counts.Played == 1 && turned.Mixer.Clock.Starts == 2 && Roughest(turned.Left) < 1.5 * tone, $"without a click: {Roughest(turned.Left):0.0000}");
            Heard slower = new Heard(hole, _ => rising) { Replay = wall => wall < 1 ? (9.5 + wall, 1) : wall < 2 ? (10.5 + .25 * (wall - 1), .25) : (10.75 + 4 * (wall - 2), 4) }.Until(3);
            Check(Math.Abs(Far(slower, 1.5) - .625) < .02 && Math.Abs(Far(slower, 1.9) - .725) < .02 && Math.Abs(Far(slower, 2.15) - 1.35) < .08 && slower.PeakIn(2.36, 3) == 0, "and changes its speed there");
            Check(Roughest(slower.Left) < 2 * tone, $"without a click: {Roughest(slower.Left):0.0000}");

            // Somebody presses everything there is, every few hundredths of a second.
            var noise = new Random(8);
            var many = new SegmentData();
            for (int i = 0; i < 40; i++)
                many.Hears(i + 1, i * .5, SoundChange.Starts, Announcer);
            Heard Pressed()
            {
                double time = 5, rate = 1, last = 0, next = 0;
                return new Heard(HoleWith(many, 20), _ => Noise.Clip(Noise.Tone(.4)))
                {
                    Frame = n => 1 / 90.0,
                    Replay = wall =>
                    {
                        time = Math.Min(Math.Max(time + (wall - last) * rate, 0), 20);
                        last = wall;
                        if (wall > next && wall < 20)
                        {
                            next = wall + .02 + .06 * noise.NextDouble();
                            int key = noise.Next(5);
                            if (key == 0)
                                time = 20 * noise.NextDouble();
                            else
                                rate = key == 1 ? 0 : _rates[noise.Next(_rates.Length)];
                        }
                        return (time, wall < 20 ? rate : 0);
                    }
                };
            }
            foreach (bool isAloud in new[] { false, true })
            {
                Heard pressed = Pressed();
                float[] left = isAloud ? Aloud(pressed, 21) : pressed.Until(21).Left.ToArray();
                double rough = Roughest(left), most = Peak(left);
                Check(rough < 1.6 * SoundLevels.Usual.Overall * Roughest(Noise.Tone(.1)) && most < .75 * SoundLevels.Usual.Overall, $"keys pressed quickly make no click{(isAloud ? ", all the way to the speakers" : "")}: {rough:0.0000}, {pressed.Mixer.Clock.Starts} starts");
                Check(pressed.Mixer.Clock.Starts > 150 && Peak(left.Skip((int)(20.1 * SoundClip.Rate))) == 0, "and nothing is left on");
            }
        }

        private static void SoundsInReverse()
        {
            var data = new SegmentData();
            data.Hears(1, 0, SoundChange.GoesOn, Announcer, .5);
            data.Hears(2, 10, SoundChange.Starts, Announcer);
            data.Hears(2, 11, SoundChange.Stops);
            data.Hears(2, 11.3, SoundChange.Over);
            data.Hears(3, 20, SoundChange.Starts, Announcer);
            data.Hears(3, 20.5, SoundChange.IsCut);
            data.Hears(3, 20.6, SoundChange.Over);
            data.Hears(4, 29.5, SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data, 30);
            Heard Back(double from, double length, double rate = -1) => new Heard(hole, _ => Noise.Clip(Noise.Tone(2))) { Replay = wall => (Math.Max(from + rate * wall, 0), from + rate * wall > 0 ? rate : 0) }.Until(length);
            double full = .5 * SoundLevels.Usual.Overall;
            bool Near(double a, double b) => Math.Abs(a - b) < .08 * full;

            Heard told = Back(12.5, 3);
            Check(told.PeakIn(0, 1.19) == 0 && Near(told.PeakIn(1.34, 1.36), full / 2) && Near(told.PeakIn(1.6, 2.4), full) && told.PeakIn(2.53, 3) == 0, "one that was told to end swells up from where it was over");
            Heard cut = Back(22, 2.5);
            Check(cut.PeakIn(0, 1.48) == 0 && Near(cut.PeakIn(1.53, 1.6), full) && Roughest(cut.Left) < .05, "one that was cut off begins there");
            Heard end = Back(30, 1);
            Check(Near(end.PeakIn(.05, .4), full) && end.PeakIn(.53, 1) == 0, "one that goes on past the end of the hole is in its middle there");
            Heard start = Back(1, 1.5);
            Check(Near(start.PeakIn(.1, .9), full) && start.PeakIn(1.08, 1.5) == 0, "and one from before the hole ends with its start");

            var late = new SegmentData();
            late.Hears(1, 1, SoundChange.Starts, Announcer);
            Heard waiting = new Heard(HoleWith(late), _ => null) { Replay = At(4, -1) };
            waiting.Until(1.5);
            Check(waiting.Counts.Late == 0, "one that is still to come isn't late");
            waiting.Until(2.5);
            waiting.Shelf.Put(waiting.Plan.All[0].Copy, Noise.Clip(Noise.Tone(2)));
            waiting.Until(3.5);
            Check(waiting.PeakIn(0, 2.5) == 0 && waiting.PeakIn(2.6, 2.9) > .2 && waiting.PeakIn(3.03, 3.5) == 0 && waiting.Counts.Late == 1 && waiting.Counts.Played == 1, "one whose copy comes late comes in then");

            var far = new SegmentData();
            far.Hears(1, 20, SoundChange.Starts, Announcer);
            Heard longest = new Heard(HoleWith(far), _ => Noise.Clip(Noise.Tone(10))) { Replay = At(31, -4) }.Until(3);
            Check(longest.PeakIn(0, .23) == 0 && Near(longest.PeakIn(.3, .5), full) && Near(longest.PeakIn(2, 2.7), full) && longest.PeakIn(2.78, 3) == 0, "a long one is heard from its end to its beginning");

            // Their copies come before they are due, and nobody waits for that.
            var due = new SegmentData();
            for (int i = 0; i < 10; i++)
                due.Hears(i + 1, 20 + .5 * i, SoundChange.Starts, Announcer);
            Heard early = new Heard(HoleWith(due), _ => null) { Replay = wall => wall < 6 ? (31 - wall, -1) : (5 - (wall - 6), -1) };
            early.Until(5.2);
            foreach (PlannedSound one in early.Plan.All)
                early.Shelf.Put(one.Copy, Noise.Clip(Noise.Tone(.2)));
            early.Until(7);
            Check(early.Counts.Late == 0 && early.Counts.Faint == 0 && early.Counts.Played == 0, $"what never became due isn't counted: {early.Counts.Late}, {early.Counts.Faint}, {early.Counts.Played}");
            Heard inside = new Heard(HoleWith(due), _ => Noise.Clip(Noise.Tone(2))) { Replay = wall => wall < 1 ? (40 - wall, -1) : (23 - wall, -1) }.Until(4);
            Check(inside.Counts.Late == 0 && inside.Counts.Played > 1, $"nor is one late whose middle somebody jumps into: {inside.Counts.Late}");
            Heard never = new Heard(HoleWith(due), _ => null) { Replay = At(31, -1) }.Until(12);
            Check(never.Counts.Late == 10, $"and what never had a copy is: {never.Counts.Late}");

            // A file made by hand.
            var many = new SegmentData();
            for (int i = 0; i < 5000; i++)
                many.Hears(i + 1, 5, SoundChange.Starts, Announcer);
            many.Hears(6000, 3, SoundChange.Starts, "event:/SFX/Announcer/Alone");
            Heard crowd = new Heard(HoleWith(many), key => Noise.Clip(Noise.Tone(.5))) { Replay = At(7, -1) };
            var watch = Stopwatch.StartNew();
            crowd.Until(4.5);
            Check(crowd.Counts.Played <= 4001 && crowd.PeakIn(1.6, 1.9) > .2 && watch.ElapsedMilliseconds < 3000 && crowd.Counts.Crowded + crowd.Counts.Played == 5001, $"thousands at once are cut down to what can be done in time, and don't keep out what comes after them: {crowd.Counts.Played}, {crowd.Counts.Crowded}, {watch.ElapsedMilliseconds} ms");
            Check(crowd.PeakIn(3.6, 3.95) > .1, "which is heard");
        }

        private static void SoundsAroundTheCamera()
        {
            // A cart that drives from the left to the right, past whoever looks at it, with a horn 1 m in front of its middle.
            var data = new SegmentData();
            data.Comes(7, 0, EntityKind.Spawned);
            for (int i = 0; i <= 200; i++)
                data.Poses.Add(new PoseSample { Id = 7, Time = Ticks.From(.1 * i), P = new Vector3(-10 + .1f * i, 0, 4), R = Quaternion.identity });
            const string Horn = "event:/SFX/Golf Cart/Car Horn";
            data.Hears(1, 5, SoundChange.Starts, Horn);
            data.HearsAt(1, 5, 0, 7);
            data.Hears(2, 30, SoundChange.Starts, Horn);
            data.HearsAt(2, 30, 6);
            data.Hears(3, 60, SoundChange.Starts, Horn);
            data.HearsAt(3, 60, 6, 99);
            data.Hears(4, 61, SoundChange.Starts, Horn);
            data.HearsAt(4, 61, float.NaN);
            data.Hears(5, 62, SoundChange.Starts, Horn);
            data.Hears(6, 80, SoundChange.Starts, "event:/SFX/Projectile/Bullet whizz");
            data.HearsAt(6, 80, 0, SoundPlaceSample.OnCamera);
            HoleTimeline hole = HoleWith(data);
            SoundClip tone = Noise.Clip(Noise.Tone(10));
            Heard Watch(double from, double to, Action<SoundMixer, double> ear = null)
            {
                var heard = new Heard(hole, _ => tone) { Replay = wall => (from + wall, 1) };
                heard.Each = wall => { if (ear != null) ear(heard.Mixer, wall); else heard.Mixer.Ear(Vector3.zero, Quaternion.identity, true); };
                return heard.Until(to - from);
            }

            Heard passing = Watch(4.9, 15.1);
            Check(passing.PeakIn(.2, .5) > 3 * passing.PeakIn(.2, .5, true) && passing.PeakIn(9.7, 10, true) > 3 * passing.PeakIn(9.7, 10), "a horn on a cart goes from the left to the right with it");
            Check(Roughest(passing.Left) < .04 && Roughest(passing.Right) < .04, "without a click on the way");

            Vector3 place = new Vector3(6, 2, -3);
            Heard ahead = Watch(29.9, 31), left = Watch(29.9, 31, (m, _) => m.Ear(new Vector3(6, 2, -20), Turned(-90), true)), near = Watch(29.9, 31, (m, _) => m.Ear(place, Quaternion.identity, true)), far = Watch(29.9, 31, (m, _) => m.Ear(place + new Vector3(0, 0, 75), Quaternion.identity, true));
            Check(ahead.PeakIn(.5, 1, true) > ahead.PeakIn(.5, 1) && left.PeakIn(.5, 1, true) > 3 * left.PeakIn(.5, 1), "turning the camera turns the sound");
            Check(near.PeakIn(.5, 1) > .28 && far.PeakIn(.5, 1) < .3 * near.PeakIn(.5, 1) && far.PeakIn(.5, 1) > .01, "and it is quieter from far away");

            Check(Watch(59.9, 61.9).Begins(0) < 0 && Watch(61.9, 63).Begins(0) < 0, "a sound on something that isn't known, one that is nowhere and one whose place wasn't saved are silent");
            Heard own = Watch(79.9, 80.6), others = Watch(79.9, 80.6, (m, wall) => m.Ear(Vector3.zero, Quaternion.identity, wall > .4));
            Check(own.PeakIn(.2, .6) > .2 && others.PeakIn(0, .35) == 0 && others.PeakIn(.5, .6) > .2, "what only the player heard is heard in their own view, wherever the camera is");
        }

        private static Quaternion Turned(double degrees)
        {
            double half = degrees * Math.PI / 360;
            return new Quaternion(0, (float)Math.Sin(half), 0, (float)Math.Cos(half));
        }

        private static void ManySoundsAtOnce()
        {
            // Each a little quieter than the one before, and all of them at the camera.
            var data = new SegmentData();
            for (int i = 0; i < 60; i++)
            {
                data.Hears(i + 1, 1, SoundChange.Starts, "event:/SFX/Kind " + i);
                data.HearsAt(i + 1, 1, 0, SoundPlaceSample.OnCamera);
                data.Sets(i + 1, 1, SoundValueSample.Volume, 1 - .01f * i);
            }
            var hole = HoleWith(data);
            float Loud(CopyKey key) => .01f * (1 + int.Parse(key.About.Name.Split(' ')[1]) % 3 * .0001f);
            Heard heard = new Heard(hole, key => Noise.Clip(Enumerable.Repeat(Loud(key), 48000).ToArray())).Until(1.5);
            // It isn't quite at the camera.
            Gains here = PanLaw.Usual().At(new Vector3(0, 2, -3), 1) * PanLaw.Fall(0, 1, 150, 3.6056f);
            double wanted = Enumerable.Range(0, 32).Sum(i => .01 * (1 - .01 * i)) * (here.LL + here.RL) * SoundLevels.Usual.Overall;
            Check(heard.Counts.MostVoices == 32 && heard.Counts.MostGoing == 60 && heard.Counts.Played == 32, $"of 60 at once the 32 loudest are heard: {heard.Counts.Played}");
            Check(Math.Abs(heard.PeakIn(1.2, 1.4) / wanted - 1) < .01, $"and no others: {heard.PeakIn(1.2, 1.4):0.0000} next to {wanted:0.0000}");
            Check(heard.Until(2.5).Counts.Crowded == 28, "the rest is counted");

            // As one gets louder and another quieter, they change once.
            var taking = new SegmentData();
            for (int i = 0; i < 33; i++)
            {
                taking.Hears(i + 1, 1, SoundChange.Starts, "event:/SFX/Announcer/Kind " + i);
                for (int k = 0; k <= 40; k++)
                    taking.Sets(i + 1, 1 + .1 * k, SoundValueSample.Volume, i < 31 ? 1 : i == 31 ? .5f + .005f * k * (k % 2 * 2 - 1) : .5f + .3f * k / 40);
            }
            Heard turns = new Heard(HoleWith(taking), key => Noise.Clip(Enumerable.Repeat(.01f, 4 * 48000).ToArray())).Until(4.9);
            Check(turns.Counts.Played == 33 && turns.Counts.MostVoices == 32, $"two that are about as loud don't take turns: {turns.Counts.Played}");

            var absurd = new SegmentData();
            for (int i = 0; i < 40; i++)
            {
                absurd.Hears(i + 1, 1, SoundChange.Starts, "event:/SFX/Kind " + i);
                absurd.SoundPlaces.Add(new SoundPlaceSample { Id = i + 1, Time = Ticks.From(1), P = new Vector3(i % 3 == 0 ? float.MaxValue : i % 3 == 1 ? float.NegativeInfinity : 0, 0, 0), On = i % 5 });
                absurd.Sets(i + 1, 1, SoundValueSample.Volume, i % 2 == 0 ? float.MaxValue : float.NaN);
            }
            Heard loud = new Heard(HoleWith(absurd), _ => Noise.Clip(Noise.Tone(.5))).Until(2);
            Check(loud.Left.Concat(loud.Right).All(float.IsFinite) && loud.PeakIn(0, 2) <= 40 * 4 * 1.26 * .5 * SoundLevels.Usual.Overall, "whatever a file says, what comes out is a sound");

            var late = new SegmentData();
            late.Hears(1, 1, SoundChange.Starts, Announcer);
            Heard waiting = new Heard(HoleWith(late), _ => null);
            waiting.Until(1.5);
            Check(waiting.PeakIn(0, 1.5) == 0 && waiting.Counts.Late == 1 && waiting.Counts.Played == 0, "one whose copy isn't ready is silent and counted");
            waiting.Shelf.Put(waiting.Plan.All[0].Copy, Noise.Clip(Noise.Tone(2)));
            waiting.Until(2);
            Check(waiting.PeakIn(1.6, 1.9) > .2 && waiting.Counts.Played == 1, "and comes in once it is");
        }

        private static void SoundsOfAnotherHole()
        {
            var data = new SegmentData();
            data.Hears(1, 1, SoundChange.Starts, Announcer);
            Heard heard = new Heard(HoleWith(data), _ => Noise.Clip(Noise.Tone(5))).Until(2);
            Check(!heard.Mixer.IsOff((long)(102.0 * Stopwatch.Frequency)) && heard.PeakIn(1.5, 2) > .2, "while it plays, nothing is off");
            var next = new SegmentData();
            next.Hears(1, 3, SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(next);
            var counts = new SoundCounts();
            heard.Mixer.Play(hole, SoundPlan.Of(hole.Sounds, hole.Length, About), counts);
            Check(heard.Mixer.IsOff((long)(102.0 * Stopwatch.Frequency)), "another hole is known before the next sound is made");
            heard.Until(4);
            Check(heard.PeakIn(2.011, 2.99) == 0 && heard.PeakIn(3.1, 3.9) > .2 && counts.Played == 1 && Roughest(heard.Left) < .05, "the sounds of the hole before end with it");
            heard.Mixer.Play(null, null, null);
            heard.Until(5);
            Check(heard.PeakIn(4.011, 5) == 0 && !heard.Mixer.IsOff((long)(105.0 * Stopwatch.Frequency)), "without a hole it is silent");
        }

        private static void MixingIsCheap()
        {
            var data = new SegmentData();
            var noise = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                double at = i * .02;
                data.Hears(i + 1, at, SoundChange.Starts, "event:/SFX/Kind " + i % 12);
                data.HearsAt(i + 1, at, (float)noise.NextDouble() * 20 - 10);
            }
            var clips = Enumerable.Range(0, 12).Select(i => Noise.Clip(Noise.Engine().Take(60000).ToArray())).ToArray();
            HoleTimeline hole = HoleWith(data);
            foreach (double rate in new[] { 1, 4, .25, -1, -4 })
            {
                int hops = rate > 0 ? (int)Math.Min(3000, 3500 / rate) : (int)Math.Min(3000, 3500 / -rate);
                double from = rate > 0 ? 0 : 40;
                var heard = new Heard(hole, key => clips[int.Parse(key.About.Name.Split(' ')[1])]);
                // Every clip once, with its way at this speed.
                heard.Replay = At(from, rate);
                heard.Until(1);
                var hop = new float[2 * SoundMixer.Hop];
                GC.Collect();
                int collected = GC.CollectionCount(0);
                long used = GC.GetTotalMemory(false);
                var watch = Stopwatch.StartNew();
                double worst = 0;
                for (int i = 100; i < 100 + hops; i++)
                {
                    double before = watch.Elapsed.TotalMilliseconds;
                    heard.Mixer.Clock.Post((long)((100 + .01 * i) * Stopwatch.Frequency), Ticks.PerSecond * (from + rate * .01 * i), rate);
                    heard.Mixer.Render(hop, (long)((100.05 + .01 * i) * Stopwatch.Frequency), false);
                    worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds - before);
                }
                double each = watch.Elapsed.TotalMilliseconds / hops;
                Console.WriteLine($"      {heard.Counts.MostGoing} sounds at once at {rate}x: {each:0.00} ms for 10 ms of sound, {worst:0.0} at worst, {GC.CollectionCount(0) - collected} collections, {(GC.GetTotalMemory(false) - used) / 1000} KB");
                Check((heard.Counts.MostGoing > 55 || rate == .25) && each < 5, $"a busy hole is mixed far faster than it plays at {rate}x");
                Check(GC.CollectionCount(0) == collected, "and leaves nothing to clean up");
            }
        }

        private static void FeedingTheSpeakers()
        {
            var feed = new SoundFeed(4800, 480, 1440);
            void Fill()
            {
                while (feed.IsDue)
                    feed.Wrote();
            }
            feed.Look(0, 5);
            Fill();
            Check(feed.Written == 1440 && Math.Abs(feed.NextAt - 5.03) < 1e-9, "a few hops are kept ready, and it is known when they are played");
            feed.Look(500, 5 + 500 / 48000.0);
            Check(feed.Played == 500 && feed.IsDue && feed.Gaps == 0 && feed.Least == 940, "what was played is counted");

            // The place moves on in blocks of 512, and nobody looks right when it does.
            feed = new SoundFeed(48000, 480, 2880);
            var noise = new Random(1);
            double worst = 0;
            for (double now = 0; now < 30; now += .002 + .004 * noise.NextDouble())
            {
                feed.Look((int)((long)(now * 48000) / 512 * 512 % 48000), 100 + now);
                Fill();
                if (now > .2)
                    worst = Math.Max(worst, Math.Abs(feed.NextAt - 100 - feed.Written / 48000.0));
            }
            Check(feed.Gaps == 0 && Math.Abs(feed.Played - 30 * 48000) < 1200 && feed.WriteAt == feed.Written % 48000, "it goes round");
            Check(worst < .0025, $"when the next is played is known to a few milliseconds, although the engine only says it in blocks: {worst * 1000:0.0} ms");

            feed = new SoundFeed(4800, 480, 1440);
            feed.Look(0, 0);
            Fill();
            feed.Look(2000, 2000 / 48000.0);
            Check(feed.Gaps == 1 && feed.Written > feed.Played && feed.Written % 480 == 0, "coming too late is a gap");
            Fill();
            feed.Look(2100, (2100 + 2 * 4800) / 48000.0);
            Check(feed.Played == 2100 + 2 * 4800 && feed.Gaps == 2, "also when it went all the way around");
            // The engine stood still for a second.
            feed.Look(2150, (2150 + 2 * 4800) / 48000.0 + 1);
            Check(feed.Played >= 2150 + 2 * 4800 && Throws<ArgumentException>(() => new SoundFeed(1000, 480, 480)), "a buffer that is too small is refused");

            feed = new SoundFeed(48000, 480, 2880);
            feed.Look(0, 0);
            Fill();
            feed.Look(700, 700 / 48000.0);
            Fill();
            long before = feed.Written;
            int back = feed.TakeBack(512);
            Check(feed.Written == 1440 && back == (before - 1440) / 480, $"what isn't about to be heard is made again: {back} hops from {feed.Written}");
            Check(feed.TakeBack(5000) == 0 && feed.Written == 1440, "and nothing when all of it is");
        }

        private static void WhatIsCounted()
        {
            var data = new SegmentData();
            for (int i = 0; i < 40; i++)
            {
                data.Hears(i + 1, 1 + i * .1, SoundChange.Starts, i % 4 == 0 ? "event:/SFX/Bad" : i % 4 == 1 ? "event:/SFX/Slow" : "event:/SFX/Good");
                data.HearsAt(i + 1, 1 + i * .1, 0, SoundPlaceSample.OnCamera);
            }
            var heard = new Heard(HoleWith(data), key => key.About.Name.EndsWith("Good") ? Noise.Clip(Noise.Tone(.5)) : null);
            foreach (PlannedSound one in heard.Plan.All)
                if (one.Copy.About.Name.EndsWith("Bad"))
                    heard.Shelf.Fail(one.Copy);
            // Paused for a tenth of every half a second, and back to the start after eight.
            heard.Replay = wall => (wall % 8, wall % .5 < .4 ? 1 : 0);
            heard.Until(16);
            Check(heard.Mixer.Clock.Starts > 25 && heard.Counts.Played == 20 && heard.Counts.Late == 10, $"each sound counts once, however often it is played: {heard.Counts.Played} played, {heard.Counts.Late} without a copy, begun {heard.Mixer.Clock.Starts} times");

            // The time is that of the beginning of a frame, so one that takes longer isn't a jump.
            var frames = new Heard(HoleWith(data), key => Noise.Clip(Noise.Tone(.5))) { Frame = n => n % 50 == 49 ? .09 : 1 / 60.0 };
            Check(frames.Until(10).Mixer.Clock.Starts == 1, $"a slow frame is no jump: {frames.Mixer.Clock.Starts}");

            var many = new SegmentData();
            for (int i = 0; i < 5000; i++)
                many.Hears(i + 1, 1, SoundChange.Starts, "event:/SFX/Announcer/Kind");
            var crowd = new Heard(HoleWith(many), key => Noise.Clip(Noise.Tone(.5)));
            var watch = Stopwatch.StartNew();
            crowd.Until(3);
            Check(crowd.Counts.Played <= 1000 && crowd.Counts.Played + crowd.Counts.Crowded == 5000 && watch.ElapsedMilliseconds < 3000, $"thousands at once are cut down to what can be done in time: {crowd.Counts.Played}, {crowd.Counts.Crowded}, {watch.ElapsedMilliseconds} ms");

            var shelf = new ClipShelf();
            SoundClip same = Noise.Clip(new float[48000]);
            var about = new SoundAbout { Name = "event:/SFX/One" };
            for (int i = 0; i < 6; i++)
                shelf.Put(new CopyKey(about, Array.Empty<float>(), i), same);
            shelf.Fail(new CopyKey(about, Array.Empty<float>(), 9));
            Check(shelf.Count == 1 && shelf.Size == same.Bytes, "takes that share a clip take the room of one, and one that can't be copied takes none");
            var small = new ClipShelf(2 * same.Bytes);
            for (int i = 0; i < 3; i++)
                small.Put(new CopyKey(about, Array.Empty<float>(), i), same);
            for (int i = 3; i < 5; i++)
                small.Put(new CopyKey(about, Array.Empty<float>(), i), Noise.Clip(new float[48000]));
            Check(small.Count == 2 && small.Size == 2 * same.Bytes && small.Find(new CopyKey(about, Array.Empty<float>(), 4)) != null, $"and it goes with the last of them: {small.Count}");
        }

        private static void WhatIsTooLoud()
        {
            var limiter = new Limiter();
            float[] Hop(float loud, int number) => Enumerable.Range(0, 960).Select(i => loud * (float)Math.Sin((i / 2 + number * 480) * .05)).ToArray();
            float[] quiet = Hop(.9f, 0), kept = (float[])quiet.Clone();
            limiter.Go(quiet);
            Check(quiet.SequenceEqual(kept), "what isn't too loud isn't touched");
            var all = new List<float>();
            for (int i = 0; i < 100; i++)
            {
                float[] hop = Hop(i >= 10 && i < 20 ? 4 : .5f, i);
                limiter.Go(hop);
                all.AddRange(hop.Where((x, k) => k % 2 == 0));
            }
            Check(Peak(all) <= Limiter.Most, $"four times too loud is as loud as can be: {Peak(all):0.00}");
            Check(Peak(all.Skip(12 * 480).Take(8 * 480)) > .9, "and not quieter");
            double after = Peak(all.Skip(21 * 480).Take(480)), later = Peak(all.Skip(95 * 480));
            Check(after < .2 && Math.Abs(later - .5) < .001, $"what comes after it is as before within a second: {after:0.00}, {later:0.00}");
            Check(Roughest(all.Skip(25 * 480).ToList()) < .5 * .05 * 1.05, "without a step on the way");
            var broken = new[] { float.MaxValue, -float.MaxValue, 1, 1 };
            limiter.Go(broken);
            Check(Peak(broken) <= Limiter.Most, "however loud it is");
        }

        private static void WhatTheReportSays()
        {
            var report = new WatchReport("a", "b", "c");
            WatchedHole quiet = report.Begin(new HoleInfo { Name = "Quiet" }), loud = report.Begin(new HoleInfo { Name = "Loud" });
            Check(!report.Text().Contains("Sound"), "a replay without sounds says nothing of them");
            HoleSounds sounds = loud.Sounds;
            (sounds.All, sounds.Playable, sounds.Copies, sounds.FirstReady, sounds.WasFull) = (5865, 5600, 230, 1234.4, true);
            (sounds.Counts.Played, sounds.Counts.Late, sounds.Counts.Crowded, sounds.Counts.Faint, sounds.Counts.MostGoing, sounds.Counts.MostVoices) = (3000, 2, 3, 4, 40, 32);
            sounds.Kept = new Dictionary<string, int> { ["event:/Ambience/Wind"] = 1, ["event:/SFX/Golf Cart/Engine"] = 12 };
            var made = new SoundReport();
            made.Copied(2, .01);
            made.Copied(4, .05);
            made.Failed("event:/SFX/Gone", "It is silent.");
            for (int i = 0; i < 100; i++)
                made.Note("Something.");
            report.Sound = made.Lines;
            string text = report.Text();
            Check(text.Contains("  Sounds: 5,865, of which 5,600 can be played yet, with 230 copies. Ready for its first seconds after 1,234 ms, all of them never, but there was no room for some.\n"), "the report says what a hole has");
            Check(text.Contains("Played 3,000. No copy was there for 2 when they began, 3 had to give way to louder ones, 4 were out of hearing. At most 40 could be heard at once, and 32 were."), "what became of it");
            Check(text.Contains("For a later version: SFX/Golf Cart/Engine 12, Ambience/Wind 1.\n") && !text.Contains("Not in this version"), "and what isn't played yet, most first");
            Check(text.Contains("2 copies with 6 s of sound made in 0.1 s (100 times faster than they play, 50 ms at most), 1 failed.") && text.Contains("SFX/Gone can't be copied: It is silent.") && text.IndexOf("Something.") == text.LastIndexOf("Something."), "and how the copies were made, each note once");
            Check(quiet.Sounds.Lines().Count() == 0, "but nothing of a hole without any");
        }
    }
}
