using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;
using File = System.IO.File;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>What a hole contains: samples survive being packed, and lost or hostile bytes cost no more than they must.</summary>
    internal static partial class Tests
    {
        private static void HolesTests()
        {
            Rotations();
            Descriptions();
            Packing();
            Layout();
            Unsavable();
            StrictReading();
            NewerKinds();
            FlippedSegments();
            NoGarbage();
            States();
            Timelines();
            LostBlocks();
            SameMoment();
            Loading();
            HostileFiles();
            Inspecting();
            Sizes();
        }

        // Rotations

        private static void Rotations()
        {
            const float Half = .70710678f;
            Quaternion none = Quaternion.identity, right = new Quaternion(0, Half, 0, Half), up = new Quaternion(-Half, 0, 0, Half);
            Check(Near(Rotation.Angle(none, right), 90, 1e-5) && Near(Rotation.Angle(right, up), 120, 1e-5) && Rotation.Angle(right, Negated(right)) == 0, "angles between known rotations");
            Check(Near(Rotation.Angle(none, new Quaternion(0, 8.7266463e-6f, 0, 1)), .001, 1e-7), "a thousandth of a degree is measured");
            Check(Near(Rotation.Angle(Rotation.Slerp(none, right, .5f), new Quaternion(0, .38268343f, 0, .92387953f)), 0, 1e-4), "halfway to 90 degrees is 45");
            Check(Near(Rotation.Angle(Rotation.Slerp(none, Negated(right), .25f), none), 22.5, 1e-4), "it goes the short way round");
            Check(Rotation.Angle(Rotation.Slerp(right, up, 0), right) < 1e-4 && Rotation.Angle(Rotation.Slerp(right, up, 1), up) < 1e-4, "and starts and ends on the two");
            Check(Rotation.Angle(Rotation.Slerp(right, right, .3f), right) < 1e-4, "between two equal ones");
            Check(Rotation.Angle(Rotation.Conjugate(up) * up, none) < 1e-4 && (Rotation.Conjugate(right) * Vector3.right - Vector3.forward).magnitude < 1e-6, "the conjugate undoes a rotation");
            Check(Rotation.Normalized(new Quaternion(0, 3, 0, 4)) == new Quaternion(0, .6f, 0, .8f) && Rotation.Normalized(default) == none, "normalising; no rotation for all zeros");
            Check(Rotation.Unpack(Rotation.Pack(none)).Equals(none) && Rotation.Unpack(Rotation.Pack(default)).Equals(none), "standing straight is exact");

            var random = new Random(1);
            double worst = 0;
            bool fits = true, sane = true;
            for (int i = 0; i < 20000; i++)
            {
                Quaternion q = Rotation.Normalized(new Quaternion(Signed(random), Signed(random), Signed(random), Signed(random)));
                ulong bits = Rotation.Pack(q);
                fits &= bits < 1ul << 47;
                worst = Math.Max(worst, Rotation.Angle(q, Rotation.Unpack(bits)));
                sane &= IsUnit(Rotation.Unpack((ulong)random.Next() << 31 | (uint)random.Next()));
            }
            Check(fits && worst <= .01, $"any rotation fits 47 bits within 0.01 degrees (worst {worst:F4})");
            Check(sane, "any bits give a rotation");
        }

        private static float Signed(Random random) => (float)(random.NextDouble() * 2 - 1);

        private static Quaternion Negated(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, -q.w);

        private static bool Near(double a, double b, double within) => Math.Abs(a - b) <= within;

        private static bool IsUnit(Quaternion q) => Near(Math.Sqrt((double)q.x * q.x + (double)q.y * q.y + (double)q.z * q.z + (double)q.w * q.w), 1, 1e-5);

        // The hole's description

        private static void Descriptions()
        {
            HoleInfo info = new SampleMatch(1, 5, 2).Hole;
            info.Players[1].Spectator = true;
            HoleInfo again = Reread(info);
            Check(SameHole(info, again), "a hole's description comes back");
            Check(SameHole(new HoleInfo(), Reread(new HoleInfo())) && new PlayerRecord().Outfit.Keys.All(k => k == ""), "so does an empty one, without nulls");

            var odd = new HoleInfo { Name = null, Rules = null, Players = null, Guid = new string('x', 200) };
            again = Reread(odd);
            Check(again.Name == "" && again.Rules.Count == 0 && again.Players.Count == 0 && again.Guid.Length == 64, "nulls and long texts are saved as well as they can be");
            odd = new HoleInfo { Rules = { (null, float.NaN) }, Players = { new PlayerRecord { Name = null, Outfit = null }, new PlayerRecord { Outfit = new Outfit { Keys = new[] { "not a key", null }, Variations = null } } } };
            again = Reread(odd);
            Check(again.Rules[0] == ("", 0) && again.Players[0].Name == "" && again.Players.All(p => p.Outfit.Keys.Length == 14 && p.Outfit.Variations.Length == 14 && p.Outfit.Keys.All(k => k == "")), "and so are odd outfits");

            byte[] good = Written(info);
            int key = IndexOf(good, System.Text.Encoding.ASCII.GetBytes(info.Players[0].Outfit.Keys[0]));
            good[key] = (byte)'g';
            Fails(() => HoleInfo.Read(new ByteReader(good)), "an outfit key that isn't 32 hexadecimal digits");
            good[key - 1] = 31;
            Fails(() => HoleInfo.Read(new ByteReader(good)), "nor one that is too short");
        }

        private static byte[] Written(HoleInfo info)
        {
            var w = new ByteWriter();
            info.Write(w);
            return w.Buffer.Take(w.Length).ToArray();
        }

        private static HoleInfo Reread(HoleInfo info) => HoleInfo.Read(new ByteReader(Written(info)));

        private static int IndexOf(byte[] data, byte[] part) =>
            Enumerable.Range(0, data.Length - part.Length).First(i => data.Skip(i).Take(part.Length).SequenceEqual(part));

        private static bool SameHole(HoleInfo a, HoleInfo b) =>
            a.Guid == b.Guid && a.Name == b.Name && a.Course == b.Course && a.GameVersion == b.GameVersion && a.Mode == b.Mode && a.Number == b.Number
            && a.Par == b.Par && a.WindAngle == b.WindAngle && a.WindSpeed == b.WindSpeed && a.MaxWindSpeed == b.MaxWindSpeed
            && a.AmbientSeed == b.AmbientSeed && a.ShuffleSeed == b.ShuffleSeed && a.Rules.SequenceEqual(b.Rules) && SamePlayers(a.Players, b.Players);

        private static bool SamePlayers(List<PlayerRecord> a, List<PlayerRecord> b) =>
            a.Count == b.Count && a.Zip(b, (x, y) => x.Id == y.Id && x.Name == y.Name && x.Team == y.Team && x.Me == y.Me && x.Host == y.Host && x.Spectator == y.Spectator
                && x.Outfit.Keys.SequenceEqual(y.Outfit.Keys) && x.Outfit.Variations.SequenceEqual(y.Outfit.Variations)
                && x.Outfit.Skin == y.Outfit.Skin && x.Outfit.VictoryDance == y.Outfit.VictoryDance).All(same => same);

        // Packing

        private static void Packing()
        {
            SegmentData a = Sample.Segment(seed: 3, players: 16), b = Again(a);
            Check(Lists(a).All(list => list.Count > 0) && Lists(a.Opening).Count(list => list.Count > 0) >= 9, $"the made-up match has something of every kind ({string.Join(" ", Lists(a).Concat(Lists(a.Opening)).Select(l => l.Count))})");
            Check(WorstPosition(a, b) <= .001 && WorstPosition(a.Opening, b.Opening) <= .001, $"places within 1 mm (worst {WorstPosition(a, b) * 1000:F3})");
            Check(WorstAngle(a, b) <= .01 && WorstAngle(a.Opening, b.Opening) <= .01, $"rotations within 0.01 degrees (worst {WorstAngle(a, b):F4})");
            Check(SameTimesTextAndFlags(a, b) && SameTimesTextAndFlags(a.Opening, b.Opening), "times, names and flags are exact");
            Check(SameNumbers(a, b) && SameNumbers(a.Opening, b.Opening), "numbers are within half a step");
            Check(Packed(b).SequenceEqual(Packed(a)), "packing what was unpacked gives the same bytes");

            SegmentData empty = Again(new SegmentData());
            Check(empty.Start == 0 && empty.End == 0 && empty.Opening == null && Lists(empty).All(list => list.Count == 0), "nothing at all");
            SegmentCodec.Unpack(new ByteReader(Packed(new SegmentData())), b);
            Check(b.Opening == null && b.End == 0 && Lists(b).All(list => list.Count == 0), "unpacking empties its target first");

            var loops = new SegmentData { End = 10, Anims = { new AnimSample { Id = 1, Phase = 1234.5f, NextPhase = -3.25f, State = int.MinValue, Next = int.MaxValue }, new AnimSample { Id = 1, Time = 10, Phase = 1e9f, NextPhase = -1e9f } } };
            loops = Again(loops);
            Check(loops.Anims[0].Phase == 1234.5f && loops.Anims[0].NextPhase == -3.25f && loops.Anims[0].State == int.MinValue && loops.Anims[0].Next == int.MaxValue
                  && loops.Anims[1].Phase == 200000 && loops.Anims[1].NextPhase == -200000, "phases may loop or run backwards, up to 200,000");

            var text = new SegmentData { Steps = { new StepSample { Text = new string('é', 127) + "🚀" }, new StepSample { Id = 2, Text = null } } };
            Check(Again(text).Steps[0].Text == new string('é', 127) && Again(text).Steps[1].Text == "", "texts are cut to 128 characters, and none is an empty one");
        }

        private static byte[] Packed(SegmentData data)
        {
            var w = new ByteWriter();
            SegmentCodec.Pack(data, w);
            return w.Buffer.Take(w.Length).ToArray();
        }

        private static SegmentData Again(SegmentData data) => Unpacked(Packed(data));

        private static SegmentData Unpacked(byte[] packed)
        {
            var data = new SegmentData();
            SegmentCodec.Unpack(new ByteReader(packed), data);
            return data;
        }

        private static System.Collections.IList[] Lists(SegmentData d) =>
            new System.Collections.IList[] { d.Entities, d.Poses, d.Anims, d.Numbers, d.Steps, d.Nodes, d.Shaders, d.Lines, d.Calls, d.Camera, d.Screen, d.Events, d.Players };

        private static IEnumerable<Vector3> Places(SegmentData d) =>
            d.Poses.Select(s => s.P).Concat(d.Nodes.Select(s => s.P)).Concat(d.Lines.Select(s => s.P)).Concat(d.Camera.Select(s => s.P));

        private static IEnumerable<Quaternion> Turns(SegmentData d) => d.Poses.Select(s => s.R).Concat(d.Nodes.Select(s => s.R)).Concat(d.Camera.Select(s => s.R));

        private static double WorstPosition(SegmentData a, SegmentData b) => Places(a).Zip(Places(b), (p, q) =>
            Math.Max(Math.Abs((double)p.x - q.x), Math.Max(Math.Abs((double)p.y - q.y), Math.Abs((double)p.z - q.z)))).DefaultIfEmpty().Max();

        private static double WorstAngle(SegmentData a, SegmentData b) => Turns(a).Zip(Turns(b), Rotation.Angle).DefaultIfEmpty().Max();

        private static bool SameBy<T, TKey>(List<T> a, List<T> b, Func<T, TKey> exact) => a.Select(exact).SequenceEqual(b.Select(exact));

        private static bool SameTimesTextAndFlags(SegmentData a, SegmentData b) =>
            a.Start == b.Start && a.End == b.End
            && SameBy(a.Entities, b.Entities, s => (s.Id, s.Time, s.Kind, s.Here, s.Key, s.Owner))
            && SameBy(a.Poses, b.Poses, s => (s.Id, s.Time, s.Mark, s.Carrier, s.CarrierNode))
            && SameBy(a.Anims, b.Anims, s => (s.Id, s.Time, s.Node, s.Layer, s.State, s.Next))
            && SameBy(a.Numbers, b.Numbers, s => (s.Id, s.Time, s.Slot))
            && SameBy(a.Steps, b.Steps, s => (s.Id, s.Time, s.Kind, s.Node, s.Value, s.Text))
            && SameBy(a.Nodes, b.Nodes, s => (s.Id, s.Time, s.Node))
            && SameBy(a.Shaders, b.Shaders, s => (s.Id, s.Time, s.Node, s.Property, s.V))
            && SameBy(a.Lines, b.Lines, s => (s.Id, s.Time, s.Node, s.Point))
            && SameBy(a.Calls, b.Calls, s => (s.Id, s.Time, s.Call, s.A, s.B, (s.X, s.Y, s.Z)))
            && SameBy(a.Camera, b.Camera, s => (s.Time, s.Mark, s.FirstPerson))
            && SameBy(a.Screen, b.Screen, s => (s.Time, s.Slot))
            && SameBy(a.Events, b.Events, s => (s.Time, s.Kind, s.Actor, s.Target, s.Icon, s.Number, s.Text))
            && SamePlayers(a.Players, b.Players);

        private static bool SameNumbers(SegmentData a, SegmentData b)
        {
            bool Within<T>(List<T> x, List<T> y, Func<T, float> value, double step) => x.Zip(y, (s, t) => Near(value(s), value(t), step / 2 + 1e-6)).All(ok => ok);
            const double Phase = 1 / 8192.0, Number = 1 / 1024.0;
            return Within(a.Anims, b.Anims, s => s.Phase, Phase) && Within(a.Anims, b.Anims, s => s.NextPhase, Phase)
                && Within(a.Anims, b.Anims, s => s.Blend, Phase) && Within(a.Anims, b.Anims, s => s.Weight, Phase)
                && Within(a.Numbers, b.Numbers, s => s.Value, Number) && Within(a.Lines, b.Lines, s => s.Width, Number) && Within(a.Screen, b.Screen, s => s.Value, Number)
                && Within(a.Nodes, b.Nodes, s => s.S.x, Number) && Within(a.Nodes, b.Nodes, s => s.S.y, Number) && Within(a.Nodes, b.Nodes, s => s.S.z, Number)
                && Within(a.Camera, b.Camera, s => s.Fov, 1 / 64.0);
        }

        /// <summary>Replays must stay readable, so the bytes are pinned: this is the layout described in SegmentCodec.</summary>
        private static void Layout()
        {
            var data = new SegmentData { Start = 20000, End = 40000, Opening = new SegmentData() };
            data.Opening.Numbers.Add(new NumberSample { Id = 5, Time = 19990, Slot = 3, Value = 2 });
            foreach ((int id, byte slot, int time, float value) in new[]
                     {
                         (5, (byte)3, 20010, 1f), (6, (byte)4, 20010, -.5f),
                         (5, (byte)3, 20050, 1.25f),   // 40 ticks after 20: just twice the time, so expected at 1 - 2 = -1
                         (5, (byte)3, 20060, 1.5f),    // 10 after 40: expected at 1.25 + .0625
                         (5, (byte)3, 20900, 1.5f),    // after a rest, expected to be the same
                     })
                data.Numbers.Add(new NumberSample { Id = id, Time = time, Slot = slot, Value = value });
            byte[] byHand = ByHand(3, 5, new[] { V(0, 0, -2, -1, -1), V(6), U(0), U(4), V(10, 0, 40, 10, 840), V(-1024, -512, 2304, 192, 0) },
                start: 20000, opening: new[] { V(0), V(5), U(0), U(3), V(19990), V(2048) });
            Check(Packed(data).SequenceEqual(byHand) && SameTimesTextAndFlags(data, Unpacked(byHand)) && SameNumbers(data, Unpacked(byHand)), "the bytes are the ones the layout describes");
        }

        /// <summary>
        /// A segment of one list, written by hand: 0 is Entities, 3 Numbers and so on. Its opening, if any, has one sample
        /// in that list.
        /// </summary>
        private static byte[] ByHand(int list, int count, byte[][] columns, int start = 0, int length = 20000, int players = 0, byte[][] opening = null)
        {
            var w = new ByteWriter();
            w.VarU((ulong)start);
            w.VarU((ulong)length);
            w.U8((byte)(opening == null ? 0 : 1));
            w.VarU(1);
            w.Text("", 128);
            w.VarU(1);
            w.U32(0);
            void Lists(int samples, byte[][] with, int records)
            {
                for (int i = 0; i < 12; i++)
                {
                    w.VarU(i == list ? (ulong)samples : 0);
                    if (i != list)
                        continue;
                    foreach (byte[] column in with)
                        w.VarU((ulong)column.Length);
                    foreach (byte[] column in with)
                        w.Bytes(column, 0, column.Length);
                }
                w.VarU((ulong)records);
            }
            if (opening != null)
                Lists(1, opening, 0);
            Lists(count, columns, players);
            return w.Buffer.Take(w.Length).ToArray();
        }

        private static byte[] V(params long[] values) => Column(w => { foreach (long v in values) w.VarS(v); });

        private static byte[] U(params int[] values) => Column(w => { foreach (int v in values) w.VarU((ulong)v); });

        private static byte[] F(params float[] values) => Column(w => { foreach (float v in values) w.F32(v); });

        private static byte[] Column(Action<ByteWriter> write)
        {
            var w = new ByteWriter();
            write(w);
            return w.Buffer.Take(w.Length).ToArray();
        }

        private static void Unsavable()
        {
            const float NaN = float.NaN, Inf = float.PositiveInfinity;
            var fine = new Vector3(1, 2, 3);
            var data = new SegmentData { Start = 100, End = 200 };
            foreach (Vector3 p in new[] { fine, new Vector3(NaN, 0, 0), new Vector3(0, Inf, 0), new Vector3(0, 0, -1e30f), new Vector3(15000, 0, 15000), new Vector3(0, -20000, 0) })
            {
                data.Poses.Add(new PoseSample { Id = 1, Time = 150, P = p, R = Quaternion.identity });
                data.Nodes.Add(new NodeSample { Id = 1, Time = 150, P = p, R = Quaternion.identity, S = new Vector3(NaN, 1, Inf) });
                data.Lines.Add(new LineSample { Id = 1, Time = 150, P = p, Width = NaN });
                data.Camera.Add(new CameraSample { Time = 150, P = p, R = Quaternion.identity, Fov = -Inf });
            }
            foreach (Quaternion r in new[] { new Quaternion(NaN, 0, 0, 1), new Quaternion(0, 0, Inf, 1) })
            {
                data.Poses.Add(new PoseSample { Id = 1, Time = 150, R = r });
                data.Nodes.Add(new NodeSample { Id = 1, Time = 150, R = r });
                data.Camera.Add(new CameraSample { Time = 150, R = r });
            }
            data.Poses.Add(new PoseSample { Id = 2, Time = 150, R = new Quaternion(0, 1e30f, 0, 1e30f) });
            data.Numbers.AddRange(new[] { NaN, Inf, 1e30f, -1e30f }.Select(v => new NumberSample { Id = 1, Time = 150, Value = v }));
            data.Anims.Add(new AnimSample { Id = 1, Time = 150, Phase = NaN, NextPhase = Inf, Blend = NaN, Weight = NaN });
            data.Shaders.Add(new ShaderSample { Id = 1, Time = 150, V = new Vector4(NaN, 1, Inf, 1e30f) });
            data.Calls.Add(new CallSample { Id = 1, Time = 150, A = new Vector3(NaN, 1, 1), B = new Vector3(1, Inf, 1), X = NaN, Y = 7, Z = -Inf });
            data.Screen.Add(new ScreenSample { Time = 150, Value = NaN });
            data.Steps.Add(new StepSample { Id = 1, Time = 99, Value = 1 });
            data.Steps.Add(new StepSample { Id = 1, Time = int.MaxValue, Value = 2 });

            SegmentData back = Again(data);
            Check(back.Poses.Count == 3 && back.Nodes.Count == 2 && back.Lines.Count == 2 && back.Camera.Count == 2 && back.Poses[0].P == fine, "places that can't be saved are dropped, the rest are kept");
            Check(Rotation.Angle(back.Poses[2].R, new Quaternion(0, .5f, 0, .5f)) < .01, "a rotation of any size is saved");
            Check(back.Numbers.Take(2).All(n => n.Value == 0) && back.Numbers[2].Value > 1e6 && back.Numbers[3].Value < -1e6, "bad numbers become 0, huge ones the biggest there is");
            Check(back.Nodes[0].S == new Vector3(0, 1, 0) && back.Shaders[0].V == new Vector4(0, 1, 0, 1e30f) && back.Calls[0].A == new Vector3(0, 1, 1) && back.Calls[0].Y == 7 && back.Calls[0].Z == 0, "also inside a sample");
            Check(back.Steps[0].Time == 100 && back.Steps[1].Time == 200, "times outside the segment move to its edge");

            var state = new HoleState();
            var opening = new SegmentData();
            state.Begin(new SegmentData());
            state.Fold(data);
            state.WriteOpening(opening);
            Check(opening.Poses.Any(s => s.Id == 1 && s.P.y == -20000), "a snapshot keeps the last place that can be saved");
        }

        private static void StrictReading()
        {
            // Poses are list 1: the five shared columns, then x y z, four of the rotation, mark, carrier, carrier node.
            byte[] Pose(long time = 1, long x = 0, long largest = 3, long turn = 0, long mark = 0, long node = 0, int length = 20000, int start = 0) =>
                ByHand(1, 1, new[] { V(0), V(1), U(0), U(0), V(time), V(x), V(0), V(0), V(largest), V(turn), V(0), V(0), V(mark), V(0), V(node) }, start, length);
            Check(Unpacked(Pose(x: 512, turn: 16383, mark: 255)).Poses[0].P == Vector3.right, "a segment written by hand reads");
            Fails(() => Unpacked(Pose(time: 20001)), "a time after the segment");
            Fails(() => Unpacked(Pose(time: -1, start: 500)), "a time before the segment");
            Fails(() => Unpacked(Pose(time: long.MinValue)), "a time that is no time");
            Fails(() => Unpacked(Pose(length: int.MaxValue, start: 5)), "a segment that ends after time does");
            Fails(() => Unpacked(Pose(x: 20001 * 512)), "a place over 20 km away");
            Fails(() => Unpacked(Pose(x: long.MaxValue)), "a place that overflows");
            Fails(() => Unpacked(Pose(largest: 4)), "a rotation without a largest part");
            Fails(() => Unpacked(Pose(turn: 16384)), "a rotation out of range");
            Fails(() => Unpacked(Pose(mark: 256)), "a mark over a byte");
            Fails(() => Unpacked(Pose(node: 1)), "a node that isn't in the table");

            byte[] Entity(long here = 1, long text = 0, long track = 0) => ByHand(0, 1, new[] { V(track), V(1), U(0), U(0), V(0), V(1), V(here), V(text), V(0) });
            Check(Unpacked(Entity()).Entities[0].Here, "an entity written by hand reads");
            Fails(() => Unpacked(Entity(here: 2)), "neither here nor gone");
            Fails(() => Unpacked(Entity(text: 1)), "a text that isn't in the table");
            Fails(() => Unpacked(Entity(track: 1)), "a track that skips one");
            Fails(() => Unpacked(Entity(track: -1)), "a track before the first");

            byte[] Shader(float x) => ByHand(6, 1, new[] { V(0), V(1), U(0), U(0), V(0), F(x), F(0), F(0), F(0) });
            Check(Unpacked(Shader(2)).Shaders[0].V.x == 2, "a shader value written by hand reads");
            Fails(() => Unpacked(Shader(float.NaN)), "a value that is no number");
            Fails(() => Unpacked(Shader(float.NegativeInfinity)), "an endless value");

            byte[][] number = { V(0), V(1), U(0), U(0), V(0), V(0) };
            Fails(() => Unpacked(ByHand(3, 2, number)), "more samples than there are bytes");
            for (int i = 0; i < 6; i++)
                if (i == 0 || i > 3)
                    Fails(() => Unpacked(ByHand(3, 1000, number.Select((column, at) => at == i ? column : new byte[1000]).ToArray())), $"more samples than column {i} has bytes");
            Fails(() => Unpacked(ByHand(6, 2, new[] { V(0, -1), V(1), U(0), U(0), V(0, 0), F(1, 1), F(1, 1), F(1, 1), F(1) })), "more samples than there are floats");
            Fails(() => Unpacked(ByHand(3, 1, number.Take(5).Append(V(0, 0)).ToArray())), "bytes left over in a column");
            Fails(() => Unpacked(ByHand(3, 1, number).Append((byte)0).ToArray()), "bytes left over at the end");
            Fails(() => Unpacked(ByHand(3, 0, number, players: 1)), "a player who isn't there");
            for (int cut = 0, end = Pose().Length; cut < end; cut++)
                Fails(() => Unpacked(Pose().Take(cut).ToArray()), $"a segment cut after {cut} bytes");

            long before = GC.GetAllocatedBytesForCurrentThread();
            Fails(() => Unpacked(ByHand(3, 4_000_000, number)), "a false number of samples");
            byte[] some = new byte[4_000_000];
            byte[] poses = ByHand(1, 4_000_000, Enumerable.Range(0, 15).Select(i => i == 0 || i == 5 ? some : V(0)).ToArray());
            Fails(() => Unpacked(poses), "a number of samples only some columns have");
            Check(GC.GetAllocatedBytesForCurrentThread() - before < 60_000_000, "and no room is made for them");
            var many = new SegmentData();
            many.Screen.AddRange(new ScreenSample[4_000_000]);
            Check(Again(many).Screen.Count == 4_000_000, "4,000,000 samples");
            many.Opening = new SegmentData { Numbers = { default } };
            byte[] tooMany = Packed(many);
            Fails(() => Unpacked(tooMany), "4,000,001 samples, its opening's counted");
        }

        private static void NewerKinds()
        {
            var data = new SegmentData { End = 10 };
            data.Entities.Add(new EntitySample { Id = 1, Kind = (EntityKind)200, Here = true, Key = "from the future" });
            data.Poses.Add(new PoseSample { Id = 1, R = Quaternion.identity, Mark = (Mark)128 });
            data.Steps.Add(new StepSample { Id = 1, Kind = (StepKind)201, Value = 9, Text = "" });
            data.Events.Add(new MatchEvent { Time = 5, Kind = (EventKind)202, Actor = 1, Text = "" });
            HoleTimeline hole = HoleTimeline.Build(new HoleInfo(), new[] { Again(data) });
            EntityTrack e = hole.Entity(1);
            Check(e.Kind == (EntityKind)200 && e.Key == "from the future" && e.Pose.Values[0].Mark == (Mark)128 && e.Step((StepKind)201, 0).Values[0].Value == 9
                  && hole.Events[0].Kind == (EventKind)202, "kinds a newer version added are kept as numbers");
        }

        private static void FlippedSegments()
        {
            byte[] big = Packed(Sample.Segment(3, 16)), small = Packed(Sample.Segment(5, 3));
            for (int i = 0; i < 5000; i++)
                OnlyFormatErrorsOrSaneValues(Flip(i % 20 < 2 ? big : small, seed: i), i);
        }

        /// <summary>One to three bytes changed: half the time near the front, where the tables and sizes are.</summary>
        private static byte[] Flip(byte[] packed, int seed)
        {
            var random = new Random(seed);
            var copy = (byte[])packed.Clone();
            for (int i = random.Next(3); i >= 0; i--)
                copy[random.Next(seed % 2 == 0 ? Math.Min(400, copy.Length) : copy.Length)] ^= (byte)(1 + random.Next(255));
            return copy;
        }

        private static void OnlyFormatErrorsOrSaneValues(byte[] packed, int seed)
        {
            SegmentData d;
            try
            {
                d = Unpacked(packed);
            }
            catch (ReplayFormatException)
            {
                return;
            }
            catch (Exception e)
            {
                Check(false, $"flip {seed} threw {e.GetType().Name}");
                return;
            }
            if (!IsSane(d, d.Start, d.End) || (d.Opening != null && !IsSane(d.Opening, 0, d.Start)))
                Check(false, $"flip {seed} gave values that make no sense");
        }

        private static bool IsSane(SegmentData d, int from, int until)
        {
            IEnumerable<int> times = d.Entities.Select(s => s.Time).Concat(d.Poses.Select(s => s.Time)).Concat(d.Anims.Select(s => s.Time)).Concat(d.Numbers.Select(s => s.Time))
                .Concat(d.Steps.Select(s => s.Time)).Concat(d.Nodes.Select(s => s.Time)).Concat(d.Shaders.Select(s => s.Time)).Concat(d.Lines.Select(s => s.Time))
                .Concat(d.Calls.Select(s => s.Time)).Concat(d.Camera.Select(s => s.Time)).Concat(d.Screen.Select(s => s.Time)).Concat(d.Events.Select(s => s.Time));
            return times.All(t => t >= from && t <= until) && Places(d).All(p => p.magnitude < 20001) && Turns(d).All(IsUnit)
                && d.Shaders.All(s => float.IsFinite(s.V.x + s.V.y + s.V.z + s.V.w)) && d.Players.All(p => p.Outfit.Keys.All(k => k.Length == 0 || k.Length == 32));
        }

        private static void NoGarbage()
        {
            SegmentData first = Sample.Segment(3, 16), next = Sample.Segment(4, 16);
            var state = new HoleState();
            var opening = new SegmentData();
            var bytes = new ByteWriter();
            state.Begin(new SegmentData());
            void Round()
            {
                foreach (SegmentData data in new[] { first, next })
                {
                    state.WriteOpening(opening);
                    data.Opening = opening;
                    bytes.Clear();
                    SegmentCodec.Pack(data, bytes);
                    state.Fold(data);
                }
            }
            for (int i = 0; i < 5; i++)
                Round();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                Round();
            long each = (GC.GetAllocatedBytesForCurrentThread() - before) / 40;
            Check(each < 200, $"a snapshot and packing make no garbage once warm ({each} bytes a segment)");
        }

        // Snapshots and timelines

        private const int Second = Ticks.PerSecond;

        private static SegmentData Part(double start, double end, Action<SegmentData> fill = null)
        {
            var data = new SegmentData { Start = Ticks.From(start), End = Ticks.From(end) };
            fill?.Invoke(data);
            return data;
        }

        private static void Comes(this SegmentData to, int id, double at, EntityKind kind = EntityKind.Effect) =>
            to.Entities.Add(new EntitySample { Id = id, Time = Ticks.From(at), Kind = kind, Here = true, Key = "thing " + id, Owner = 1 });

        private static void Goes(this SegmentData to, int id, double at, EntityKind kind = EntityKind.Effect) =>
            to.Entities.Add(new EntitySample { Id = id, Time = Ticks.From(at), Kind = kind, Key = "" });

        private static void Is(this SegmentData to, int id, double at, float x) =>
            to.Poses.Add(new PoseSample { Id = id, Time = Ticks.From(at), P = new Vector3(x, 0, 0), R = Quaternion.identity });

        private static void Looks(this SegmentData to, int id, double at, Look look) =>
            to.Steps.Add(new StepSample { Id = id, Time = Ticks.From(at), Kind = StepKind.Look, Value = (int)look, Text = "" });

        /// <summary>Gives every part but the first its opening, packs them all and unpacks them again.</summary>
        private static List<SegmentData> Recorded(params SegmentData[] parts)
        {
            var state = new HoleState();
            state.Begin(parts[0]);
            var all = new List<SegmentData> { Again(parts[0]) };
            foreach (SegmentData part in parts.Skip(1))
            {
                part.Opening = new SegmentData();
                state.WriteOpening(part.Opening);
                all.Add(Again(part));
                state.Fold(part);
            }
            return all;
        }

        /// <summary>A timeline of the first state and its segments, which count from 0, perhaps without one of them.</summary>
        private static HoleTimeline Build(IEnumerable<SegmentData> parts, int? without = null) =>
            HoleTimeline.Build(new HoleInfo(), parts.Where((_, i) => i != without + 1));

        private static float XAt(EntityTrack e, double at) => e.Pose.Values[e.Pose.Find(Ticks.From(at))].P.x;

        private static void States()
        {
            List<SegmentData> parts = Recorded(
                Part(0, 0, d => { d.Comes(1, 0); d.Comes(2, 0); d.Is(1, 0, 1); d.Is(2, 0, 2); d.Looks(1, 0, Look.Visible); }),
                Part(0, 2, d => { d.Comes(7, .5); d.Is(7, .5, 7); d.Is(7, 1, 7.5f); d.Comes(8, 1); d.Is(8, 1, 8); d.Goes(8, 1.5); d.Is(2, 1, 2.5f); d.Goes(2, 1.9);
                    d.Players.Add(new PlayerRecord { Id = 7, Name = "Late" }); d.Events.Add(new MatchEvent { Time = 5, Kind = EventKind.Popup, Text = "" });
                    d.Screen.Add(new ScreenSample { Time = 100, Slot = 2, Value = 1 }); d.Camera.Add(new CameraSample { Time = 200, R = Quaternion.identity, Fov = 60 }); }),
                Part(2, 4), Part(4, 6));
            Check(Lists(parts[1].Opening).All(list => list.Count == 0), "at the start nothing differs from the first state");
            foreach (SegmentData o in new[] { parts[2].Opening, parts[3].Opening })
            {
                Check(o.Start == 0 && o.Entities.Select(e => (e.Id, e.Here, e.Time)).OrderBy(e => e).SequenceEqual(new[] { (2, false, 19000), (7, true, 5000) }), "who left and who came since, at their own times");
                Check(o.Poses.Count == 1 && o.Poses[0].Id == 7 && o.Poses[0].Time == 10000 && o.Poses[0].P.x == 7.5f, "the last value of those still here");
                Check(o.Steps.Count == 0, "but not what the first state has already");
                Check(o.Players.Count == 1 && o.Players[0].Name == "Late" && o.Screen.Count == 1 && o.Camera.Count == 1 && o.Events.Count == 0, "players, screen and camera, but no events");
            }

            var back = new SegmentData();
            var state = new HoleState();
            state.Begin(Part(0, 0, d => { d.Comes(1, 0); d.Is(1, 0, 1); }));
            state.Fold(Part(0, 2, d => { d.Is(1, .5, 1.5f); d.Looks(1, .5, Look.Blinded); d.Goes(1, 1); d.Comes(1, 1.5); d.Is(1, 1.5, 9); }));
            state.WriteOpening(back);
            Check(back.Entities.Single().Here && back.Poses.Single().P.x == 9 && back.Steps.Count == 0, "someone who left and came back brings only what they have now");
            state.Begin(new SegmentData());
            state.WriteOpening(back);
            Check(Lists(back).All(list => list.Count == 0), "a new hole starts clean");
        }

        private static void Timelines()
        {
            HoleTimeline hole = Build(Recorded(
                Part(0, 0, d => { d.Comes(1, 0, EntityKind.Player); d.Is(1, 0, 1); d.Looks(1, 0, Look.Visible); }),
                Part(0, 2, d => { d.Is(1, 1, 2); d.Is(1, 1, 3); d.Is(99, 1, 5); d.Goes(1, 1.5, EntityKind.Player); }),
                Part(2, 4, d => { d.Comes(1, 3, EntityKind.Player); d.Is(1, 3, 4); d.Events.Add(new MatchEvent { Time = 30000, Kind = EventKind.Joined, Actor = 1 }); })));
            EntityTrack e = hole.Entity(1);
            Check(e.Here(0) && e.Here(Ticks.From(1.5) - 1) && !e.Here(Ticks.From(1.5)) && !e.Here(Ticks.From(3) - 1) && e.Here(Ticks.From(3)) && !e.Here(-1), "someone who leaves and comes back is away in between");
            Check(e.Kind == EntityKind.Player && e.Key == "thing 1" && e.Owner == 1 && hole.Entities.Count == 1, "and is still the same one");
            Check(e.Pose.Count == 3 && XAt(e, 1) == 3, "of two samples at one moment the later one counts");
            Check(e.Pose.Find(-1) == -1 && e.Pose.Find(0) == 0 && e.Pose.Find(9999) == 0 && e.Pose.Find(10000) == 1 && e.Pose.Find(int.MaxValue) == 2, "finding the sample for a time");
            Check(hole.Entity(99) == null && hole.Entity(0) == null, "samples of something that never appeared are ignored");
            Check(e.Anim(0, 0) == null && e.Number(3) == null && e.Step(StepKind.Look, 5) == null && e.Step(StepKind.Look, 0).Count == 1 && e.Line(0) == null && e.Call(1) == null, "null for what was never saved");
            Check(hole.Length == 4 * Second && hole.Events.Count == 1 && hole.Camera.Count == 0 && hole.Screen.Slot(0) == null && hole.LostBlocks == 0, "length, events, camera and screen");

            var info = new SampleMatch(4, 16, 60).Hole;
            int before = info.Players.Count;
            HoleTimeline a = HoleTimeline.Build(info, Kept(new SampleMatch(4, 16, 20), openings: true)), b = HoleTimeline.Build(info, Kept(new SampleMatch(4, 16, 20), openings: false));
            Check(SameFrom(a, b, 0) && a.Entities.Count == b.Entities.Count, "with no block missing, openings change nothing");
            Check(a.Info.Players.Count == before + 1 && info.Players.Count == before && a.Info.Players.Last().Id == Sample.LateJoiner, "a late joiner is added to the players");
            EntityTrack player = a.Entity(1), pendulum = a.Entity(3001);
            Check(player.Anims.Count == 2 && player.Numbers.Count == 17 && player.Steps.Count >= 5 && player.Anim(0, 1) == player.Anims[1] && player.Number(16).Slot == 16 && pendulum.Nodes.Count == 1
                  && pendulum.Node(pendulum.Nodes[0].Node) == pendulum.Nodes[0], "every kind can be listed and looked up");
            LineTrack line = a.Entities.First(x => x.Lines.Count > 0).Lines[0];
            Check(line.Points.Select(p => p.Point).SequenceEqual(new byte[] { 0, 1 }) && a.Entities.Any(x => x.Call(6) != null) && a.Entities.Any(x => x.Shaders.Any(s => x.Shader(s.Node, s.Property) == s)), "lines by point, calls and shader values");

            HoleTimeline joined = Load(Sample.Match(16, 60));
            Check(!joined.Entity(Sample.LateJoiner).Here(Ticks.From(9)) && joined.Entity(Sample.LateJoiner).Here(Ticks.From(11)), "a late joiner isn't there before joining");
            Check(joined.Entity(Sample.Leaver).Here(Ticks.From(13)) && !joined.Entity(Sample.Leaver).Here(Ticks.From(15)), "nor someone who left after leaving");
        }

        /// <summary>Copies of a made-up match's parts, which it reuses.</summary>
        private static List<SegmentData> Kept(SampleMatch match, bool openings) => match.Parts().Select(part =>
        {
            SegmentData copy = Again(part);
            if (!openings)
                copy.Opening = null;
            return copy;
        }).ToList();

        /// <summary>
        /// Whether two timelines show the same from a moment on: who is there when, and every value they have while they are.
        /// Something away at that moment counts from when it comes back; when it left may not be known.
        /// </summary>
        private static bool SameFrom(HoleTimeline a, HoleTimeline b, int from)
        {
            foreach (EntityTrack x in a.Entities)
            {
                EntityTrack y = b.Entity(x.Id);
                int since = HereSince(x, from);
                if ((y == null ? int.MaxValue : HereSince(y, from)) != since)
                    return false;
                if (since == int.MaxValue)
                    continue;
                if (x.Kind != y.Kind || x.Key != y.Key || x.Owner != y.Owner || !SameTrack(x.Presence, y.Presence, since) || !SameTrack(x.Pose, y.Pose, since))
                    return false;
                if (!(x.Anims.All(t => SameTrack(t, y.Anim(t.Node, t.Layer), since)) && x.Numbers.All(t => SameTrack(t, y.Number(t.Slot), since))
                      && x.Steps.All(t => SameTrack(t, y.Step(t.Kind, t.Node), since)) && x.Nodes.All(t => SameTrack(t, y.Node(t.Node), since))
                      && x.Shaders.All(t => SameTrack(t, y.Shader(t.Node, t.Property), since)) && x.Calls.All(t => SameTrack(t, y.Call(t.Call), since))
                      && x.Lines.All(t => t.Points.Zip(y.Line(t.Node).Points, (p, q) => p.Point == q.Point && SameTrack(p, q, since)).All(ok => ok))))
                    return false;
            }
            return b.Entities.All(y => HereSince(y, from) == int.MaxValue || a.Entity(y.Id) != null) && a.Length == b.Length
                && SameTrack(a.Camera, b.Camera, from) && a.Screen.Slots.All(t => SameTrack(t, b.Screen.Slot(t.Slot), from))
                && a.Events.Where(e => e.Time >= from).SequenceEqual(b.Events.Where(e => e.Time >= from)) && SamePlayers(a.Info.Players, b.Info.Players);
        }

        /// <summary>The first moment from a time on at which something is there.</summary>
        private static int HereSince(EntityTrack e, int from)
        {
            if (e.Here(from))
                return from;
            for (int i = 0; i < e.Presence.Count; i++)
                if (e.Presence.Times[i] > from && e.Presence.Values[i])
                    return e.Presence.Times[i];
            return int.MaxValue;
        }

        private static bool SameTrack<T>(Track<T> a, Track<T> b, int from)
        {
            if (a == null || b == null)
                return a == b;
            int i = Math.Max(a.Find(from), 0), j = Math.Max(b.Find(from), 0);
            if (a.Count - i != b.Count - j)
                return false;
            for (; i < a.Count; i++, j++)
                if (a.Times[i] != b.Times[j] || !a.Values[i].Equals(b.Values[j]))
                    return false;
            return true;
        }

        private static void LostBlocks()
        {
            SegmentData[] parts =
            {
                Part(0, 0, d => { d.Comes(1, 0); d.Is(1, 0, 1); d.Looks(1, 0, Look.Visible); d.Comes(5, 0); }),
                Part(0, 2, d => { d.Comes(7, 1); d.Is(7, 1, 7); d.Is(1, 1.8, 2); }),
                Part(2, 4, d => { d.Goes(7, 2.5); d.Comes(8, 3); d.Is(8, 3, 8); d.Is(8, 3.4, 8.5f); d.Looks(1, 3.2, Look.Blinded); d.Goes(5, 3.5); d.Comes(9, 2.2); d.Goes(9, 2.8);
                    d.Players.Add(new PlayerRecord { Id = 8, Name = "Joined meanwhile" }); }),
                Part(4, 6, d => d.Is(1, 5, 3)),
            };
            HoleTimeline all = Build(Recorded(parts)), gap = Build(Recorded(parts), without: 1);
            Check(gap.Entity(7).Here(Ticks.From(1.9)) && !gap.Entity(7).Here(Ticks.From(2)), "what left during a lost block is gone from the last moment it was known");
            Check(!gap.Entity(8).Here(Ticks.From(2.9)) && gap.Entity(8).Here(Ticks.From(3)) && XAt(gap.Entity(8), 4) == 8.5f, "what came during it is there, where it was");
            Check(gap.Entity(1).Step(StepKind.Look, 0).Values.Last(v => v.Id == 1).Value == (int)Look.Blinded && gap.Entity(1).Step(StepKind.Look, 0).Times[1] == Ticks.From(3.2), "what changed during it has changed, at its own time");
            Check(gap.Entity(5).Here(Ticks.From(3.4)) && !gap.Entity(5).Here(Ticks.From(3.5)) && gap.Entity(9) == null, "so has something of the first state that left");
            Check(gap.Info.Players.Any(p => p.Name == "Joined meanwhile"), "and a new player has a name");
            Check(SameFrom(all, gap, 4 * Second), "from then on all is as it was");
        }

        /// <summary>Two changes in one tick, the second of them in a block that was lost.</summary>
        private static void SameMoment()
        {
            HoleTimeline gap = Build(Recorded(
                Part(0, 0, d => { d.Comes(1, 0); d.Comes(2, 0); d.Is(1, 0, 1); d.Looks(1, 0, Look.Visible); }),
                Part(0, 2, d => { d.Goes(2, 0); d.Looks(1, 0, Look.Blinded); d.Is(1, 0, 5); }),
                Part(2, 4)), without: 0);
            Check(!gap.Entity(2).Here(0) && !gap.Entity(2).Here(3 * Second), "something of the first state that left at once has left");
            Check(gap.Entity(1).Step(StepKind.Look, 0).Values[0].Value == (int)Look.Blinded && gap.Entity(1).Step(StepKind.Look, 0).Count == 1 && XAt(gap.Entity(1), 0) == 5, "and what changed at once has changed");

            gap = Build(Recorded(
                Part(0, 0, d => d.Comes(1, 0)),
                Part(0, 2, d => { d.Comes(7, 1); d.Is(7, 1, 7); d.Goes(7, 2); d.Goes(1, 2); }),
                Part(2, 4, d => { d.Comes(7, 2); d.Is(7, 2, 8); d.Comes(1, 2); }),
                Part(4, 6)), without: 1);
            Check(gap.Entity(7).Here(5 * Second) && XAt(gap.Entity(7), 5) == 8 && gap.Entity(1).Here(5 * Second), "what left at a segment's end and came back in that tick is there");

            int wrong = 0, changed = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var random = new Random(seed);
                List<SegmentData> parts = Recorded(World(random));
                int lost = random.Next(4);
                HoleTimeline all = Build(parts);
                wrong += SameFrom(all, Build(parts, lost), (lost + 1) * 4) ? 0 : 1;
                foreach (SegmentData part in parts)
                    part.Opening = null;
                changed += SameFrom(all, Build(parts), 0) ? 0 : 1;
            }
            Check(wrong == 0, $"no world is wrong after a lost block ({wrong} of 600)");
            Check(changed == 0, $"and with none lost openings change nothing ({changed} of 600)");
        }

        /// <summary>Five things come, go and change at random in segments of only four ticks, so most of it coincides.</summary>
        private static SegmentData[] World(Random random)
        {
            var here = new bool[6];
            var parts = Enumerable.Range(0, 6).Select(i => new SegmentData { Start = Math.Max(i - 1, 0) * 4, End = i * 4 }).ToArray();
            for (int tick = 0, i = 0; i < parts.Length; i++)
                for (int n = i == 0 ? 6 : random.Next(12); n > 0; n--)
                {
                    SegmentData to = parts[i];
                    tick = i == 0 ? 0 : random.Next(Math.Max(tick, to.Start), to.End + 1);
                    int id = 1 + random.Next(5), what = random.Next(4);
                    if (!here[id] || what == 0)
                    {
                        here[id] = !here[id];
                        to.Entities.Add(new EntitySample { Id = id, Time = tick, Kind = EntityKind.Effect, Here = here[id], Key = "x" });
                    }
                    if (!here[id])
                        continue;
                    // Whatever comes back is saved whole again.
                    to.Poses.Add(new PoseSample { Id = id, Time = tick, P = new Vector3(random.Next(9), 0, 0), R = Quaternion.identity });
                    to.Steps.Add(new StepSample { Id = id, Time = tick, Kind = StepKind.Look, Value = random.Next(9), Text = "" });
                }
            return parts;
        }

        // Loading from a file

        private static HoleTimeline Load(string path, Action<HoleIndex> change = null)
        {
            using var reader = ReplayReader.Open(path);
            HoleIndex hole = reader.ReadIndex(out _).Single();
            change?.Invoke(hole);
            return HoleTimeline.Load(reader, hole);
        }

        private static void Loading()
        {
            const string HoleDamaged = "This hole is damaged.";
            string match = Sample.Match(16, 60);
            HoleTimeline all = Load(match);
            List<ChunkRef> chunks = Chunks(match, out _);
            Check(all.Length == 60 * Second && all.LostBlocks == 0 && chunks.Count == 32 && all.Info.Players.Count == 16 && all.Info.Course == "Forest", "a whole match loads");

            // Chunk 0 is the hole's start, so segment 12, from 24 to 26 seconds, is chunk 13.
            HoleTimeline missing = Load(match, hole => hole.Chunks.RemoveAt(13));
            HoleTimeline broken = Load(Broken(match, chunks[13]));
            Check(SameFrom(all, missing, 26 * Second) && SameFrom(all, broken, 26 * Second), "losing one two-second block costs only those two seconds");
            Check(!SameFrom(all, missing, 25 * Second), "and those are lost");
            Check(missing.LostBlocks == 1 && broken.LostBlocks == 1 && broken.Length == all.Length, "a lost block is counted once, however it was lost");

            Check(Load(Broken(Broken(match, chunks[13]), chunks[14])).LostBlocks == 2 && Load(Broken(match, chunks[1])).LostBlocks == 1, "two in a row, and the first one");
            HoleTimeline last = Load(Broken(match, chunks[30]));
            Check(last.LostBlocks == 1 && last.Length == 60 * Second, "the last one counts too");
            Check(Load(match, hole => hole.Chunks.RemoveAt(30)).LostBlocks == 1, "even when it isn't listed");
            HoleTimeline noEnd = Load(match, hole => hole.Chunks.RemoveRange(20, 12));
            Check(noEnd.LostBlocks == 0 && noEnd.Length == 38 * Second && Load(Broken(match, chunks[31])).Length == 60 * Second, "without an end the last segment ends the hole");
            Check(Load(Cut(match, (int)chunks[20].Offset + 50)).Length == 38 * Second, "a file that was cut off plays up to there");

            HoleTimeline twice = Load(match, hole => hole.Chunks.Insert(9, hole.Chunks[5]));
            Check(twice.LostBlocks == 1 && SameFrom(all, twice, 0), "a segment that goes back in time is left out");

            Fails(() => Load(Broken(match, chunks[0])), "a hole with a damaged start", HoleDamaged);
            Fails(() => Load(match, hole => hole.Chunks.RemoveAt(0)), "a hole with no start", HoleDamaged);
            Fails(() => Load(WithBlocks(ByHandStart(end: 5))), "a first state that isn't the start", HoleDamaged);
            HoleTimeline big = Load(match, hole => hole.Chunks.InsertRange(20, Enumerable.Repeat(new ChunkRef { Type = ChunkType.Segment, Raw = 16 << 20 }, 17)));
            Check(big.IsCut && big.Length == 38 * Second && !all.IsCut, "a hole over 256 MB is shown up to there");
            Fails(() => Load(match, hole => hole.Chunks.InsertRange(1, Enumerable.Repeat(new ChunkRef { Type = ChunkType.Segment, Raw = 16 << 20 }, 17))), "one that is over it before anything came", "This hole is too big to open.");

            string small = Sample.TempPath("sbgreplay");
            Sample.WriteMatch(small, 3, 6);
            for (int i = 0; i < 300; i++)
            {
                string flipped = FlipBehindCrc(small, i);
                try
                {
                    Load(flipped);
                }
                catch (ReplayFormatException) { }
                File.Delete(flipped);
            }
        }

        private static string Broken(string path, ChunkRef chunk) => Changed(path, file =>
        {
            file[chunk.Offset + BlockHeader + chunk.Stored / 2] ^= 0x55;
            return file;
        });

        private static byte[] ByHandStart(int end) => Written(new HoleInfo()).Concat(Packed(new SegmentData { End = end })).ToArray();

        /// <summary>Small files made to claim memory or time.</summary>
        private static void HostileFiles()
        {
            Check(Unsafe.SizeOf<PoseSample>() + 4 == PoseTrack.Bytes && Unsafe.SizeOf<AnimSample>() + 4 == AnimTrack.Bytes && Unsafe.SizeOf<StepSample>() + 4 == StepTrack.Bytes
                  && Unsafe.SizeOf<NodeSample>() + 4 == NodeTrack.Bytes && Unsafe.SizeOf<LineSample>() + 4 == PointTrack.Bytes && Unsafe.SizeOf<CallSample>() + 4 == CallTrack.Bytes
                  && Unsafe.SizeOf<CameraSample>() + 4 == CameraTrack.Bytes, "samples are counted at their size");

            var budget = new MemoryBudget();
            int collections = GC.CollectionCount(2);
            for (int i = 0; i < 1000; i++)
                budget.LetGo(900_000);
            Check(GC.CollectionCount(2) == collections, "what a real match lets go of is left to the runtime");
            for (int i = 0; i < 5; i++)
                budget.LetGo(20_000_000);
            Check(GC.CollectionCount(2) == collections + 1, "100 MB of big pieces is collected");

            // One part of a thing moves every tick, 1.3 million times a block. Nothing takes more memory for its bytes.
            const int Many = 1_300_000;
            byte[] Filled(byte value, byte first)
            {
                var column = Enumerable.Repeat(value, Many).ToArray();
                column[0] = first;
                return column;
            }
            byte[] zeros = new byte[Many], track = Filled(1, 0), ticks = Filled(2, 0);
            var start = Written(new HoleInfo()).Concat(Packed(Part(0, 0, d => d.Comes(1, 0)))).ToArray();
            byte[][] columns = Enumerable.Range(0, 15).Select(i => i == 0 ? track : i == 1 ? V(1) : i < 4 ? U(0) : i == 4 ? ticks : zeros).ToArray();
            string bomb = WithBlocks(Enumerable.Range(-1, 7).Select(i => i < 0 ? start : ByHand(5, Many, columns, i * Many, Many)).ToArray());
            Check(new FileInfo(bomb).Length < 400_000, "a small file");
            HoleTimeline some = null;
            long peak = PeakOf(() => some = Load(bomb));
            Check(some.IsCut && some.Length >= Many && some.Length < 6 * Many && some.Length % Many == 0, $"a hole of millions of places is shown as far as there is room ({some.Length / Many} of 6 parts)");
            some = null;
            Check(peak < 1_000_000_000, $"never takes over 1 GB ({peak / 1e6:F0} MB)");

            var crowd = new SegmentData { End = 1 };
            for (int i = 0; i < 600_000; i++)
                crowd.Entities.Add(new EntitySample { Id = 2 + i, Here = true });
            string crowded = WithBlocks(start, Packed(crowd));
            peak = PeakOf(() => some = Load(crowded));
            Check(some.Entities.Count == ReplayLimits.MaxThings && some.HasMore, "of 600,000 things only the first are kept");
            Check(peak < 1_000_000_000, $"nor do they ({peak / 1e6:F0} MB)");

            // Something comes and goes all the time, then thousands of empty segments follow.
            var toggles = new SegmentData { End = 600_000 };
            for (int i = 0; i < 600_000; i++)
                toggles.Entities.Add(new EntitySample { Id = 7, Time = i, Here = i % 2 == 1 });
            var opening = new SegmentData { Entities = { toggles.Entities.Last() } };
            var blocks = new List<byte[]> { start, Packed(toggles) };
            for (int i = 0; i < 5000; i++)
                blocks.Add(Packed(new SegmentData { Start = 600_000 + i, End = 600_001 + i, Opening = opening }));
            string slow = WithBlocks(blocks.ToArray());
            var watch = Stopwatch.StartNew();
            HoleTimeline hole = Load(slow);
            Check(hole.LostBlocks == 0 && hole.Entity(7).Here(int.MaxValue) && watch.Elapsed.TotalSeconds < 1.5, $"thousands of segments load at once ({watch.Elapsed.TotalSeconds:F2} s)");

            string match = Sample.Match(16, 60);
            using var stream = new FailingStream(match);
            var reader = (ReplayReader)Activator.CreateInstance(typeof(ReplayReader), BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { stream, new ReplayInfo() }, null);
            HoleIndex index = reader.ReadIndex(out _)[0];
            stream.Fail = true;
            Fails(() => HoleTimeline.Load(reader, index), "a hole on a disk that is gone", "This file can't be opened.");
        }

        /// <summary>The most memory in use while something runs, over what was in use before.</summary>
        private static long PeakOf(Action action)
        {
            long before = GC.GetTotalMemory(true), peak = 0;
            bool done = false;
            var watcher = new Thread(() =>
            {
                while (!Volatile.Read(ref done))
                {
                    peak = Math.Max(peak, GC.GetTotalMemory(false));
                    Thread.Sleep(1);
                }
            });
            watcher.Start();
            try
            {
                action();
            }
            finally
            {
                Volatile.Write(ref done, true);
                watcher.Join();
            }
            return peak - before;
        }

        /// <summary>Fails to read once told to, as a disk that was unplugged does.</summary>
        private sealed class FailingStream : FileStream
        {
            internal bool Fail;

            internal FailingStream(string path) : base(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) { }

            public override int Read(byte[] array, int offset, int count) => Fail ? throw new IOException("gone") : base.Read(array, offset, count);
        }

        private static string WithBlocks(params byte[][] blocks)
        {
            // In memory first: a file is flushed to the disk after every block, which takes a while for thousands.
            var file = new MemoryStream();
            using (var writer = new ReplayWriter(file, new ReplayInfo()))
                for (int i = 0; i < blocks.Length; i++)
                    writer.Append(i == 0 ? ChunkType.HoleStart : ChunkType.Segment, 0, blocks[i], blocks[i].Length);
            string path = Sample.TempPath("sbgreplay");
            File.WriteAllBytes(path, file.ToArray());
            return path;
        }

        // The developer tool's inspect

        private static void Inspecting()
        {
            string match = Sample.Match(16, 60);
            List<ChunkRef> chunks = Chunks(match, out _);
            string text = Inspected(match);
            Check(new[] { "A made-up match", "Forest", "Hole 1", "16 players", "no blocks lost", "Poses", " KB ", "Records", "Player 16", "Joined", "Finished" }.All(text.Contains), "inspect shows the description, sizes, players and events");
            Check(Regex.IsMatch(text, @"\n  Poses .*\([1-9][0-9,]* corner marks, [1-9][0-9,]* jump marks\)"), "and the marks on the places");
            Check(Regex.IsMatch(text, @"\n  Spawned +[0-9]+ +[1-9]") && text.Contains("Spawned: ") && text.Contains(" Rocket") && text.Contains("Level: 60 Item box") && text.Contains(" MB in memory"), "and the things by kind");
            Check(Regex.IsMatch(text, @"\n  Item slots of [0-9]+ players, [1-9][0-9,]* changes"), "whether it has everyone's items");
            Check(Inspected(Broken(match, chunks[13])).Contains("1 block lost"), "a lost block");
            Check(Inspected(Broken(match, chunks[0])).Contains("This hole is damaged."), "a damaged hole");
            Check(Inspected(Cut(match, 100)).Contains("This file is damaged.") && Inspected("/nowhere").Contains("This file is no longer there."), "and a file it can't read");
            Check(Inspected(Cut(match, Front + 5000)).Contains("cut off"), "or not to its end");
            string small = Sample.TempPath("sbgreplay");
            Sample.WriteMatch(small, 3, 4);
            for (int i = 0; i < 60; i++)
            {
                string flipped = FlipBehindCrc(small, i);
                Inspected(flipped);
                File.Delete(flipped);
            }
        }

        private static string Inspected(string path)
        {
            var text = new StringWriter();
            Program.Inspect(path, text);
            return text.ToString();
        }

        // Size and speed

        private static void Sizes()
        {
            long small = new FileInfo(Sample.Match(16, 180)).Length, big = new FileInfo(Sample.Match(64, 180)).Length;
            Check(small < 1_600_000 && big < 6_000_000, $"sizes stay near the estimate ({small / 1e6:F2} and {big / 1e6:F2} MB)");
            SegmentData data = Sample.Segment(3, 64);
            var bytes = new ByteWriter();
            var watch = new Stopwatch();
            for (int i = 0; i < 5; i++)
            {
                bytes.Clear();
                watch.Restart();
                SegmentCodec.Pack(data, bytes);
            }
            Check(watch.Elapsed.TotalMilliseconds < 50, $"64 players pack quickly ({watch.Elapsed.TotalMilliseconds:F1} ms)");
        }
    }
}
