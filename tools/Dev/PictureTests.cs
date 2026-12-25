using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer.Dev
{
    /// <summary>The players' pictures, from the graphics card's bytes to a hole that is played.</summary>
    internal static partial class Tests
    {
        private static void PictureTests()
        {
            PicturesPack();
            PicturesHaveNumbers();
            PicturesTakeTurns();
            PicturesOfAMatch();
            PicturesFromBadFiles();
        }

        private static byte[] OneColour(byte red, byte green, byte blue)
        {
            var full = new byte[SmallPicture.FullBytes];
            for (int i = 0; i < full.Length; i += 4)
                (full[i], full[i + 1], full[i + 2], full[i + 3]) = (red, green, blue, 255);
            return SmallPicture.Pack(full);
        }

        private static void PicturesPack()
        {
            var full = new byte[SmallPicture.FullBytes];
            new Random(5).NextBytes(full);
            byte[] packed = SmallPicture.Pack(full), back = SmallPicture.Unpack(packed);
            int worst = Enumerable.Range(0, full.Length).Where(i => i % 4 != 3).Max(i => Math.Abs(full[i] - back[i]));
            Check(packed.Length == 8192 && worst <= 4, "a picture takes 8 KB, and no colour of it is further off than there is room for: " + worst);
            Check(Enumerable.Range(0, SmallPicture.Side * SmallPicture.Side).All(i => back[i * 4 + 3] == 255), "none of it can be seen through");
            Check(SmallPicture.Same(packed, SmallPicture.Pack(back)), "saving it again changes nothing");
            byte[] red = SmallPicture.Unpack(OneColour(255, 0, 0)), white = SmallPicture.Unpack(OneColour(255, 255, 255));
            Check(red[0] == 255 && red[1] == 0 && red[2] == 0 && white.All(b => b == 255), "red stays red, and white is all white");
            byte[] other = (byte[])packed.Clone();
            other[other.Length - 1] ^= 1;
            Check(!SmallPicture.Same(packed, other) && !SmallPicture.Same(packed, null) && SmallPicture.Same(packed, (byte[])packed.Clone()), "the smallest difference is one");
        }

        private static void PicturesHaveNumbers()
        {
            byte[] a = OneColour(200, 0, 0), b = OneColour(0, 200, 0);
            var numbers = new PictureNumbers();
            Check(!numbers.Knows(7, out _) && numbers.Learn(7, a, out PictureSample first) && first.Number == 0 && first.Picture == a, "a new picture is saved with its number");
            Check(numbers.Knows(7, out int known) && known == 0 && !numbers.Learn(7, (byte[])a.Clone(), out _), "and not again as long as it is the same");
            Check(numbers.Learn(8, (byte[])a.Clone(), out PictureSample shared) && shared.Number == 0 && shared.Picture == null, "someone else with the same one only gets the number");
            Check(numbers.Learn(7, b, out PictureSample changed) && changed.Number == 1 && changed.Picture == b, "a changed one is saved");
            Check(numbers.Learn(7, a, out PictureSample back) && back.Number == 0 && back.Picture == null, "and one that comes back only needs its number");
            var full = new PictureNumbers();
            bool all = true;
            for (int i = 0; i < PictureBook.Most; i++)
                all &= full.Learn((ulong)i, BitConverter.GetBytes(i).Concat(new byte[SmallPicture.Bytes - 4]).ToArray(), out _);
            Check(all && !full.Learn(5000, OneColour(0, 0, 255), out _) && !full.Knows(5000, out _), "no more are saved than are read");
        }

        private static void PicturesTakeTurns()
        {
            PictureTurn known = new PictureTurn { Known = true }, fresh = new PictureTurn();
            Check(fresh.IsDue(0) && fresh.IsBefore(null) && fresh.IsBefore(known) && !known.IsBefore(fresh) && !fresh.IsBefore(new PictureTurn()), "whoever has no picture yet comes first, or the first of two");
            fresh.Looked(0);
            Check(fresh.IsBefore(known) && !fresh.IsBefore(new PictureTurn()), "also after a look, but behind those without one");
            for (int i = 1; i < PictureTurn.SoonLooks; i++)
                fresh.Looked(1000 * i);
            int last = 1000 * (PictureTurn.SoonLooks - 1);
            Check(!fresh.IsDue(last + PictureTurn.Rarely - 1) && fresh.IsDue(last + PictureTurn.Rarely), "one whose picture doesn't come is looked at less often, but never given up");
            Check(known.IsBefore(fresh) && !fresh.IsBefore(known), "and no longer before those whose picture may have changed");
            fresh.Read = true;
            Check(!fresh.IsDue(int.MaxValue), "one that was read isn't looked at again in this hole");

            // One a second, holes of 30 seconds, a hundred players.
            var numbers = new HashSet<int>();
            for (int hole = 0; hole < 4; hole++)
            {
                PictureTurn[] all = Enumerable.Range(0, 100).Select(i => new PictureTurn { Known = numbers.Contains(i) }).ToArray();
                for (int second = 1; second <= 30; second++)
                {
                    int next = -1;
                    for (int i = 0; i < all.Length; i++)
                        if (all[i].IsDue(Ticks.From(second)) && all[i].IsBefore(next < 0 ? null : all[next]))
                            next = i;
                    all[next].Looked(Ticks.From(second));
                    all[next].Read = true;
                    numbers.Add(next);
                }
            }
            Check(numbers.Count == 100, "everyone in a crowd gets a turn, however short the holes are: " + numbers.Count);
        }

        /// <summary>A file with these on its holes.</summary>
        private static byte[] FileOf(params PictureSample[][] holes)
        {
            var file = new System.IO.MemoryStream();
            using (var pump = new SegmentPump(() => file, new ReplayInfo()))
            {
                for (int hole = 0; hole < holes.Length; hole++)
                {
                    pump.StartHole(hole, new HoleInfo(), Part(0, 0, d => { d.Comes(1, 0); d.Comes(2, 0); }), new ReplayInfo());
                    pump.Send(hole, Part(0, 2, d => d.Is(1, 1, 1)));
                    foreach (PictureSample sample in holes[hole])
                        pump.Send(hole, sample);
                    pump.Send(hole, Part(2, 4, d => d.Is(1, 3, 1)));
                    pump.EndHole(hole, Ticks.From(4), new ReplayInfo());
                }
                pump.Finish(new ReplayInfo());
            }
            return file.ToArray();
        }

        private static HoleTimeline Opened(byte[] file, int hole)
        {
            string path = Sample.TempPath("pictures");
            System.IO.File.WriteAllBytes(path, file);
            using var replay = new OpenReplay(path);
            replay.Open().Wait();
            return replay.Unpack(hole).Result;
        }

        private static void PicturesOfAMatch()
        {
            byte[] a = OneColour(200, 0, 0), b = OneColour(0, 200, 0);
            byte[] file = FileOf(
                new[] { new PictureSample { Id = 1, Number = 0, Picture = a }, new PictureSample { Id = 2, Number = 1, Picture = b } },
                new[] { new PictureSample { Id = 2, Number = 0 }, new PictureSample { Id = 1, Number = 1 }, new PictureSample { Id = 1, Number = 0 } },
                new PictureSample[0]);
            HoleTimeline first = Opened(file, 0), second = Opened(file, 1), third = Opened(file, 2);
            Check(first.Pictures.Count == 2 && first.Pictures[1].SequenceEqual(a) && first.Pictures[2].SequenceEqual(b), "each player of a hole has their picture");
            Check(second.Pictures[2].SequenceEqual(a), "a later hole has it from the first, whoever has which number there");
            Check(second.Pictures[1].SequenceEqual(a), "the last one of a hole counts");
            Check(third.Pictures.Count == 0 && new[] { first, second, third }.All(h => h.LostBlocks == 0 && h.Length == Ticks.From(4) && h.Entity(1) != null), "a hole without any plays like the others, and nothing else is changed by them");
            ReadBack(file, (reader, index) => Check(index.Chunks.Where(c => c.Type == ChunkType.Pictures).All(c => c.Raw < 8200), "a block is hardly more than its picture"));
        }

        private static void PicturesFromBadFiles()
        {
            var whole = new ByteWriter();
            new PictureSample { Id = 3, Number = 5, Picture = OneColour(1, 2, 3) }.Write(whole);
            byte[] block = whole.Buffer.Take(whole.Length).ToArray();
            bool Refused(byte[] bytes)
            {
                try
                {
                    PictureSample.Read(new ByteReader(bytes));
                    return false;
                }
                catch (ReplayFormatException)
                {
                    return true;
                }
            }
            // After the two numbers it is a block without a picture.
            Check(Enumerable.Range(0, block.Length).All(length => Refused(block.Take(length).ToArray()) == (length != 2)) && Refused(block.Append((byte)0).ToArray()), "a picture that is cut off or too long is refused");
            var number = new ByteWriter();
            number.VarS(1);
            number.VarU(PictureBook.Most);
            Check(Refused(number.Buffer.Take(number.Length).ToArray()), "and so is a number that no picture has");

            byte[] a = OneColour(200, 0, 0), b = OneColour(0, 200, 0);
            byte[] file = FileOf(
                new[] { new PictureSample { Id = 1, Number = 0, Picture = a }, new PictureSample { Id = 2, Number = 1, Picture = b }, new PictureSample { Id = 2, Number = 1, Picture = a } },
                new[] { new PictureSample { Id = 1, Number = 1 }, new PictureSample { Id = 2, Number = 77 } });
            Check(Opened(file, 0).Pictures[2].SequenceEqual(b), "a number that comes with two pictures keeps its first");
            Check(Opened(file, 1).Pictures.Count == 1, "someone whose picture isn't there has none");
            ReadBack(file, (reader, index) =>
            {
                List<HoleIndex> holes = reader.ReadIndex(out _);
                int at = holes[0].Chunks.FindIndex(c => c.Type == ChunkType.Pictures);
                ChunkRef lost = holes[0].Chunks[at];
                lost.Offset += 3;
                holes[0].Chunks[at] = lost;
                PictureBook book = PictureBook.Load(reader, holes);
                Check(book.Count == 1 && !book.Of(0).ContainsKey(1) && book.Of(0).ContainsKey(2) && book.Of(1).ContainsKey(1), "a damaged one costs only what is in it");
                Check(HoleTimeline.Load(reader, holes[0]).LostBlocks == 0, "and the hole has lost nothing by it");
                ChunkRef huge = lost;
                huge.Raw = ReplayLimits.MaxChunk;
                ChunkRef padded = lost;
                padded.Stored = ReplayLimits.MaxChunk;
                int before = ReplayReader.LargestArrayAsked = 0;
                PictureBook.Load(reader, new List<HoleIndex> { new HoleIndex { Chunks = Enumerable.Repeat(huge, 50).Append(padded).ToList() } });
                Check(ReplayReader.LargestArrayAsked == before, "one that says it is far bigger isn't even read");
            });
        }
    }
}
