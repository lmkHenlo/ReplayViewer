using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using File = System.IO.File;

namespace ReplayViewer.Dev
{
    /// <summary>The replay file: what goes in comes back, and anything damaged is refused or read up to the damage.</summary>
    internal static partial class Tests
    {
        private const int Front = 32784;
        private const int SlotStart = 16;
        private const int SlotBytes = 16384;
        private const int BlockHeader = 16;

        private static void FilesTests()
        {
            Bytes();
            BadBytes();
            RoundTrip();
            Notes();
            LongDescriptions();
            Blocks();
            Damaged();
            Refusals();
            Unfitting();
            TornWrites();
        }

        private static void Bytes()
        {
            byte[] digits = System.Text.Encoding.ASCII.GetBytes("123456789");
            Check(Crc32.Of(digits, 0, 9) == 0xCBF43926u, "CRC32 check value");
            Check(Crc32.Of(digits, 4, 5, Crc32.Of(digits, 0, 4)) == 0xCBF43926u, "CRC32 over two pieces");

            var w = new ByteWriter(4);
            WriteOneOfEach(w);
            var r = new ByteReader(w.Buffer, 0, w.Length);
            var raw = new byte[3];
            Check(r.U8() == 200 && r.U16() == 65000 && r.I32() == int.MinValue && r.U32() == uint.MaxValue && r.I64() == long.MinValue, "whole numbers come back");
            Check(r.F32() == -1.5f && float.IsNaN(r.F32()), "floats come back");
            Check(r.VarU() == 0 && r.VarU() == 127 && r.VarU() == 128 && r.VarU() == ulong.MaxValue, "unsigned variable numbers come back");
            Check(r.VarS() == 0 && r.VarS() == -1 && r.VarS() == 63 && r.VarS() == long.MinValue && r.VarS() == long.MaxValue, "signed variable numbers come back");
            Check(r.Text(64) == "Mossy 🚀" && r.Text(64) == "" && r.Text(4) == "abc", "texts come back, cut without splitting a pair");
            r.Bytes(raw, 0, 3);
            Check(raw.SequenceEqual(new byte[] { 2, 3, 4 }) && r.Left == 0, "raw bytes come back and nothing is left");
            Check(w.Buffer[0] == 200 && w.Buffer[1] == 0xE8 && w.Buffer[2] == 0xFD, "little-endian");

            w.Clear();
            Check(w.Length == 0, "Clear empties the writer");
            WriteOneOfEach(w);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                w.Clear();
                WriteOneOfEach(w);
            }
            Check(GC.GetAllocatedBytesForCurrentThread() - before == 0, "a grown writer allocates nothing");
        }

        private static readonly byte[] FivePlain = { 1, 2, 3, 4, 5 };

        private static void WriteOneOfEach(ByteWriter w)
        {
            w.U8(200);
            w.U16(65000);
            w.I32(int.MinValue);
            w.U32(uint.MaxValue);
            w.I64(long.MinValue);
            w.F32(-1.5f);
            w.F32(float.NaN);
            w.VarU(0);
            w.VarU(127);
            w.VarU(128);
            w.VarU(ulong.MaxValue);
            w.VarS(0);
            w.VarS(-1);
            w.VarS(63);
            w.VarS(long.MinValue);
            w.VarS(long.MaxValue);
            w.Text("Mossy 🚀", 64);
            w.Text(null, 64);
            w.Text("abc🚀", 4);
            w.Bytes(FivePlain, 1, 3);
        }

        private static void BadBytes()
        {
            ByteReader R(params byte[] data) => new ByteReader(data);
            Fails(() => R().U8(), "a byte past the end");
            Fails(() => R(1).U16(), "a u16 past the end");
            Fails(() => R(1, 2, 3).I32(), "an i32 past the end");
            Fails(() => R(1, 2, 3).F32(), "a float past the end");
            Fails(() => R(1, 2, 3, 4, 5, 6, 7).I64(), "an i64 past the end");
            Fails(() => R(0x80).VarU(), "a variable number that stops early");
            Fails(() => R(0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02).VarU(), "a variable number over 64 bits");
            Fails(() => R(11).Count(10), "a count over its limit");
            Check(R(10).Count(10) == 10, "a count at its limit");
            Fails(() => R(5, 65).Text(64), "a text longer than the bytes");
            Fails(() => R(3, 65, 66, 67).Text(2), "a text over its limit");
            Fails(() => R(2, 0xC3, 0x28).Text(64), "a text that isn't UTF-8");
            Fails(() => R(1, 2).Bytes(new byte[4], 0, 3), "raw bytes past the end");
            Fails(() => R(1, 2).Bytes(new byte[4], 0, -1), "a negative number of bytes");
            Fails(() => R(1, 2).Bytes(new byte[1], 0, 2), "more bytes than there is room for");
            Fails(() => new ByteReader(new byte[4], 2, 3), "a part that runs past its array");
        }

        private static void RoundTrip()
        {
            string f = Sample.File(note: "Mossy got me with a rocket on hole 3 🚀", holes: 2, segments: 3);
            using var r = ReplayReader.Open(f);
            List<HoleIndex> holes = r.ReadIndex(out bool cut);
            Check(r.Info.Note.EndsWith("🚀") && holes.Count == 2 && !cut, "description and holes come back");
            Check(Same(r.Info, Sample.Info("Mossy got me with a rocket on hole 3 🚀", 2)), "every part of the description comes back");
            Check(r.Info.StartedUtc.Kind == DateTimeKind.Utc, "the start time is UTC");
            for (int h = 0; h < holes.Count; h++)
            {
                List<ChunkRef> chunks = holes[h].Chunks;
                Check(holes[h].Hole == h && chunks.Select(c => c.Type).SequenceEqual(new[] { ChunkType.HoleStart, ChunkType.Segment, ChunkType.Segment, ChunkType.Segment, ChunkType.HoleEnd }), "blocks are filed by hole, in order");
                Check(chunks.Select((c, i) => r.Read(c).SequenceEqual(Sample.Block(h, i))).All(ok => ok), "and hold what was appended");
                Check(chunks.All(c => c.Stored < c.Raw), "packed smaller");
            }

            var empty = new ReplayInfo();
            Check(empty.Note == "" && empty.Course == "" && empty.GameVersion == "" && empty.ModVersion == "" && empty.Mode == ""
                  && empty.Result == "" && empty.PartialReason == "" && empty.Holes.Count == 0 && empty.Players.Count == 0, "a new description has no nulls");
            empty.Note = null;
            empty.Players = null;
            empty.Holes = new List<HoleSummary> { default };
            ReplayReader.SaveInfo(f, empty);
            using var again = ReplayReader.Open(f);
            Check(again.Info.Note == "" && again.Info.Players.Count == 0 && again.Info.Holes[0].Guid == "" && again.Info.Holes[0].Name == "", "nor does one that was read");

            var ids = Sample.Info(holes: 4);
            string[] guids = { "0123456789ABCDEF0123456789ABCDEF", "0123456789abcdefABCDEF0123456789", "not-an-id", "0123456789abcdef0123456789abcdeg" };
            for (int i = 0; i < 4; i++)
                ids.Holes[i] = new HoleSummary { Guid = guids[i], Name = "h" };
            ReplayReader.SaveInfo(f, ids);
            using var third = ReplayReader.Open(f);
            Check(third.Info.Holes.Select(h => h.Guid).SequenceEqual(guids), "hole ids come back exactly, whatever their form");
        }

        private static void Notes()
        {
            string f = Sample.File(note: "old", holes: 2);
            byte[] before = Tail(f, Front);
            byte[] front = File.ReadAllBytes(f);
            ReplayReader.SaveInfo(f, Noted(f, "new"));
            Check(NoteOf(f) == "new" && Tail(f, Front).SequenceEqual(before), "editing a note touches nothing else");
            Check(Slot(File.ReadAllBytes(f), 0).SequenceEqual(Slot(front, 0)), "nor the description before it");
            Damage(f, NewestSlot(f));
            Check(NoteOf(f) == "old", "a half-written description falls back to the one before");
            ReplayReader.SaveInfo(f, Noted(f, "third"));
            Check(NoteOf(f) == "third" && Slot(File.ReadAllBytes(f), 0).SequenceEqual(Slot(front, 0)), "and the damaged one is written over, not the good one");
            ReplayReader.SaveInfo(f, Noted(f, "fourth"));
            ReplayReader.SaveInfo(f, Noted(f, "fifth"));
            Check(NoteOf(f) == "fifth", "the slots take turns");

            ReplayReader.SaveInfo(f, Noted(f, new string('n', 400)));
            Check(NoteOf(f) == new string('n', 280), "a note is cut to 280 characters");

            Damage(f, SlotStart + 12);
            Damage(f, SlotStart + SlotBytes + 12);
            Refused(f, "This file is damaged.");
            Fails(() => ReplayReader.SaveInfo(f, new ReplayInfo()), "a note on a damaged file", "This file is damaged.");

            string open = Sample.File();
            using (ReplayReader.Open(open))
                ReplayReader.SaveInfo(open, Noted(open, "while open"));
            Check(NoteOf(open) == "while open", "a file someone has open can be edited");

            string live = Sample.TempPath("sbgreplay");
            using (var writer = new ReplayWriter(new FileStream(live, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read), Sample.Info("first")))
            {
                Check(NoteOf(live) == "first", "a file still being written opens");
                writer.Append(ChunkType.HoleStart, 0, Sample.Block(0, 0), 200);
                writer.SaveInfo(Sample.Info("after hole 1"));
                writer.Append(ChunkType.HoleEnd, 0, Sample.Block(0, 1), 210);
                writer.SaveInfo(Sample.Info("after hole 2"));
                using var r = ReplayReader.Open(live);
                Check(r.Info.Note == "after hole 2" && r.ReadIndex(out bool cut)[0].Chunks.Count == 2 && !cut, "saving and appending mix");
            }
        }

        private static void LongDescriptions()
        {
            string name = string.Concat(Enumerable.Repeat("𝄞", 40));
            List<string> names = NamesOf(Sample.File(players: 200, name: name));
            Check(names.Count == 200, "200 long names are shortened to fit, none dropped");
            Check(names.All(n => n.Length > 0 && n.Length % 2 == 0 && name.StartsWith(n, StringComparison.Ordinal)), "without splitting a character");

            using var r = ReplayReader.Open(Sample.File(holes: 255, segments: 0, players: 200, name: new string('€', 64)));
            Check(r.Info.Holes.Count == 255 && r.Info.Players.Count == 200 && r.Info.ReadsSame(), "hole names are shortened with them");
        }

        /// <summary>Hole names and player names are under one limit.</summary>
        private static bool ReadsSame(this ReplayInfo info) =>
            info.Players.All(p => p == info.Players[0]) && info.Holes.All(h => h.Name == info.Players[0]);

        private static void Blocks()
        {
            string f = Sample.File(holes: 2, segments: 3);
            Check(ReadsPast(f, (ChunkType)40), "unknown blocks are skipped");

            var noise = new byte[5000];
            new Random(1).NextBytes(noise);
            string g = Sample.TempPath("sbgreplay");
            using (var writer = new ReplayWriter(new FileStream(g, FileMode.CreateNew, FileAccess.ReadWrite), new ReplayInfo()))
            {
                writer.Append(ChunkType.Segment, 254, noise, noise.Length);
                writer.Append(ChunkType.Segment, 254, noise, 0);
                writer.Append(ChunkType.Segment, 3, new byte[16 << 20], 16 << 20);
                Throws<ArgumentException>(() => writer.Append(ChunkType.Segment, 0, new byte[(16 << 20) + 1], (16 << 20) + 1), "a block over 16 MB is not written");
                Throws<ArgumentException>(() => writer.Append(ChunkType.Segment, 256, noise, 1), "nor a hole over the limit");
            }
            using var r = ReplayReader.Open(g);
            List<HoleIndex> holes = r.ReadIndex(out bool cut);
            Check(!cut && holes.Select(h => h.Hole).SequenceEqual(new[] { 254, 3 }), "holes keep the order they were recorded in");
            Check(holes[0].Chunks[0].Stored == noise.Length && r.Read(holes[0].Chunks[0]).SequenceEqual(noise), "what doesn't pack is stored as it is");
            Check(r.Read(holes[0].Chunks[1]).Length == 0, "an empty block");
            Check(r.Read(holes[1].Chunks[0]).Length == 16 << 20, "a block of 16 MB");
        }

        private static void Damaged()
        {
            string f = Sample.File(note: "note", holes: 2, segments: 3);
            byte[] good = File.ReadAllBytes(f);
            List<ChunkRef> all = Chunks(f, out _);

            var cuts = CutPoints(good.Length, every: 997).Concat(Enumerable.Range(Front, good.Length - Front));
            bool wholeBlocks = true;
            foreach (int n in cuts)
            {
                string cutFile = Cut(f, n);
                OnlyFormatErrors(cutFile);
                if (n < Front)
                {
                    File.Delete(cutFile);
                    continue;
                }
                List<ChunkRef> left = Chunks(cutFile, out bool cut);
                int whole = all.Count(c => c.Offset + BlockHeader + c.Stored <= n);
                bool atEdge = n == Front || all.Any(c => c.Offset + BlockHeader + c.Stored == n);
                wholeBlocks &= left.Count == whole && cut == !atEdge;
                File.Delete(cutFile);
            }
            Check(wholeBlocks, "every block before a cut still reads, and the cut is reported");

            for (int i = 0; i < 2000; i++)
                ReadAndDelete(Flip(f, seed: i));
            for (int i = 0; i < 600; i++)
                ReadAndDelete(FlipBehindCrc(f, seed: i));
            Check(ReplayReader.LargestArrayAsked <= 16 << 20, "no damage claims more than a block's worth");

            FalseSizes(f, all[1]);

            foreach (int off in new[] { -1, 1 })
                Check(FirstReadFails(ClaimLength(f, all[1], 4, all[1].Raw + off), 1), "a block that unpacks to another size is damaged");
            Check(FirstReadFails(Sealed(SetByte(f, (int)all[1].Offset + 1, 9), all[1]), 1), "an unknown packing is damage");
            Check(FirstReadFails(Sealed(SetByte(f, (int)all[1].Offset + 1, 0), all[1]), 1), "so is a false one");
            Check(FirstReadFails(SetByte(f, (int)all[1].Offset + BlockHeader, (byte)(good[all[1].Offset + BlockHeader] ^ 1)), 1), "and a changed byte");
            using (var r = ReplayReader.Open(Sealed(SetByte(f, (int)all[1].Offset + 1, 9), all[1])))
                Check(r.ReadIndex(out bool cut).Count == 2 && !cut && r.Read(all[2]).SequenceEqual(Sample.Block(0, 2)), "in that one block only");
            using (var r = ReplayReader.Open(f))
            {
                Fails(() => r.Read(new ChunkRef { Offset = 1L << 40 }), "a block that isn't there");
            }

            // The CRC covers the header too: a block can't pass for another kind, or for another hole's.
            foreach ((int field, byte value) in new[] { (0, (byte)ChunkType.HoleEnd), (2, (byte)1) })
                using (var r = ReplayReader.Open(SetByte(f, (int)all[1].Offset + field, value)))
                    Fails(() => r.Read(all[1]), field == 0 ? "a block with a changed type" : "a block with a changed hole");
        }

        /// <summary>Blocks that claim false sizes under a good CRC are refused before anything is made for them.</summary>
        private static void FalseSizes(string f, ChunkRef block)
        {
            int before = ReplayReader.LargestArrayAsked;
            foreach ((int field, int value) in new[] { (4, 2_000_000_000), (8, 2_000_000_000), (4, -1), (8, -1), (4, (16 << 20) + 1), (8, (16 << 20) + 1) })
            {
                string path = Sealed(ClaimLength(f, block, field, value), block);
                ReplayReader.LargestArrayAsked = 0;
                Check(Chunks(path, out bool cutOff).Count == 1 && cutOff, "a false size ends the index there");
                using (var r = ReplayReader.Open(path))
                    Fails(() => r.Read(block), "a block with a false size");
                Check(ReplayReader.LargestArrayAsked == 0, $"a false size never claims memory (asked for {ReplayReader.LargestArrayAsked})");
                File.Delete(path);
            }
            using (var r = ReplayReader.Open(f))
                r.Read(block);
            Check(ReplayReader.LargestArrayAsked == block.Raw, "a sound block's arrays are counted");
            ReplayReader.LargestArrayAsked = Math.Max(before, block.Raw);
        }

        /// <summary>Puts a block's CRC right after its header or bytes were changed.</summary>
        private static string Sealed(string path, ChunkRef block) => Changed(path, file =>
        {
            SealBlock(file, (int)block.Offset, block.Stored);
            return file;
        });

        private static void SealBlock(byte[] file, int at, int stored)
        {
            var covered = file.Skip(at).Take(12).Concat(file.Skip(at + BlockHeader).Take(stored)).ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at + 12), Crc32.Of(covered, 0, covered.Length));
        }

        private static void ReadAndDelete(string path)
        {
            OnlyFormatErrors(path);
            File.Delete(path);
        }

        /// <summary>A description too full to take a note: hole ids kept as text don't shrink.</summary>
        private static void Unfitting()
        {
            string f = Sample.File();
            ReplayReader.SaveInfo(f, TextIds(230));
            byte[] before = File.ReadAllBytes(f);
            ReplayInfo noted = Noted(f, new string('n', 280));
            Fails(() => ReplayReader.SaveInfo(f, noted), "a note with no room", "This note doesn't fit in the file.");
            Check(File.ReadAllBytes(f).SequenceEqual(before), "and the file is left as it was");
            ReplayReader.SaveInfo(f, Noted(f, "short"));
            Check(NoteOf(f) == "short", "a shorter note still goes in");

            // More than the mod itself can write: every text and number as big as it goes. Only the names give way.
            var worst = new ReplayInfo
            {
                Note = new string('€', 280), Result = new string('€', 280), PartialReason = new string('€', 280),
                GameVersion = new string('€', 64), ModVersion = new string('€', 64), Course = new string('€', 64), Mode = new string('€', 64),
                Seconds = int.MaxValue, PlayerCount = 1000, CourseHoles = 255, Pinned = true,
            };
            for (int i = 0; i < 255; i++)
                worst.Holes.Add(new HoleSummary { Guid = i.ToString("x32"), Name = new string('€', 64), Number = int.MaxValue, Par = int.MaxValue, Seconds = int.MaxValue });
            for (int i = 0; i < 1000; i++)
                worst.Players.Add(new string('€', 64));
            ReplayReader.SaveInfo(f, worst);
            using var r = ReplayReader.Open(f);
            Check(r.Info.Holes.Count == 255 && r.Info.Players.Count == 1000 && r.Info.Note == worst.Note
                  && r.Info.Holes[254].Guid == worst.Holes[254].Guid, "255 holes, 1,000 players and a full note fit");

            var stream = new FileStream(Sample.TempPath("sbgreplay"), FileMode.CreateNew, FileAccess.ReadWrite);
            Fails(() => new ReplayWriter(stream, TextIds(255)).Dispose(), "a description with no room");
            Check(!stream.CanRead, "a writer that can't start closes its stream");
        }

        private static ReplayInfo TextIds(int holes)
        {
            var info = new ReplayInfo();
            for (int i = 0; i < holes; i++)
                info.Holes.Add(new HoleSummary { Guid = new string('z', 64), Name = "", Number = 1, Par = 3, Seconds = 1 });
            return info;
        }

        /// <summary>Fails a write halfway, as a full disk does.</summary>
        private sealed class TornStream : FileStream
        {
            internal bool Tear;

            internal TornStream(string path) : base(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read) { }

            public override void Write(byte[] array, int offset, int count)
            {
                if (!Tear || count <= BlockHeader)
                {
                    base.Write(array, offset, count);
                    return;
                }
                base.Write(array, offset, count - 1);
                throw new IOException("disk full");
            }
        }

        private static void TornWrites()
        {
            var noise = new byte[5000];
            new Random(2).NextBytes(noise);
            string path = Sample.TempPath("sbgreplay");
            var stream = new TornStream(path);
            using (var writer = new ReplayWriter(stream, new ReplayInfo()))
            {
                writer.Append(ChunkType.HoleStart, 0, Sample.Block(0, 0), 200);
                stream.Tear = true;
                Throws<IOException>(() => writer.Append(ChunkType.Segment, 0, noise, noise.Length), "a failed write is passed on");
                stream.Tear = false;
                writer.Append(ChunkType.HoleEnd, 0, Sample.Block(0, 1), 210);
            }
            using var r = ReplayReader.Open(path);
            List<HoleIndex> holes = r.ReadIndex(out bool cut);
            Check(!cut && holes[0].Chunks.Count == 2 && r.Read(holes[0].Chunks[1]).SequenceEqual(Sample.Block(0, 1)), "the block after a torn one is kept, and nothing is left over");
        }

        private static void Refusals()
        {
            string f = Sample.File();
            Refused(WithVersion(f, 2), "This replay was made by a newer version of the mod.");
            Refused(WithVersion(f, 0), "This file is damaged.");
            Refused(SetByte(f, 0, (byte)'X'), "This isn't a replay file.");
            Refused(Cut(f, 0), "This isn't a replay file.");
            Refused(Cut(f, 100), "This file is damaged.");
            Refused(SetByte(f, 12, 1), "This file is damaged.");
            Refused(Changed(f, file =>
            {
                int payload = SlotStart + 12;
                BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(payload + 1), long.MaxValue);
                BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(SlotStart + 8), Crc32.Of(file, payload, BitConverter.ToInt32(file, SlotStart + 4)));
                return file;
            }), "This file is damaged.");
            var empty = new byte[200001 * BlockHeader];
            for (int at = 0; at < empty.Length; at += BlockHeader)
                empty[at] = (byte)ChunkType.Segment;
            Check(Chunks(Changed(f, file => file.Take(Front).Concat(empty).ToArray()), out bool cut).Count == 200000 && cut, "a file of countless blocks is listed only so far");
            Refused(Sample.TempPath("sbgreplay"), "This file is no longer there.");
            Refused(Path.Combine(Sample.TempPath("folder"), "x"), "This file is no longer there.");
            Fails(() => ReplayReader.SaveInfo(Sample.TempPath("sbgreplay"), new ReplayInfo()), "a note on a missing file", "This file is no longer there.");
            using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Refused(f, "This file is in use by another program.");

            // A folder in a file's place is refused with the same error as denied access or a read-only file.
            string folder = Sample.TempPath("folder");
            Directory.CreateDirectory(folder);
            Refused(folder, "This file can't be opened.");
            Fails(() => ReplayReader.SaveInfo(folder, new ReplayInfo()), "a note with access denied", "This file can't be opened.");
            // Linux's view of this process's memory opens, then fails to read.
            if (File.Exists("/proc/self/mem"))
                Refused("/proc/self/mem", "This file can't be opened.");
        }

        // Helpers

        private static byte[] Tail(string path, int from) => File.ReadAllBytes(path).Skip(from).ToArray();

        private static byte[] Slot(byte[] file, int slot) => file.Skip(SlotStart + slot * SlotBytes).Take(SlotBytes).ToArray();

        private static ReplayInfo Noted(string path, string note)
        {
            using var r = ReplayReader.Open(path);
            r.Info.Note = note;
            return r.Info;
        }

        private static string NoteOf(string path)
        {
            using var r = ReplayReader.Open(path);
            return r.Info.Note;
        }

        private static List<string> NamesOf(string path)
        {
            using var r = ReplayReader.Open(path);
            return r.Info.Players;
        }

        private static bool Same(ReplayInfo a, ReplayInfo b) =>
            a.GameVersion == b.GameVersion && a.ModVersion == b.ModVersion && a.Course == b.Course && a.Mode == b.Mode
            && a.Result == b.Result && a.Note == b.Note && a.StartedUtc == b.StartedUtc && a.Seconds == b.Seconds
            && a.PlayerCount == b.PlayerCount && a.CourseHoles == b.CourseHoles && a.Holes.SequenceEqual(b.Holes)
            && a.Players.SequenceEqual(b.Players) && a.Pinned == b.Pinned && a.Partial == b.Partial && a.WasHost == b.WasHost
            && a.PartialReason == b.PartialReason;

        /// <summary>Where the used part of the newer description ends, less one: a byte of its payload.</summary>
        private static int NewestSlot(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            int second = SlotStart + SlotBytes;
            int at = BitConverter.ToUInt32(file, second) > BitConverter.ToUInt32(file, SlotStart) ? second : SlotStart;
            return at + 12 + BitConverter.ToInt32(file, at + 4) - 1;
        }

        private static void Damage(string path, int at)
        {
            byte[] file = File.ReadAllBytes(path);
            file[at] ^= 0x5A;
            File.WriteAllBytes(path, file);
        }

        private static string Changed(string path, Func<byte[], byte[]> change)
        {
            string copy = Sample.TempPath("sbgreplay");
            File.WriteAllBytes(copy, change(File.ReadAllBytes(path)));
            return copy;
        }

        private static IEnumerable<int> CutPoints(int length, int every)
        {
            for (int n = 0; n < length; n += every)
                yield return n;
        }

        private static string Cut(string path, int length) => Changed(path, file => file.Take(length).ToArray());

        private static string SetByte(string path, int at, byte value) => Changed(path, file => { file[at] = value; return file; });

        private static string WithVersion(string path, byte version) => SetByte(path, 8, version);

        private static string ClaimLength(string path, ChunkRef chunk, int field, int value) => Changed(path, file =>
        {
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan((int)chunk.Offset + field), value);
            return file;
        });

        /// <summary>The bytes in use: the header, the first description and the blocks. The rest is padding.</summary>
        private static int[] Used(byte[] file) =>
            Enumerable.Range(0, SlotStart + 12 + BitConverter.ToInt32(file, SlotStart + 4))
                .Concat(Enumerable.Range(Front, file.Length - Front)).ToArray();

        /// <summary>One byte changed, mostly where it matters.</summary>
        private static string Flip(string path, int seed) => Changed(path, file =>
        {
            var random = new Random(seed);
            int[] used = Used(file);
            int at = seed % 4 == 0 ? random.Next(file.Length) : used[random.Next(used.Length)];
            file[at] ^= (byte)(1 + random.Next(255));
            return file;
        });

        /// <summary>A few bytes of a description or a block changed and the CRC put right, as a hostile file would.</summary>
        private static string FlipBehindCrc(string path, int seed)
        {
            List<ChunkRef> chunks = Chunks(path, out _);
            return Changed(path, file =>
            {
                var random = new Random(seed);
                int pick = random.Next(chunks.Count + 1);
                bool slot = seed % 2 == 0 || pick == chunks.Count;
                int start = slot ? SlotStart + 12 : (int)chunks[pick].Offset + BlockHeader;
                int length = slot ? BitConverter.ToInt32(file, SlotStart + 4) : chunks[pick].Stored;
                for (int i = random.Next(3); i >= 0; i--)
                    file[start + random.Next(length)] = (byte)(random.Next(2) == 0 ? 0xFF : random.Next(256));
                if (slot)
                    BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(SlotStart + 8), Crc32.Of(file, start, length));
                else
                    SealBlock(file, (int)chunks[pick].Offset, length);
                return file;
            });
        }

        private static List<ChunkRef> Chunks(string path, out bool cutOff)
        {
            using var r = ReplayReader.Open(path);
            return r.ReadIndex(out cutOff).SelectMany(h => h.Chunks).ToList();
        }

        /// <summary>Reads all there is; a damaged file may only ever say so with a ReplayFormatException.</summary>
        private static void OnlyFormatErrors(string path)
        {
            try
            {
                using var r = ReplayReader.Open(path);
                foreach (ChunkRef chunk in r.ReadIndex(out _).SelectMany(h => h.Chunks))
                {
                    try { r.Read(chunk); }
                    catch (ReplayFormatException) { }
                }
            }
            catch (ReplayFormatException) { }
            catch (Exception e)
            {
                Check(false, "a damaged file threw " + e);
            }
        }

        private static bool FirstReadFails(string path, int block)
        {
            using var r = ReplayReader.Open(path);
            ChunkRef chunk = r.ReadIndex(out _)[0].Chunks[block];
            try { r.Read(chunk); }
            catch (ReplayFormatException) { return true; }
            return false;
        }

        /// <summary>Whether a block of another type between the others is left out and all the rest still read.</summary>
        private static bool ReadsPast(string path, ChunkType type)
        {
            List<ChunkRef> before = Chunks(path, out _);
            string copy = Changed(path, file =>
            {
                int at = (int)before[1].Offset;
                var extra = new byte[BlockHeader + 3];
                extra[0] = (byte)type;
                BinaryPrimitives.WriteInt32LittleEndian(extra.AsSpan(4), 3);
                BinaryPrimitives.WriteInt32LittleEndian(extra.AsSpan(8), 3);
                return file.Take(at).Concat(extra).Concat(file.Skip(at)).ToArray();
            });
            using var r = ReplayReader.Open(copy);
            List<ChunkRef> after = r.ReadIndex(out bool cut).SelectMany(h => h.Chunks).ToList();
            return !cut && after.Select(c => c.Type).SequenceEqual(before.Select(c => c.Type))
                        && r.Read(after[1]).SequenceEqual(Sample.Block(0, 1));
        }

        private static void Refused(string path, string sentence) =>
            Fails(() => ReplayReader.Open(path).Dispose(), "open", sentence);

        private static void Fails(Action action, string what, string sentence = null)
        {
            try
            {
                action();
                Check(false, what + " was accepted");
            }
            catch (ReplayFormatException e)
            {
                Check(sentence == null || e.Message == sentence, $"{what}: said '{e.Message}', not '{sentence}'");
            }
        }

        private static void Throws<T>(Action action, string what) where T : Exception
        {
            try
            {
                action();
                Check(false, what);
            }
            catch (T)
            {
                Check(true, what);
            }
        }
    }
}
