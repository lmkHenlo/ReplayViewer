using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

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
    }
}
