using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>What the recording of carts, items and hazards does without the game: names, turns and what is worth saving.</summary>
    internal static partial class Tests
    {
        private static void RigTests()
        {
            Paths();
            Keys();
            MaterialWords();
            Shares();
            UnevenShares();
            ParticleChecks();
            HeldParticles();
            ValueChecks();
            IdleLoop();
            LinesThatFit();
            Restarts();
            FinishedLines();
            Animated();
            EvenOnlyForRigs();
            BusyHoles();
        }

        // Names

        private static void Paths()
        {
            Check(NodePath.Hash("Pivot/Blades") != NodePath.Hash("Pivot/Blades#1"), "parts with the same name stay apart");
            Check(NodePath.Hash("") == 0 && NodePath.Hash(null) == 0, "the whole thing is node 0");
            Check(NodePath.Hash("Pivot/Blades") == 0x79DB9AD3 && NodePath.Hash("Mesh") == 0x07E055DC, "a path has the same number in every version: "
                  + $"{NodePath.Hash("Pivot/Blades"):X8} {NodePath.Hash("Mesh"):X8}");
            Check(NodePath.Below("", "Pivot", 0) == "Pivot" && NodePath.Below("Pivot", "Blades", 0) == "Pivot/Blades" && NodePath.Below("Pivot", "Blades", 2) == "Pivot/Blades#2", "a path goes down name by name");
            Check(NodePath.Plain("Wall Forest(Clone)") == "Wall Forest" && NodePath.Plain("Mesh") == "Mesh" && NodePath.Plain("(Clone) of it") == "(Clone) of it"
                  && NodePath.Plain("Twice(Clone)(Clone)") == "Twice" && NodePath.Plain(null) == "", "a copy is called what its model is");
            for (uint taken = 0; taken <= PlayerNodes.Bones; taken++)
                Check(NodePath.Unreserved(taken) > PlayerNodes.Bones, $"no part gets number {taken}, which means something else");
            Check(NodePath.Unreserved(PlayerNodes.Bones + 1) == PlayerNodes.Bones + 1 && NodePath.Unreserved(uint.MaxValue) == uint.MaxValue, "all others keep theirs");
        }

        private static void Keys()
        {
            string cart = ThingKey.Spawned("Golf Cart(Clone)", 0xf7fa6e50), low = ThingKey.Spawned("Tee", 0xab);
            Check(cart == "Golf Cart#f7fa6e50" && low == "Tee#000000ab", "a spawned thing's key is its name and its prefab: " + cart);
            Check(ThingKey.ReadSpawned(cart, out string name, out uint asset) && name == "Golf Cart" && asset == 0xf7fa6e50, "and can be read again");
            Check(ThingKey.ReadSpawned("Odd #1 thing#0000000a", out name, out asset) && name == "Odd #1 thing" && asset == 10, "whatever is in the name");
            Check(ThingKey.Spawned("Wall", 544779897) != ThingKey.Spawned("Wall", 2514588724), "two prefabs of one name stay apart");

            string box = ThingKey.Level("Course item spawner(Clone)", 0x1234567858585858UL);
            Check(box == "n:1482184792 Course item spawner", "a level object's key has only the half of its number that is the same offline: " + box);
            Check(ThingKey.ReadLevel(box, out uint number, out name) && number == 0x58585858 && name == "Course item spawner", "and can be read again");
            string pendulum = ThingKey.Made("Pendulum hazard(Clone)", 41);
            Check(pendulum == "s:41 Pendulum hazard" && ThingKey.ReadMade(pendulum, out number, out name) && number == 41 && name == "Pendulum hazard", "one made by a spawner has its number: " + pendulum);

            Check(ThingKey.Held(true, "Railgun") == "R:Railgun" && ThingKey.Held(false, "FireballLeft") == "L:FireballLeft", "a held item has its hand");
            Check(ThingKey.ReadHeld("L:FireballLeft", out bool right, out string type) && !right && type == "FireballLeft" && ThingKey.ReadHeld("R:Wall", out right, out type) && right && type == "Wall", "and can be read again");

            Check(ThingKey.NameOf(ThingKey.HitTee) == "HitTee" && !Enum.GetNames(typeof(ThrownUsedItemType)).Contains(ThingKey.HitTee), "a tee that flies off has a name that no thrown item has");

            string cheer = ThingKey.Celebration("0123abcd");
            Check(cheer == "celebration:0123abcd" && ThingKey.ReadCelebration(cheer, out string cosmetic) && cosmetic == "0123abcd" && ThingKey.NameOf(cheer) == "celebration", "an effect for holing out has the cosmetic in its key");
            Check(!ThingKey.ReadCelebration("celebration:", out _) && !ThingKey.ReadCelebration("BasicHoleWinEnd", out _) && !ThingKey.ReadCelebration(null, out _), "and no other effect is one");

            foreach (string odd in new[] { null, "", "#", "n:", "n:x y", "s:-1 a", "R:", "Ball", "x#12", "x#1234567g", "n:99999999999 far", "ice" })
                Check(!ThingKey.ReadSpawned(odd, out _, out _) && !ThingKey.ReadLevel(odd, out _, out _) && !ThingKey.ReadMade(odd, out _, out _) && !ThingKey.ReadHeld(odd, out _, out _), $"\"{odd}\" is none of them");
            Check(!ThingKey.ReadLevel(pendulum, out _, out _) && !ThingKey.ReadMade(box, out _, out _), "one kind isn't taken for another");
            Check(ThingKey.NameOf(cart) == "Golf Cart" && ThingKey.NameOf(box) == "Course item spawner" && ThingKey.NameOf(pendulum) == "Pendulum hazard" && ThingKey.NameOf("R:Railgun") == "Railgun"
                  && ThingKey.NameOf("GolfCartLid") == "GolfCartLid" && ThingKey.NameOf(ThingKey.Ice) == "ice" && ThingKey.NameOf(null) == "", "each key says what to call the thing");
        }

        private static void MaterialWords()
        {
            Check(MaterialNames.Plain("Golf_Cart (Instance)") == "Golf_Cart" && MaterialNames.Plain("Golf_Cart (instance)") == "Golf_Cart"
                  && MaterialNames.Plain("Golf_Cart (instance) (Instance)") == "Golf_Cart" && MaterialNames.Plain("Glass (Clear)") == "Glass (Clear)" && MaterialNames.Plain(null) == "", "a material's own copy has the material's name");
            Check(MaterialNames.Join(new List<string> { "Eyes", "Eyebrows (Instance)" }) == "Eyes|Eyebrows" && MaterialNames.Join(new List<string> { "Mesh" }) == "Mesh"
                  && MaterialNames.Join(new List<string> { null, "B" }) == "|B" && MaterialNames.Join(new List<string>()) == "", "several are kept in order, a missing one too");
        }

        // Turns

        private struct Shared
        {
            internal int[] PerRig;
            internal int MostInOneFrame;
            internal bool TwiceInOneFrame;
        }

        /// <summary>Goes through frames of the same length and counts whose turn it was.</summary>
        private static Shared Run(FrameShare share, int rigs, double fps, double seconds)
        {
            var result = new Shared { PerRig = new int[rigs] };
            for (int frame = 0; frame < (int)Math.Round(fps * seconds); frame++)
            {
                (int first, int count) = share.Next(rigs, (float)(1 / fps));
                result.MostInOneFrame = Math.Max(result.MostInOneFrame, count);
                result.TwiceInOneFrame |= count > rigs;
                for (int i = 0; i < count; i++)
                    result.PerRig[(first + i) % rigs]++;
            }
            return result;
        }

        private static void Shares()
        {
            Shared s = Run(new FrameShare(30), rigs: 300, fps: 144, seconds: 10);
            Check(s.PerRig.All(n => n >= 297 && n <= 303) && s.MostInOneFrame <= 64, $"every object 30 times a second, evenly spread: {s.PerRig.Min()} to {s.PerRig.Max()}, {s.MostInOneFrame} in one frame");
            Shared slow = Run(new FrameShare(30), 300, fps: 25, seconds: 1);
            Check(slow.PerRig.All(n => n == 25), "at low frame rates, once a frame");
            Check(!s.TwiceInOneFrame && !slow.TwiceInOneFrame && !Run(new FrameShare(30), 3, fps: 7, seconds: 5).TwiceInOneFrame, "and never twice in one frame");
            s = Run(new FrameShare(30), 1, 144, 10);
            Check(s.PerRig[0] >= 299 && s.PerRig[0] <= 301 && s.MostInOneFrame == 1, "also when there is only one: " + s.PerRig[0]);
        }

        private static void UnevenShares()
        {
            var share = new FrameShare(30);
            Check(share.Next(0, 1) == (0, 0) && share.Next(-1, 1) == (0, 0), "nothing has no turn");
            share.Next(10, .01f);
            (int first, int count) = share.Next(10, 1);
            Check(count == 10 && first >= 0 && first < 10, "after a frame of a second each has one turn");
            Check(share.Next(10, 0).Count == 0 && share.Next(10, -5).Count == 0 && share.Next(10, float.NaN).Count == 0, "and no turns are owed, nor for a time that isn't one");

            // Things come and go between the frames: nobody waits long, and no turn is outside the list.
            var random = new Random(8);
            var list = new List<int>(Enumerable.Range(0, 40));
            var since = new Dictionary<int, double>();
            int next = 40;
            double worst = 0;
            bool right = true;
            for (int frame = 0; frame < 20000; frame++)
            {
                double dt = 1 / 144.0 * (.5 + random.NextDouble());
                foreach (int thing in list)
                    since[thing] = (since.TryGetValue(thing, out double t) ? t : 0) + dt;
                (first, count) = share.Next(list.Count, (float)dt);
                right &= list.Count == 0 ? count == 0 : first >= 0 && first < list.Count && count >= 0 && count <= list.Count;
                for (int i = 0; i < count; i++)
                    since[list[(first + i) % list.Count]] = 0;
                worst = Math.Max(worst, list.Count == 0 ? 0 : list.Max(thing => since[thing]));
                if (random.Next(20) == 0)
                    list.Add(next++);
                if (random.Next(20) == 0 && list.Count > 0)
                    list.RemoveAt(random.Next(list.Count));
            }
            Check(right, "turns stay inside a list that grows and shrinks");
            Check(worst < .1, $"and nobody is left out for long: {worst * 1000:F0} ms");
        }

        // Particles and shader values

        private static void ParticleChecks()
        {
            var state = new ParticleState();
            Check(state.Value == 0 && !state.Emitting && !state.Cleared && state.Starts == 0, "a system that never played is the standard");
            Check(!state.Visit(false, false, false, false, 0) && state.Value == 0, "and stays it");
            Check(state.Visit(true, true, false, true, .1f) && state.Value == (1 << 2 | 1) && state.Emitting && state.Starts == 1, "it starts");
            Check(!state.Visit(true, true, false, true, .5f) && !state.Visit(true, true, false, true, .02f), "one that loops goes back without starting again");
            Check(state.Visit(false, true, false, true, .1f) && state.Value == 1 << 2, "it stops, and what flies goes on");
            Check(!state.Visit(false, false, false, true, 0) && !state.Cleared, "until nothing is left, which isn't clearing");
            Check(state.Visit(true, true, false, false, .1f) && state.Starts == 2, "again");
            Check(!state.Visit(true, true, false, false, .9f) && state.Visit(true, true, false, false, .1f) && state.Starts == 3 && state.Emitting, "one that doesn't loop and goes back has started again");
            Check(state.Visit(false, false, false, false, 0) && state.Value == (3 << 2 | 2) && state.Cleared, "stopped and gone at once was cleared");
            Check(state.Visit(true, true, false, true, 0) && state.Value == (4 << 2 | 1), "the next start isn't cleared any more");
            Check(!state.Visit(false, false, true, true, 0) && state.Emitting && !state.Visit(true, true, false, true, .3f) && state.Starts == 4, "one that is only held while you can't see it hasn't stopped");
            state.SwitchOff();
            Check(state.Value == (4 << 2 | 1) && state.Visit(true, true, false, true, .5f) && state.Value == (5 << 2 | 1) && !state.Visit(true, true, false, true, .6f), "switched off and on again, it starts anew, once");
            state.SwitchOff();
            Check(state.Visit(false, false, false, true, 0) && state.Value == (5 << 2 | 2), "or doesn't, and what flew is gone");
            ParticleState read = ParticleState.Of(4 << 2 | 1);
            Check(read.Starts == 4 && read.Emitting && !read.Cleared && ParticleState.Of(2).Cleared, "the value can be read again");
        }

        /// <summary>The game pauses some while they are far from your camera or outside its view, from a hole's first moment on.</summary>
        private static void HeldParticles()
        {
            const int once = 1 << 2 | 1, twice = 2 << 2 | 1;
            var state = new ParticleState();
            Check(state.Visit(false, false, true, true, 0) && state.Value == once, "one that is paused when it is first seen counts as playing: " + state.Value);
            Check(!state.Visit(false, false, true, true, 0) && !state.Visit(true, true, false, true, .3f) && !state.Visit(false, false, true, true, 0) && state.Value == once, "and has no second start once it goes on");
            Check(state.Visit(false, true, false, true, 0) && state.Value == 1 << 2, "it stops like any other");
            Check(!state.Visit(false, false, true, true, 0) && state.Value == 1 << 2, "and pausing it after that starts nothing");
            state = new ParticleState();
            Check(state.Visit(false, false, true, false, 0) && !state.Visit(true, true, false, false, .4f) && state.Value == once && state.Visit(true, true, false, false, .1f) && state.Value == twice, "one that doesn't loop goes on too, and starts again when it goes back");

            state = new ParticleState();
            state.Visit(true, true, false, true, .1f);
            state.SwitchOff();
            Check(state.Visit(false, false, true, true, 0) && state.Value == twice, "switched off and on again while it is paused, it starts anew: " + state.Value);
            Check(!state.Visit(false, false, true, true, 0) && !state.Visit(true, true, false, true, .2f) && state.Value == twice, "once");
            state.Visit(false, true, false, true, 0);
            state.SwitchOff();
            Check(state.Visit(false, false, true, true, 0) && state.Value == (3 << 2 | 1), "also when it had stopped before");
        }

        private static void ValueChecks()
        {
            var gate = new ValueGate();
            Check(gate.Visit(Vector4.zero) && !gate.Visit(Vector4.zero), "a shader's value is always saved the first time, and then when it changes");
            Check(gate.Visit(new Vector4(0, 0, .002f, 0)) && !gate.Visit(new Vector4(0, 0, .002f, 0)), "in any of its parts");
            Check(!gate.Visit(new Vector4(0, 0, .0025f, 0)) && gate.Visit(new Vector4(0, 0, .0025f, 0)) && !gate.Visit(new Vector4(0, 0, .0025f, 0)), "a small change counts once it stays");
            Check(!gate.Visit(new Vector4(0, 0, .0026f, 0)) && !gate.Visit(new Vector4(0, 0, .0027f, 0)) && gate.Visit(new Vector4(0, 0, .0036f, 0)), "or once it adds up");
            Check(!gate.Visit(new Vector4(0, 0, .0037f, 0)) && !gate.Visit(new Vector4(0, 0, .0036f, 0)) && !gate.Visit(new Vector4(0, 0, .0036f, 0)), "back at what was saved there is nothing to say");
        }

        // An animator's lines

        private const int Idle = 100, Taken = 200;

        /// <summary>Gives a gate every visit and says what it saved.</summary>
        private static List<AnimSample> ThroughGate(IEnumerable<AnimSample> visits, bool finish = true)
        {
            var gate = new AnimGate();
            var saved = new List<AnimSample>();
            foreach (AnimSample visit in visits)
                gate.Visit(visit, saved);
            if (finish)
                gate.Finish(saved);
            return saved;
        }

        /// <summary>The times of visits at about 30 a second, a little uneven, as frames are.</summary>
        private static IEnumerable<int> Visits(double seconds, int seed = 1)
        {
            var random = new Random(seed);
            for (double at = 0; at < seconds; at += 1 / 30.0 + (random.NextDouble() - .5) * .006)
                yield return Ticks.From(at);
        }

        private static void IdleLoop()
        {
            List<AnimSample> visits = Visits(600).Select(t => Anim(t, Idle, (float)(Ticks.ToSeconds(t) / 1.7))).ToList();
            List<AnimSample> saved = ThroughGate(visits, false);
            Check(saved.Count < 70 && saved.Count >= 60, $"ten minutes of an idle loop: {saved.Count} samples of {visits.Count} visits");
            Check(saved.Zip(saved.Skip(1), (a, b) => b.Time - a.Time).All(gap => gap <= 10.05 * Ticks.PerSecond && gap > 9 * Ticks.PerSecond), "one every 10 seconds");
            Check(saved[0].Equals(visits[0]), "the first visit at once");
            var still = ThroughGate(Visits(60).Select(t => Anim(t, Idle, .25f)));
            Check(still.Count <= 8, "one that stands still is no different: " + still.Count);
        }

        /// <summary>How far the lines through what was saved are from the visits at worst.</summary>
        private static double WorstLine(List<AnimSample> visits, List<AnimSample> saved, Func<AnimSample, double> value)
        {
            double worst = 0;
            int at = 0;
            foreach (AnimSample visit in visits)
            {
                while (at + 1 < saved.Count && saved[at + 1].Time <= visit.Time)
                    at++;
                double a = value(saved[at]), b = at + 1 < saved.Count ? value(saved[at + 1]) : a;
                double way = at + 1 < saved.Count ? (visit.Time - saved[at].Time) / (double)(saved[at + 1].Time - saved[at].Time) : 0;
                worst = Math.Max(worst, Math.Abs(a + (b - a) * way - value(visit)));
            }
            return worst;
        }

        private static void LinesThatFit()
        {
            // The speed changes all the time, once suddenly.
            double phase = 0, last = 0;
            var visits = new List<AnimSample>();
            foreach (int time in Visits(60))
            {
                double now = Ticks.ToSeconds(time);
                phase += (now - last) * (now < 30 ? .5 + .4 * Math.Sin(now) : now < 45 ? 3 : 0);
                last = now;
                visits.Add(Anim(time, Idle, (float)phase, Taken, (float)(phase / 2), .5f + .5f * (float)Math.Sin(now * 2), (float)Math.Abs(Math.Cos(now))));
            }
            List<AnimSample> saved = ThroughGate(visits);
            Check(saved.All(visits.Contains) && saved.Zip(saved.Skip(1), (a, b) => b.Time > a.Time).All(x => x), "only what was seen is saved, once and in order");
            Check(WorstLine(visits, saved, s => s.Phase) <= .00501, $"the phase is never further off than it may: {WorstLine(visits, saved, s => s.Phase):F5}");
            Check(WorstLine(visits, saved, s => s.NextPhase) <= .00501 && WorstLine(visits, saved, s => s.Blend) <= .00501 && WorstLine(visits, saved, s => s.Weight) <= .00501, "nor is anything else");
            Check(saved.Count < visits.Count / 3, $"with far fewer samples: {saved.Count} of {visits.Count}");

            // Just inside and just outside of what is allowed.
            AnimSample[] bend = { Anim(0, Idle, 0), Anim(1000, Idle, .1f), Anim(2000, Idle, .209f) };
            Check(ThroughGate(bend, false).Count == 1, "a bend that fits isn't saved");
            bend[2].Phase = .211f;
            Check(ThroughGate(bend, false).Select(s => s.Time).SequenceEqual(new[] { 0, 1000 }), "one that doesn't is, with the visit before it");
        }

        private static void Restarts()
        {
            AnimSample[] taken = { Anim(0, Idle, 0), Anim(333, Idle, .1f), Anim(666, Idle, .2f), Anim(1000, Taken, .01f), Anim(1333, Taken, .11f), Anim(1666, Taken, .02f), Anim(2000, Taken, .12f), Anim(2333, Taken, .22f, Idle, 0, .1f) };
            Check(ThroughGate(taken, false).Select(s => s.Time).SequenceEqual(new[] { 0, 666, 1000, 1333, 1666, 2000, 2333 }), "another state, the same from its beginning and a change each come with the visit before");
            Check(ThroughGate(new[] { Anim(0, Idle, 0), Anim(333, Taken, 0), Anim(666, Idle, 0) }, false).Count == 3, "nothing is saved twice");
            Check(ThroughGate(new[] { Anim(0, Idle, 0), Anim(0, Taken, 1), Anim(333, Idle, .1f) }, false).Count == 1, "a second visit at the same time says nothing");
        }

        private static void FinishedLines()
        {
            var gate = new AnimGate();
            var saved = new List<AnimSample>();
            gate.Finish(saved);
            Check(saved.Count == 0, "without a visit there is nothing to finish");
            gate.Visit(Anim(0, Idle, 0), saved);
            gate.Finish(saved);
            Check(saved.Count == 1, "nor when the last visit is saved");
            gate.Visit(Anim(500, Idle, .5f), saved);
            gate.Visit(Anim(900, Idle, .9f), saved);
            Check(saved.Count == 2 && saved[1].Time == 500, "after that the next visit is a first one");
            gate.Finish(saved);
            gate.Finish(saved);
            Check(saved.Count == 3 && saved[2].Time == 900, "what is pending is saved, once");
        }

        /// <summary>
        /// An item box: it idles, is taken every few seconds, comes back. Triggers take a quarter of a second to blend,
        /// and nothing about it is in step with the visits.
        /// </summary>
        private static List<AnimSample> ItemBox(double seconds, int id, int seed)
        {
            var random = new Random(seed);
            var visits = new List<AnimSample>();
            double idle = random.NextDouble(), taken = 0, blend = 0, last = 0, until = 3;
            int state = Idle, next = 0;
            foreach (int time in Visits(seconds, seed))
            {
                double now = Ticks.ToSeconds(time), dt = now - last;
                last = now;
                if (state == Idle || next == Idle)
                    idle += dt / 1.7;
                if (state == Taken || next == Taken)
                    taken += dt / .8;
                if (next != 0 && (blend += dt / .25) >= 1)
                {
                    state = next;
                    next = 0;
                    blend = 0;
                    until = now + 1 + random.NextDouble() * 25;
                }
                else if (next == 0 && now > until)
                {
                    next = state == Idle ? Taken : Idle;
                    if (next == Idle)
                        idle = 0;
                    else
                        taken = 0;
                }
                AnimSample visit = Anim(time, state, (float)(state == Idle ? idle : taken), next, next == 0 ? 0 : (float)(next == Idle ? idle : taken), (float)blend);
                visit.Id = id;
                visit.Node = 77;
                visits.Add(visit);
            }
            return visits;
        }

        private static void Animated()
        {
            List<AnimSample> visits = ItemBox(180, 5, 3);
            AnimTrack track = PlayedBack(visits, 200 * Ticks.PerSecond);
            (int wrong, double worst) = Differences(track, visits);
            Check(wrong == 0, $"played back, an animator shows at every visit what was there then: {wrong} of {visits.Count} differ");
            Check(worst <= .006, $"and is never over 0.006 off: {worst:F5}");
            Check(track.Count < visits.Count / 20, $"from {track.Count} samples of {visits.Count} visits");

            // The visit before a change can lie just before its block, and moves to the block's first moment.
            (wrong, worst) = Differences(PlayedBack(visits, Sample.SegmentTicks), visits);
            Check(wrong <= 3 && worst < .06, $"in blocks of two seconds, by no more than a visit: {wrong} differ, {worst:F5} off");
        }

        /// <summary>Records visits in blocks of this length, packs and unpacks them like everything else.</summary>
        private static AnimTrack PlayedBack(List<AnimSample> visits, int block)
        {
            var gate = new AnimGate();
            var parts = new List<SegmentData> { Part(0, 0, d => d.Comes(5, 0, EntityKind.Level)) };
            gate.Visit(visits[0], parts[0].Anims);
            var part = new SegmentData { End = block };
            foreach (AnimSample visit in visits.Skip(1))
            {
                while (visit.Time > part.End)
                {
                    parts.Add(part);
                    part = new SegmentData { Start = part.End, End = part.End + block };
                }
                gate.Visit(visit, part.Anims);
            }
            gate.Finish(part.Anims);
            parts.Add(part);
            return Build(Recorded(parts.ToArray())).Entity(5).Anim(77, 0);
        }

        private static (int Wrong, double Worst) Differences(AnimTrack track, List<AnimSample> visits)
        {
            int wrong = 0;
            double worst = 0;
            foreach (AnimSample visit in visits)
            {
                AnimPose pose = Playing(track, visit.Time);
                if (pose.State != visit.State || pose.Next != visit.Next)
                    wrong++;
                else
                    worst = Math.Max(worst, Math.Max(Math.Abs(pose.Phase - visit.Phase), Math.Max(Math.Abs(pose.NextPhase - visit.NextPhase), Math.Abs(pose.Blend - visit.Blend))));
            }
            return (wrong, worst);
        }

        private static void EvenOnlyForRigs()
        {
            AnimSample[] far = { Anim(0, A, 0), Anim(20000, A, 1), Anim(20333, B, .5f) };
            AnimTrack Of(EntityKind kind) => HoleTimeline.Build(new HoleInfo(), new[] { Part(0, 0, d => d.Comes(1, 0, kind)), Part(0, 4, d => d.Anims.AddRange(far)) }).Entity(1).Anim(0, 0);
            foreach (EntityKind kind in new[] { EntityKind.Level, EntityKind.Spawned, EntityKind.Held, EntityKind.Thrown, EntityKind.Effect })
                CheckShows(Playing(Of(kind), 5000), $"an animator of a thing ({kind}) goes evenly across a long time", A, .25);
            CheckShows(Playing(Of(EntityKind.Player), 5000), "a player's stands still until just before", A, 0);
            CheckShows(Playing(Of(EntityKind.Player), 20000), "and is right again there", A, 1);
            CheckShows(Playing(Of(EntityKind.Level), 20200), "a thing's speed is measured over the whole line", A, 1 + 200 / 20000.0);

            AnimSample[] again = { Anim(0, A, .8f), Anim(20000, A, .1f), Anim(40000, A, .5f, B) };
            AnimTrack track = HoleTimeline.Build(new HoleInfo(), new[] { Part(0, 0, d => d.Comes(1, 0, EntityKind.Level)), Part(0, 4, d => d.Anims.AddRange(again)) }).Entity(1).Anim(0, 0);
            CheckShows(Playing(track, 10000), "one that began again doesn't run backward", A, .8);
            CheckShows(Playing(track, 30000), "nor is a change to come shown early", A, .1);
        }

        // Size

        private static void BusyHoles()
        {
            // Players apart: they are the same in a hole without things.
            string path = Sample.TempPath("sbgreplay");
            Sample.WriteBusyMatch(path, 0, 600);
            HoleTimeline hole = Load(path);
            long bytes = new FileInfo(path).Length;
            Check(hole.LostBlocks == 0 && hole.Entities.Count(e => e.Kind == EntityKind.Thrown) >= 280 && hole.Entities.Count(e => e.Kind == EntityKind.Level) == SampleThings.Boxes, "a busy hole of 10 minutes, with things only");
            Check(hole.Bursts.Count > 65_000, $"with {hole.Bursts.Count:N0} footsteps of {SampleThings.Runners} players who never stop");
            Check(hole.Sounds.Count > 35_000, $"and {hole.Sounds.Count:N0} sounds");
            Check(bytes < 12_000_000, $"its things take {bytes / 1e6:F1} MB in the file");
            Check(hole.Bytes < 130_000_000, $"and {hole.Bytes / 1e6:F0} MB in memory");
            double worst = 0;
            foreach (EntityTrack box in hole.Entities.Where(e => e.Kind == EntityKind.Level))
                worst = Math.Max(worst, box.Anims.Max(a => a.Count));
            Check(worst < 600, $"idle animations are hardly any of it: at most {worst} samples for a box");
        }
    }
}
