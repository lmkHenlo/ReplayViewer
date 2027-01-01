using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// What one match or hole leaves behind for the next one: nothing. Most other tests begin with everything new, so they wouldn't
    /// see it if something stayed.
    /// </summary>
    internal static partial class Tests
    {
        private static void CarryOverTests()
        {
            FromHoleToHole();
            FromMatchToMatch();
            KeptAsTheyWere();
        }

        /// <summary>One thing of every kind, all of the player 7.</summary>
        private static SegmentData OneOfAll(int from, int to)
        {
            var data = new SegmentData { Start = from, End = to };
            data.Entities.Add(new EntitySample { Id = 7, Time = to, Kind = EntityKind.Effect, Here = true, Key = "x" });
            data.Poses.Add(new PoseSample { Id = 7, Time = to, R = Quaternion.identity });
            data.Anims.Add(new AnimSample { Id = 7, Time = to });
            data.Numbers.Add(new NumberSample { Id = 7, Time = to });
            data.Steps.Add(new StepSample { Id = 7, Time = to, Text = "" });
            data.Nodes.Add(new NodeSample { Id = 7, Time = to, R = Quaternion.identity });
            data.Shaders.Add(new ShaderSample { Id = 7, Time = to });
            data.Lines.Add(new LineSample { Id = 7, Time = to });
            data.Calls.Add(new CallSample { Id = 7, Time = to });
            data.Camera.Add(new CameraSample { Time = to, R = Quaternion.identity });
            data.Screen.Add(new ScreenSample { Time = to });
            data.Players.Add(new PlayerRecord { Id = 7 });
            return data;
        }

        private static void FromHoleToHole()
        {
            var state = new HoleState();
            var opening = new SegmentData();
            state.Begin(new SegmentData());
            state.Fold(OneOfAll(0, 100));
            state.WriteOpening(opening);
            Check(Lists(opening).Where(list => list != opening.Events).All(list => list.Count == 1), "the state of a hole has the last of every kind");

            state.Begin(new SegmentData());
            state.WriteOpening(opening);
            Check(Lists(opening).All(list => list.Count == 0) && opening.End == 0, "nothing of any kind goes from one hole to the next");

            state.Fold(OneOfAll(0, 100));
            state.Fold(new SegmentData { Start = 100, End = 200, Entities = { new EntitySample { Id = 7, Time = 150, Kind = EntityKind.Effect, Key = "" } } });
            state.WriteOpening(opening);
            Check(Lists(opening).Where(list => list != opening.Camera && list != opening.Screen && list != opening.Players).All(list => list.Count == 0), "what left takes all its values along");
        }

        private static void FromMatchToMatch()
        {
            MatchInputs On(int hole, int state, bool leaving = false) => new MatchInputs { InCourse = true, Connected = true, CourseHole = hole, State = state, Leaving = leaving };
            var outside = new MatchInputs { Connected = true };
            var phase = new MatchPhase();

            // The last signal that came. More than a few in one frame would go on forever.
            Signal Go(MatchInputs now)
            {
                Signal last = Signal.None, signal;
                for (int i = 0; i < 20 && (signal = phase.Step(now)) != Signal.None; i++)
                    last = signal;
                return last;
            }

            Go(On(0, 2));
            Go(On(0, 3, leaving: true));
            Go(outside);
            Check(phase.PartialReason == "left on hole 1", "a match is left: " + phase.PartialReason);
            Check(Go(On(0, 2)) == Signal.StartHole && Go(On(0, 3)) == Signal.None && phase.PartialReason == null, "the one after it is a whole one");

            Go(On(0, 6));
            Go(new MatchInputs { Connected = true, InCourse = true, State = 6, ChangingScene = true });
            Go(outside);
            Go(On(1, 2));
            Go(On(1, 3, leaving: true));
            Go(outside);
            Check(phase.PartialReason == "left on hole 2", "that the first hole was over says nothing of the second: " + phase.PartialReason);
        }

        /// <summary>What was saved comes back as it was, where nothing at all would look right as well.</summary>
        private static void KeptAsTheyWere()
        {
            var spots = new SavedSpots(Sample.TempPath("txt"));
            spots.Save(Cliff, "The cliff", 1, Pose(Vector3.one, 90, 10));
            Check(spots.TryGet(Cliff, 1, out CameraPose spot) && IsUnit(spot.R) && Same(spot, Pose(Vector3.one, 90, 10), .001), "a saved spot looks the way it did");
            spots.Flush(5000);

            var bursts = new List<BurstSample>();
            SegmentCodec.UnpackBursts(new ByteReader(PackBursts(0, 1, new BurstSample { Key = "k", R = QuarterTurn, S = Vector3.one })), bursts);
            Check(IsUnit(bursts[0].R), "a burst has a rotation");

            string file = Sample.File();
            ReplayInfo joined = Sample.Info();
            joined.WasHost = false;
            ReplayReader.SaveInfo(file, joined);
            using (ReplayReader reader = ReplayReader.Open(file))
                Check(!reader.Info.WasHost, "a match that was joined says so");

            SegmentData InTeam(int team, int end) => new SegmentData { End = end, Players = { new PlayerRecord { Id = 1, Name = "Mossy", Team = team } } };
            var hole = new HoleInfo();
            hole.Players.Add(new PlayerRecord { Id = 1, Name = "Mossy", Team = 1 });
            Check(HoleTimeline.Build(hole, new[] { new SegmentData(), InTeam(2, 10) }).Info.Players.Single().Team == 2, "who changes teams is in the new one");
        }
    }
}
