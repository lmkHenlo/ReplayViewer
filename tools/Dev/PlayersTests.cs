using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What a replay shows of players and balls, and what it reads that from.</summary>
    internal static partial class Tests
    {
        private static void PlayersTests()
        {
            AnimationSetsAreKept();
            WhoIsShown();
            WhatShowsOnThem();
            BallsAreShown();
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

        private static void Steps(this SegmentData to, int id, double at, StepKind kind, int value) =>
            to.Steps.Add(new StepSample { Id = id, Time = Ticks.From(at), Kind = kind, Value = value, Text = "" });

        /// <summary>Entity 1 of a hole of 6 seconds, seen from its first moment on.</summary>
        private static EntityTrack Someone(Action<SegmentData> fill, EntityKind kind = EntityKind.Player) =>
            Build(new[] { Part(0, 0, d => d.Comes(1, 0, kind)), Part(0, 6, fill) }).Entity(1);

        private static PlayerLook LookAt(EntityTrack player, double at) => PlayerLook.At(player, Ticks.From(at));

        private static void WhoIsShown()
        {
            EntityTrack plain = Someone(d => { d.Is(1, 0, 1); d.Looks(1, 0, Look.Visible); });
            Check(LookAt(plain, 0).Shown && LookAt(plain, 6).Shown && !LookAt(plain, 6).Faint, "a visible player is shown");
            Check(!LookAt(plain, -1).Shown, "but not from before the hole");

            EntityTrack away = Someone(d => { d.Is(1, 0, 1); d.Looks(1, 0, Look.Visible); d.Goes(1, 2, EntityKind.Player); d.Comes(1, 4, EntityKind.Player); });
            Check(LookAt(away, 1.9).Shown && !LookAt(away, 2).Shown && !LookAt(away, 3.9).Shown && LookAt(away, 4).Shown, "nor while they are away");

            Check(!LookAt(Someone(d => d.Looks(1, 0, Look.Visible)), 1).Shown, "someone without a place isn't shown");
            EntityTrack empty = Someone(d => d.Looks(1, 0, Look.Visible));
            empty.Pose = new PoseTrack();
            Check(!LookAt(empty, 1).Shown, "nor with a path that is empty");
            Check(!LookAt(Someone(d => d.Is(1, 0, 1)), 1).Shown, "nor when nothing says how they look");
            EntityTrack late = Someone(d => { d.Is(1, 0, 1); d.Looks(1, 3, Look.Visible); });
            Check(!LookAt(late, 2.9).Shown && LookAt(late, 3).Shown, "nor before the first time that does");

            EntityTrack hidden = Someone(d => { d.Is(1, 0, 1); d.Looks(1, 0, Look.KnockedOut); d.Looks(1, 1, Look.SmokeHidden); d.Looks(1, 2, Look.SmokeHidden | Look.Visible); d.Looks(1, 3, Look.Visible); });
            Check(!LookAt(hidden, 0).Shown, "one who isn't visible is hidden, whatever else is so");
            Check(LookAt(hidden, 1).Shown && LookAt(hidden, 1).Faint && LookAt(hidden, 2).Shown && LookAt(hidden, 2).Faint, "one hidden by smoke is a faint figure, whether the game shows them or not");
            Check(LookAt(hidden, 3).Shown && !LookAt(hidden, 3).Faint, "until the smoke is over");

            EntityTrack rider = Someone(d =>
            {
                d.Is(1, 0, 1);
                d.Poses.Add(new PoseSample { Id = 1, Time = Ticks.From(2), R = Quaternion.identity, Mark = Mark.Jump, Carrier = 9 });
                d.Poses.Add(new PoseSample { Id = 1, Time = Ticks.From(4), R = Quaternion.identity, Mark = Mark.Jump });
                d.Looks(1, 0, Look.Visible | Look.SmokeHidden);
            });
            Check(LookAt(rider, 1.99).Shown && LookAt(rider, 2).Shown && LookAt(rider, 3.99).Faint && LookAt(rider, 4).Shown, "someone who is carried looks as they did, wherever that is");
        }

        private static void WhatShowsOnThem()
        {
            EntityTrack player = Someone(d =>
            {
                d.Is(1, 0, 1);
                d.Looks(1, 0, Look.Visible);
                d.Looks(1, 1, Look.Visible | Look.Blinded);
                d.Looks(1, 2, Look.Visible | Look.KnockedOut | Look.AimingItem);
                d.Looks(1, 3, Look.Visible | Look.SpringBoots | (Look)(1 << 20));
                d.Looks(1, 4, 0);
                d.Steps(1, 1, StepKind.RightHand, 21);
                d.Steps(1, 2, StepKind.LeftHand, -7);
                d.Moves(1, 1, "Railgun");
            });
            PlayerLook At(double at) => LookAt(player, at);
            Check(!At(0).Blinded && !At(0).KnockedOut && !At(0).SpringBoots && At(1).Blinded && !At(1).KnockedOut && At(2).KnockedOut && !At(2).Blinded && !At(2).SpringBoots && At(3).SpringBoots && !At(3).KnockedOut,
                "blinded, knocked out and in spring boots, each when it was so");
            Check(At(0).Right == 0 && At(0).Left == 0 && At(1).Right == 21 && At(1).Left == 0 && At(2).Left == -7, "what is in each hand, any number a file may hold");
            Check(At(0).Animations == "" && At(1).Animations == "Railgun" && At(3.9).Animations == "Railgun", "and which animations they use, none for a file that doesn't say");
            Check(!At(4).Shown && At(4).Right == 0 && At(4).Animations == "", "of one who isn't shown nothing else is said");
        }

        private static void BallsAreShown()
        {
            bool Shown(EntityTrack ball, double at) => PlayerLook.OfBall(ball, Ticks.From(at));
            EntityTrack ball = Someone(d => { d.Is(1, 0, 1); d.Steps(1, 1, StepKind.Shown, 1); d.Steps(1, 2, StepKind.Shown, 0); d.Steps(1, 3, StepKind.Shown, 1); d.Goes(1, 4, EntityKind.Ball); }, EntityKind.Ball);
            Check(!Shown(ball, .9) && Shown(ball, 1) && !Shown(ball, 2) && Shown(ball, 3) && !Shown(ball, 4), "a ball shows while it is there and not hidden");
            Check(!Shown(Someone(d => d.Steps(1, 0, StepKind.Shown, 1), EntityKind.Ball), 1), "one without a place doesn't");
            Check(!Shown(Someone(d => d.Is(1, 0, 1), EntityKind.Ball), 1), "nor one that nothing is said about");
            Check(!Shown(Someone(d => { d.Is(1, 0, 1); d.Steps(1, 0, StepKind.Shown, 2); }, EntityKind.Ball), 1), "nor with a value that means nothing");
        }
    }
}
