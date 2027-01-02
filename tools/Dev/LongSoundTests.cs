using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>Sounds that go on by themselves in the hole's time: what is copied of them, and how they are heard.</summary>
    internal static partial class Tests
    {
        private static void LongSoundTests()
        {
            PartsOfLongSounds();
            LongSoundsAreHeard();
            SoundsThatChange();
            CopiesForOneSound();
            WaitingHoldsNoCopies();
            LongSoundsOfAFileMadeByHand();
        }

        private static Sound Sounding(SegmentData data, int id, string name, double from, double stop = -1, double over = -1, bool isCut = false, params (double At, float Value)[] intensity)
        {
            data.Hears(id, from, SoundChange.Starts, name);
            data.HearsAt(id, from, 0);
            foreach ((double at, float value) in intensity)
                data.Sets(id, at, _intensity, value);
            if (stop >= 0)
                data.Hears(id, stop, isCut ? SoundChange.IsCut : SoundChange.Stops);
            if (over >= 0)
                data.Hears(id, over, SoundChange.Over);
            return null;
        }

        private static string Told(PlannedSound part)
        {
            SoundScript script = part.Copy.Script;
            string In(double seconds) => seconds.ToString("0.##", CultureInfo.InvariantCulture);
            return $"{In(part.From / 1e4)}-{(part.Until == PlannedSound.WithCopy ? "" : In(part.Until / 1e4))} {(script.Of != null ? "own" : script.GoesRound ? "round" : "")}{In(script.From / 48000.0)}+{In(script.Length / 48000.0)}{(script.Stop < 0 ? "" : " stop " + In(script.Stop / 48000.0))}";
        }

        private static void PartsOfLongSounds()
        {
            string Parts(Action<SegmentData> made, double length = 60)
            {
                var data = new SegmentData();
                made(data);
                return string.Join("; ", Plan(data, length).All.Select(Told));
            }
            void Is(string wanted, string what, Action<SegmentData> made, double length = 60)
            {
                string now = Parts(made, length);
                Check(now == wanted, $"{what}: {now}");
            }
            Is("10-13 0+5; 13- 1.5+5 stop 1.5", "one that is told to end: what goes on, and its end", d => Sounding(d, 1, Stars, 10, 13, 13.4));
            Is("10-40 round0+10; 40- 1.5+5 stop 1.5", "a long one goes round", d => Sounding(d, 1, Stars, 10, 40, 40.4));
            Is("10-11 0+2", "one that is cut off has no end of its own", d => Sounding(d, 1, Stars, 10, 11, 11, true));
            Is("10-14 0+5", "nor has one that nobody told to end", d => Sounding(d, 1, Stars, 10, -1, 14));
            Is("50-60 round0+10", "nor one that outlasts the hole", d => Sounding(d, 1, Stars, 50));
            Is("10- 0+5.5 stop 0.5", "a short one is copied as it was", d => Sounding(d, 1, Stars, 10, 10.5, 10.9));
            Is("10-13 round0+10; 13- 1.5+5 stop 1.5; 20-28 round0+10; 28- 1.5+5 stop 1.5", "several share their copies", d => { Sounding(d, 1, Stars, 10, 13, 13.4); Sounding(d, 2, Stars, 20, 28, 28.3); });
            (double, float)[] changes = { (10, 0), (12, .8f) };
            Is("10- own0+13.1 stop 8", "one that changes has a copy for it alone", d => Sounding(d, 1, Engine, 10, 18, 18.5, false, changes));
            Is("10-27 own0+17.1; 27- own1+22.1 stop 18", "or several, one after the other", d => Sounding(d, 1, Engine, 10, 44, 44.5, false, changes));
            Is("10-18 round0+10", "its changes don't count when they're too small to hear", d => Sounding(d, 1, Engine, 10, 18, 18, true, (10, .5f), (12, .51f)));
            Is("", "one that was over before the hole isn't played", d => { d.Hears(1, 0, SoundChange.GoesOn, Stars, 5); d.Hears(1, 0, SoundChange.Over); });
            Is("-0.5-10 own0+10.6", "one that began before it has its changes from the start", d => { d.Hears(1, 0, SoundChange.GoesOn, Engine, .5); Sounding(d, 1, Engine, 0, 10, 10, true, changes.Select(c => (c.Item1 - 9, c.Item2)).ToArray()); }, 60);

            var many = new SegmentData();
            for (int i = 0; i < 20; i++)
                Sounding(many, i + 1, Stars, i, i + 3, i + 3.4);
            SoundPlan plan = Plan(many);
            Check(plan.Copies == 2 && plan.Playable == 20 && plan.All.Count == 40 && plan.Own.Count == 0 && plan.All.Zip(plan.All.Skip(1), (a, b) => a.From <= b.From).All(x => x), $"twenty alike need two copies: {plan.Copies}");
            Check(plan.All.GroupBy(s => s.Outcome).Count() == 20, "and count once each");
            var views = new SegmentData();
            string[] names = { Charging, "event:/SFX/Projectile/Homing Incoming", "event:/Ambience/Underwater", Stars };
            for (int i = 0; i < names.Length; i++)
                Sounding(views, i + 1, names[i], 1, 9, 9, true);
            Check(Plan(views).All.Where(s => s.OnlyOwn).Select(s => s.Copy.About.Name).OrderBy(n => n).SequenceEqual(names.Take(3).OrderBy(n => n)), "charging, being aimed at and being under water are only heard in the own view");
        }

        /// <summary>What the engine would copy: a tone of 300 Hz, or up to twice that with the setting, that fades out in a fifth of a second once it's told to end.</summary>
        private static SoundClip Humming(CopyKey key)
        {
            SoundScript script = key.Script;
            var left = new float[script.Length];
            double angle = 0;
            for (int i = 0; i < script.From + script.Length; i++)
            {
                float setting = key.About.Settings.Length == 0 ? 0 : script.Of == null ? key.Values[0] : script.ValueAt(key.About.Settings[0], i);
                angle += 2 * Math.PI * 300 * (1 + setting) / SoundClip.Rate;
                double fade = script.Stop < 0 || i < script.Stop ? 1 : Math.Max(0, 1 - (i - script.Stop) / 9600.0);
                if (i >= script.From)
                    left[i - script.From] = (float)(.4 * fade * Math.Sin(angle));
            }
            if (script.Stop >= 0)
                Array.Resize(ref left, Math.Min(left.Length, script.Stop + 9600 - script.From));
            var right = (float[])left.Clone();
            return script.GoesRound ? SoundClip.GoingRound(left, right) : new SoundClip(left, right);
        }

        private static double LoudAt(Heard heard, double wall, double wide = .05)
        {
            int from = (int)((wall - wide / 2) * SoundClip.Rate), count = (int)(wide * SoundClip.Rate);
            return Math.Sqrt(heard.Left.Skip(from).Take(count).Average(x => (double)x * x));
        }

        private static double PitchAt(Heard heard, double wall) => Pitch(heard.Left.ToArray(), (int)((wall - .1) * SoundClip.Rate), (int)(.2 * SoundClip.Rate));

        private static void LongSoundsAreHeard()
        {
            SegmentData Long(double from, double stop, bool isCut = false)
            {
                var data = new SegmentData();
                Sounding(data, 1, Charging, from, stop, isCut ? stop : stop + .2, isCut);
                return data;
            }
            foreach (double rate in new[] { 1, 2, 4, .5, -1, -2, -4, -.5 })
            {
                // It goes round, and is heard from before it begins until after it's over, or the other way around.
                double start = rate > 0 ? 9 : 42, walls = 33 / Math.Abs(rate);
                Heard heard = new Heard(HoleWith(Long(10, 40)), Humming) { Replay = At(start, rate) }.Until(walls);
                double Wall(double time) => (time - start) / rate;
                double level = LoudAt(heard, Wall(20));
                double[] all = Enumerable.Range(0, 280).Select(i => LoudAt(heard, Wall(11 + i * .1), .02)).ToArray();
                Check(level > .1 && all.Min() > .8 * level && all.Max() < 1.2 * level, $"at {rate}x it is as loud all the time: {all.Min() / level:0.00} to {all.Max() / level:0.00}");
                Check(Enumerable.Range(0, 7).All(i => Math.Abs(PitchAt(heard, Wall(12 + 4 * i)) - 300) < 4), $"and as high: {PitchAt(heard, Wall(24)):0.0}");
                Check(LoudAt(heard, Wall(9.8), .02) < .01 * level && LoudAt(heard, Wall(40.3), .02) < .01 * level, $"it is silent before and after: {LoudAt(heard, Wall(9.8), .02):0.0000} {LoudAt(heard, Wall(40.3), .02):0.0000}");
                double half = LoudAt(heard, Wall(40.1), .01);
                Check(half > .3 * level && half < .8 * level, $"its own end is heard: {half / level:0.00}");
                double[] seam = Enumerable.Range(-5, 11).Select(i => LoudAt(heard, Wall(40) + i * .01, .01)).ToArray();
                // Two tones that aren't in step can be against each other for these 20 ms, but not for longer.
                double longest = Enumerable.Range(-3, 6).Min(i => LoudAt(heard, Wall(40 + i * .02), Math.Max(.1 / Math.Abs(rate), .03)));
                Check(seam.Max() < 1.35 * level && longest > .4 * level, $"and takes over without a gap at {rate}x: {longest / level:0.00} to {seam.Max() / level:0.00}");
                Check(heard.Counts.Played == 1 && heard.Counts.Late == 0, $"it counts once: {heard.Counts.Played}");
            }
            // Into the middle of it, and out again.
            Heard jump = new Heard(HoleWith(Long(10, 50)), Humming) { Replay = wall => wall < 1 ? (2 + wall, 1) : wall < 2 ? (45 + wall, 1) : wall < 3 ? (48 - wall, -1) : (55 + wall, 1) }.Until(4);
            Check(LoudAt(jump, .5) == 0 && LoudAt(jump, 1.1) > .1 && LoudAt(jump, 1.9) > .1 && LoudAt(jump, 2.1) > .1 && LoudAt(jump, 2.9) > .1 && LoudAt(jump, 3.2) < 1e-4, $"a jump into one that began long before is heard at once, in both directions: {LoudAt(jump, 1.1):0.00} {LoudAt(jump, 2.1):0.00} {LoudAt(jump, 3.2):0.0000}");
            Heard cut = new Heard(HoleWith(Long(1, 3, true)), Humming).Until(3.5);
            Check(LoudAt(cut, 2.97, .02) > .1 && LoudAt(cut, 3.04, .02) < 1e-3, "one that was cut off is over at once");
            var three = new SegmentData();
            foreach (int i in new[] { 1, 2, 3 })
                Sounding(three, i, Charging, i * .5, 20 + i * .5, 20.2 + i * .5);
            Heard together = new Heard(HoleWith(three), Humming).Until(3);
            Check(together.Counts.MostVoices == 3, "several go on at once");
            // A view that isn't the player's own.
            var others = new Heard(HoleWith(Long(1, 9)), Humming);
            others.Mixer.Ear(Vector3.zero, Quaternion.identity, false);
            others.Until(3);
            Check(LoudAt(others, 2) == 0, "charging isn't heard in other views");
            others.Mixer.Ear(Vector3.zero, Quaternion.identity, true);
            others.Until(4);
            Check(LoudAt(others, 3.5) > .1, "and is once it's the own view");
        }

        private static void SoundsThatChange()
        {
            // Faster and faster for 50 s: three copies, one after the other.
            var data = new SegmentData();
            Sounding(data, 1, Engine, 10, 60, 60.2, false, Enumerable.Range(0, 501).Select(i => (10 + i * .1, i / 500f)).ToArray());
            HoleTimeline hole = HoleWith(data);
            foreach (double rate in new[] { 1, 4, -1, -4 })
            {
                double start = rate > 0 ? 9.5 : 61;
                Heard heard = new Heard(hole, Humming) { Replay = At(start, rate) }.Until(51.5 / Math.Abs(rate));
                double Wall(double time) => (time - start) / rate;
                double worst = Enumerable.Range(0, 48).Max(i => Math.Abs(PitchAt(heard, Wall(11 + i)) / (300 * (1 + (1 + i - .05) / 50)) - 1));
                Check(worst < (Math.Abs(rate) == 1 ? .01 : .02), $"at {rate}x its tone is as high as it was then: {worst:0.0000} off");
                double level = LoudAt(heard, Wall(20), .02);
                double[] all = Enumerable.Range(0, 490).Select(i => LoudAt(heard, Wall(10.5 + i * .1), .02)).ToArray();
                // Two tones that aren't in step are laid over each other there.
                Check(all.Count(x => x < .6 * level || x > 1.5 * level) <= 4 && all.Max() < 1.6 * level, $"and it is there all the time: {all.Min() / level:0.00} to {all.Max() / level:0.00}");
            }
            Heard loud = new Heard(hole, Humming);
            Check(loud.Plan.All.Count == 3 && loud.Plan.Own.Count == 3 && loud.Plan.Playable == 1, "three copies");
        }

        private static void CopiesForOneSound()
        {
            // A ride every 100 s, and a sound that many share at the very end.
            var data = new SegmentData();
            for (int i = 0; i < 10; i++)
                Sounding(data, i + 1, Engine, 10 + i * 100, 20 + i * 100, 20.5 + i * 100, false, (10 + i * 100, 0), (15 + i * 100, 1));
            Sounding(data, 20, Stars, 1100, 1103, 1103.5);
            SoundPlan plan = Plan(data, 1200);
            var big = new SoundClip(new float[480000], new float[480000]);
            long room = 5 * big.Bytes / 2;
            var shelf = new ClipShelf(room);
            var small = new SoundClip(new float[480], new float[480]);
            List<int> Fill()
            {
                var made = new List<int>();
                for (CopyKey next = shelf.Next(); next != null && made.Count < 50; next = shelf.Next())
                {
                    made.Add(next.Script.Of == null ? -1 : next.Script.Begin / Ticks.PerSecond);
                    shelf.Put(next, next.Script.Of == null ? small : new SoundClip(new float[480000], new float[480000]));
                }
                return made;
            }
            shelf.Want(plan);
            List<int> first = Fill();
            Check(first.SequenceEqual(new[] { 10, -1, -1, 110 }), "what comes soon is copied first, then what many share, then what comes in two minutes: " + string.Join(" ", first));
            shelf.At(Ticks.From(300));
            List<int> later = Fill();
            Check(later.SequenceEqual(new[] { 310, 410 }) && shelf.Size <= room, "later the next ones take the place of those that are over: " + string.Join(" ", later));
            shelf.GoTo(Ticks.From(600), true);
            List<int> back = Fill();
            Check(back.SequenceEqual(new[] { 510 }), "in reverse what comes before: " + string.Join(" ", back));
            shelf.GoTo(Ticks.From(15), false);
            Check(Fill().Contains(10), "after a jump what is there");
            JumpBackOnAFullShelf();
            var tight = new ClipShelf(big.Bytes * 3 / 2);
            tight.Want(plan);
            int asked = 0;
            for (CopyKey next = tight.Next(); next != null && asked < 20; next = tight.Next(), asked++)
                tight.Put(next, next.Script.Of == null ? small : new SoundClip(new float[480000], new float[480000]));
            Check(asked == 4 && tight.IsFull, $"without room for the next one nobody tries again and again: {asked}");
            tight.At(Ticks.From(100));
            Check(tight.Next()?.Script.Begin == Ticks.From(110), "until the replay has gone on");
        }

        /// <summary>Carts full of people take all the room for the next two minutes. After a jump back what is heard there goes first.</summary>
        private static void JumpBackOnAFullShelf()
        {
            foreach (bool backward in new[] { false, true })
            {
                // A ride begins every 10 s and is heard for 10 s.
                var data = new SegmentData();
                for (int i = 0; i < 30; i++)
                    Sounding(data, i + 1, Engine, 5 + i * 10, 15 + i * 10, 15.5 + i * 10, false, (5 + i * 10, 0), (10 + i * 10, 1));
                SoundPlan plan = Plan(data, 320);
                var shelf = new ClipShelf(new SoundClip(new float[480000], new float[480000]).Bytes * 9 / 2);
                shelf.Want(plan);
                int asked = 0;
                string There(double from, double to)
                {
                    for (CopyKey next = shelf.Next(); next != null && asked < 500; next = shelf.Next(), asked++)
                        shelf.Put(next, new SoundClip(new float[480000], new float[480000]));
                    return string.Join(" ", plan.Own.Where(one => one.From < Ticks.From(to) && one.Latest > Ticks.From(from)).Select(one => shelf.Find(one.Copy) != null ? "yes" : "no"));
                }
                int at = backward ? 120 : 200, back = backward ? 180 : 140;
                shelf.GoTo(Ticks.From(at), backward);
                string before = There(at - 1, at + 1);
                shelf.GoTo(Ticks.From(back), backward);
                string after = backward ? There(back - 15, back + 1) : There(back - 1, back + 15);
                Check(before.Contains("yes") && !before.Contains("no") && !after.Contains("no"), $"after a jump back on a full shelf what is heard there is copied before what comes much later, {(backward ? "in reverse" : "forward")}: {before}, then {after}");
                for (int i = 0; i < 60; i++)
                {
                    shelf.At(Ticks.From(back + (backward ? -i : i)));
                    string now = There(back + (backward ? -i : i) - .1, back + (backward ? -i : i) + .1);
                    Check(!now.Contains("no"), $"and so is all that comes, at {i} s: {now}");
                }
                Check(asked < 60, $"without copying the same again and again: {asked}");

                // One for later can be in the making while the replay goes back.
                shelf = new ClipShelf(new SoundClip(new float[480000], new float[480000]).Bytes * 9 / 2);
                shelf.Want(plan);
                shelf.GoTo(Ticks.From(at), backward);
                for (int i = 0; i < 4; i++)
                    shelf.Put(shelf.Next(), new SoundClip(new float[480000], new float[480000]));
                CopyKey late = shelf.Next();
                shelf.GoTo(Ticks.From(back), backward);
                shelf.Put(late, new SoundClip(new float[480000], new float[480000]));
                after = backward ? There(back - 15, back + 1) : There(back - 1, back + 15);
                Check(late != null && after.Contains("yes") && !after.Contains("no"), $"also when one for later was in the making: {after}");
            }
        }

        /// <summary>In reverse all that began earlier waits for its turn. Until then it holds no copy, as the shelf couldn't get rid of it.</summary>
        private static void WaitingHoldsNoCopies()
        {
            var data = new SegmentData();
            for (int i = 0; i < 50; i++)
                Sounding(data, i + 1, Engine, i * 20, i * 20 + 19, i * 20 + 19, true, (i * 20, 0), (i * 20 + 10, 1));
            SoundPlan plan = Plan(data, 1000);
            const int Length = 48000;
            var shelf = new ClipShelf(12 * new SoundClip(new float[Length], new float[Length]).Bytes);
            var mixer = new SoundMixer(shelf);
            mixer.Play(HoleWith(data, 1000), plan, null);
            shelf.Want(plan);
            var all = new List<WeakReference>();
            var hop = new float[960];
            int n = 0;
            void Fill()
            {
                for (CopyKey next = shelf.Next(); next != null; next = shelf.Next())
                {
                    var clip = new SoundClip(new float[Length], new float[Length]);
                    all.Add(new WeakReference(clip));
                    shelf.Put(next, clip);
                }
            }
            void At(double time, double rate)
            {
                shelf.At(Ticks.From(time));
                Fill();
                long stamp = (long)((100 + n++ * .01) * Stopwatch.Frequency);
                mixer.Clock.Post(stamp, Ticks.PerSecond * time, rate);
                mixer.Render(hop, stamp, false);
            }
            // Those of the beginning are there already when the replay jumps to its end and turns.
            for (int i = 0; i < 300; i += 10)
                At(i, 1);
            shelf.GoTo(Ticks.From(995), true);
            int most = 0;
            for (double time = 995; time > 5; time -= .08)
            {
                At(time, -8);
                if (n % 500 != 0)
                    continue;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                most = Math.Max(most, all.Count(one => one.IsAlive));
            }
            Check(all.Count >= 50 && most <= 14, $"of {all.Count} copies no more than {most} are kept at once, where there is room for 12");
        }

        private static void LongSoundsOfAFileMadeByHand()
        {
            var random = new System.Random(3);
            var data = new SegmentData();
            float[] odd = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -1, 0, 1e-40f };
            string[] names = { Engine, Stars, Charging, "snapshot:/underwater", "event:/SFX/Projectile/Homing Incoming" };
            for (int i = 0; i < 9000; i++)
            {
                double from = random.NextDouble() * 7000;
                data.Hears(i + 1, from, random.Next(4) == 0 ? SoundChange.GoesOn : SoundChange.Starts, names[i % names.Length], random.Next(5) == 0 ? 200000 : random.NextDouble() * 9);
                for (int k = 0; k < 5; k++)
                    data.Sets(i + 1, from + k * random.NextDouble() * 900, _intensity, odd[random.Next(odd.Length)]);
                if (random.Next(3) == 0)
                    data.Hears(i + 1, from + random.NextDouble() * 9 - 2, random.Next(2) == 0 ? SoundChange.Stops : SoundChange.IsCut);
            }
            var watch = Stopwatch.StartNew();
            HoleTimeline hole = HoleWith(data, 7200);
            long built = watch.ElapsedMilliseconds;
            SoundPlan plan = SoundPlan.Of(hole.Sounds, hole.Length, About);
            Check(watch.ElapsedMilliseconds - built < 1000 && plan.Own.Count <= 4000 && plan.Kept.Count > 0, $"thousands that last for hours are planned in {watch.ElapsedMilliseconds - built} ms, {plan.All.Count} parts, {plan.Own.Count} for one alone");
            Check(plan.All.All(s => s.Copy.Script == null || s.Copy.Script.Length > 0 && s.Copy.Script.From >= 0 && s.Copy.Script.From + s.Copy.Script.Length <= 30 * 48000) && plan.Own.All(s => !float.IsNaN(s.Copy.Script.ValueAt(s.Copy.About.Settings[0], 100))), "no copy is longer than half a minute, and every setting is one that the sound can have");
            var clip = new SoundClip(new float[] { .1f, .1f }, new float[] { .1f, .1f });
            foreach (double rate in new[] { 1, -4 })
            {
                Heard heard = new Heard(hole, key => clip) { Replay = At(3000, rate) };
                watch.Restart();
                heard.Until(2);
                Check(watch.ElapsedMilliseconds < 4000 && heard.Left.All(x => !float.IsNaN(x) && Math.Abs(x) <= 1), $"and heard at {rate}x: {watch.ElapsedMilliseconds} ms for 2 s");
            }
        }
    }
}
