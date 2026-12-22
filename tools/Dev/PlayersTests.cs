using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ReplayViewer.Dev
{
    /// <summary>What a replay shows of players and balls, and what it reads that from.</summary>
    internal static partial class Tests
    {
        private static void PlayersTests()
        {
            AnimationSetsAreKept();
        }

        private static void Moves(this SegmentData to, int id, double at, string set) =>
            to.Steps.Add(new StepSample { Id = id, Time = Ticks.From(at), Kind = StepKind.Animations, Text = set });

        /// <summary>The name of the set of animations a body uses is the first text that is saved as a step.</summary>
        private static void AnimationSetsAreKept()
        {
            Check((byte)StepKind.Animations == 13 && (byte)StepKind.Result == 12, "the number in the files");
            Check(new StepTrack().TextAt(5) == "", "no text in an empty track");

            SegmentData[] parts =
            {
                Part(0, 0, d => { d.Comes(1, 0, EntityKind.Player); d.Moves(1, 0, "Empty animator override"); }),
                Part(0, 2, d => { d.Moves(1, .5, "Dueling pistol"); d.Moves(1, 1.5, ""); d.Comes(2, 1, EntityKind.Player); d.Moves(2, 1, "Railgun"); }),
                Part(2, 4, d => { d.Moves(1, 3, "Größenwahn 🚀"); d.Goes(2, 3.5, EntityKind.Player); }),
                Part(4, 6),
            };
            SegmentData again = Again(parts[1]);
            Check(again.Steps.Select(s => (s.Id, s.Time, s.Kind, s.Value, s.Text)).SequenceEqual(new[]
                { (1, 5000, StepKind.Animations, 0, "Dueling pistol"), (1, 15000, StepKind.Animations, 0, ""), (2, 10000, StepKind.Animations, 0, "Railgun") }), "the text is the same after packing");

            List<SegmentData> recorded = Recorded(parts);
            string Texts(SegmentData opening) => string.Join("|", opening.Steps.OrderBy(s => s.Id).Select(s => s.Id + s.Text));
            Check(Texts(recorded[2].Opening) == "1|2Railgun" && Texts(recorded[3].Opening) == "1Größenwahn 🚀", "an opening has the last one of who is here: " + Texts(recorded[2].Opening) + " " + Texts(recorded[3].Opening));

            StepTrack sets = Build(recorded).Entity(1).Step(StepKind.Animations, 0);
            string At(StepTrack track, double at) => track.TextAt(Ticks.From(at));
            Check(sets.TextAt(-1) == "" && At(sets, 0) == "Empty animator override" && At(sets, .4) == "Empty animator override" && At(sets, .5) == "Dueling pistol" && At(sets, 2) == "" && At(sets, 6) == "Größenwahn 🚀",
                "and a timeline has it for any time");
            StepTrack gap = Build(Recorded(parts), without: 0).Entity(2).Step(StepKind.Animations, 0);
            Check(At(gap, 3) == "Railgun", "even when the block with the change was lost");

            string path = Sample.TempPath("sbgreplay");
            using (var writer = new ReplayWriter(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read), Sample.Info()))
                foreach (SegmentData part in recorded)
                {
                    var bytes = new ByteWriter();
                    if (part.End == 0)
                        new HoleInfo().Write(bytes);
                    SegmentCodec.Pack(part, bytes);
                    writer.Append(part.End == 0 ? ChunkType.HoleStart : ChunkType.Segment, 0, bytes.Buffer, bytes.Length);
                }
            HoleTimeline loaded = Load(path);
            Check(At(loaded.Entity(1).Step(StepKind.Animations, 0), 1) == "Dueling pistol" && At(loaded.Entity(1).Step(StepKind.Animations, 0), 5) == "Größenwahn 🚀" && At(loaded.Entity(2).Step(StepKind.Animations, 0), 1.2) == "Railgun",
                "and so does one from a file");
        }
    }
}
