using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using File = System.IO.File;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// The replay library, on made-up files in a temporary folder. Above all: nothing is deleted that shouldn't be.
    /// </summary>
    internal static partial class Tests
    {
        private static readonly DateTime FirstMatch = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);

        private static void LibraryTests()
        {
            OverTheNumber();
            WhoRecordedIt();
            Scanning();
            ManyReplays();
            NotesAndPins();
            DeletedByThePlayer();
            DeletedAsListed();
            CleaningUp();
            CleaningUpLeavesAlone();
            ChangedBeforeDeleting();
            DoubtfulDescriptions();
            ReplaysInUse();
            SavedLast();
            ScanningWhileDeleting();
            CleaningUpBehindTheGame();
            CleaningUpAfterAMatch();
            RowTexts();
        }

        /// <summary>A folder with replays in it, a day apart unless said otherwise.</summary>
        private sealed class Shelf
        {
            internal readonly string Folder = NewFolder();
            internal readonly ReplayLibrary Library;

            internal Shelf(int mine = 0)
            {
                Directory.CreateDirectory(Folder);
                Library = new ReplayLibrary(Folder);
                for (int i = 1; i <= mine; i++)
                    Mine("mine " + i, i);
            }

            internal string PathOf(string name) => Path.Combine(Folder, name + ".sbgreplay");

            internal void List(string line) => File.AppendAllText(Path.Combine(Folder, RecordedHere.FileName), line + "\n");

            internal void Mine(string name, int day, bool pinned = false, bool partial = false)
            {
                Put(name, day, pinned, partial);
                List(RecordedHere.Line(name + ".sbgreplay", Day(day)));
            }

            /// <summary>One that isn't on the list, as if somebody had sent it.</summary>
            internal void Put(string name, int day, bool pinned = false, bool partial = false)
            {
                var file = new MemoryStream();
                using (new ReplayWriter(file, new ReplayInfo { StartedUtc = Day(day), Pinned = pinned, Partial = partial, Course = name }))
                    File.WriteAllBytes(PathOf(name), file.ToArray());
            }

            internal bool Has(params string[] names) => names.All(n => File.Exists(PathOf(n)));

            internal string Names() => string.Join(", ", Directory.GetFiles(Folder, "*.sbgreplay").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal));

            internal ReplayEntry Entry(string name) => Library.Scan().Single(e => e.Name == name + ".sbgreplay");

            /// <summary>What the clean-up says, warnings with a "!" in front.</summary>
            internal List<string> CleanUp(int keep, Func<bool> stopped = null)
            {
                var said = new List<string>();
                Library.DeleteOld(keep, stopped ?? (() => false), (line, isProblem) => said.Add((isProblem ? "!" : "") + line));
                return said;
            }
        }

        private static DateTime Day(int day) => FirstMatch.AddDays(day);

        private static ReplayEntry Made(string name, int day, bool pinned = false, bool here = true, string problem = null) => new ReplayEntry
        {
            Path = name, RecordedHere = here, Problem = problem,
            Info = problem != null ? null : new ReplayInfo { StartedUtc = Day(day), Pinned = pinned },
        };

        private static string NamesIn(IEnumerable<ReplayEntry> entries) => string.Join(", ", entries.Select(e => Path.GetFileNameWithoutExtension(e.Path)));

        private static void OverTheNumber()
        {
            var all = new List<ReplayEntry>();
            for (int i = 0; i < 101; i++)
                all.Add(Made("mine " + i, 200 - i));
            all.AddRange(new[] { Made("pinned 1", 0, pinned: true), Made("pinned 2", 300, pinned: true) });
            all.AddRange(new[] { Made("friend 1", 0, here: false), Made("friend 2", 1, here: false), Made("friend 3", 300, here: false) });
            all.Add(Made("damaged", 0, problem: "This file is damaged."));
            Check(NamesIn(Retention.Extra(all, 99)) == "mine 100, mine 99", "only your two oldest go, the oldest first: " + NamesIn(Retention.Extra(all, 99)));
            Check(Retention.Extra(all, 0).Count == 0 && Retention.Extra(all, -1).Count == 0, "0 keeps everything");
            Check(Retention.Extra(all, 101).Count == 0 && Retention.Extra(all, 10000).Count == 0, "at the number, or under it, nothing goes");
            Check(Retention.Extra(all, 1).Count == 100 && !Retention.Extra(all, 1).Contains(all[0]), "1 keeps your newest");
            Check(Retention.Extra(new List<ReplayEntry>(), 5).Count == 0, "nothing in, nothing out");

            ReplayEntry[] same = { Made("b", 1), Made("C", 1), Made("a", 1) };
            Check(NamesIn(Retention.Extra(same, 1)) == "C, b" && NamesIn(Retention.Extra(same.Reverse().ToList(), 1)) == "C, b", "those with one start go by name, whatever order they come in");
        }

        private static void WhoRecordedIt()
        {
            var shelf = new Shelf();
            RecordedHere list = RecordedHere.Read(shelf.Folder);
            Check(list.Problem == null && !list.Has("a.sbgreplay", Day(1)), "with no list nothing is recorded here, and that is no problem");
            Check(RecordedHere.Read(Path.Combine(shelf.Folder, "none")).Problem == null, "nor is it with no folder");
            Check(RecordedHere.Line("a.sbgreplay", Day(1)) == "a.sbgreplay|" + Day(1).Ticks.ToString(CultureInfo.InvariantCulture), "a line has the name and the start");

            shelf.List("old.sbgreplay");
            shelf.List(RecordedHere.Line("new.sbgreplay", Day(1)));
            shelf.List(RecordedHere.Line("twice.sbgreplay", Day(1)));
            shelf.List(RecordedHere.Line("twice.sbgreplay", Day(2)));
            string start = Day(1).Ticks.ToString(CultureInfo.InvariantCulture);
            foreach (string rubbish in new[]
                     {
                         "", "   ", "|", "|" + start, "a.sbgreplay|", "b.sbgreplay|x", "c.sbgreplay|" + start + "|", "d.sbgreplay|-" + start, "e.sbgreplay| " + start,
                         "f.sbgreplay|99999999999999999999999", "\0\0\0\0", "g.sbgreplayh.sbgreplay|" + start, "# my replays",
                     })
                shelf.List(rubbish);
            shelf.List(RecordedHere.Line("last.sbgreplay", Day(3)));
            list = RecordedHere.Read(shelf.Folder);
            Check(list.Has("old.sbgreplay", Day(7)) && list.Has("OLD.SBGReplay", Day(8)), "a line with only a name counts for that name, in any case");
            Check(list.Has("new.sbgreplay", Day(1)) && list.Has("NEW.sbgreplay", Day(1)) && !list.Has("new.sbgreplay", Day(1).AddTicks(1)), "one with a start only for a file with that start");
            Check(list.Has("twice.sbgreplay", Day(1)) && list.Has("twice.sbgreplay", Day(2)) && !list.Has("twice.sbgreplay", Day(3)), "a name can have been used twice");
            Check(!"abcdefgh".Any(c => list.Has(c + ".sbgreplay", Day(1))) && !list.Has("", Day(1)) && !list.Has("new.sbgreplay|" + start, Day(1)), "lines that make no sense count for nothing");
            Check(list.Has("last.sbgreplay", Day(3)) && list.Problem == null, "and don't cost the others");

            // The computer went off while a line was written.
            foreach (string cut in new[] { "cut.sbgreplay", RecordedHere.Line("cut.sbgreplay", Day(1)) })
            {
                string path = Path.Combine(shelf.Folder, RecordedHere.FileName);
                string before = File.ReadAllText(path);
                File.AppendAllText(path, cut);
                list = RecordedHere.Read(shelf.Folder);
                Check(!list.Has("cut.sbgreplay", Day(1)) && list.Has("last.sbgreplay", Day(3)), "a last line without its end counts for nothing: " + cut);
                File.WriteAllText(path, before.Replace("\n", "\r\n"));
                Check(RecordedHere.Read(shelf.Folder).Has("old.sbgreplay", Day(1)) && RecordedHere.Read(shelf.Folder).Has("last.sbgreplay", Day(3)), "either kind of line end will do");
                File.WriteAllText(path, before);
            }

            using (new FileStream(Path.Combine(shelf.Folder, RecordedHere.FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                list = RecordedHere.Read(shelf.Folder);
            Check(list.Problem != null && !list.Has("old.sbgreplay", Day(1)), "a list that can't be read counts for nothing, and says why");
            File.Delete(Path.Combine(shelf.Folder, RecordedHere.FileName));
            Directory.CreateDirectory(Path.Combine(shelf.Folder, RecordedHere.FileName));
            Check(RecordedHere.Read(shelf.Folder).Problem != null, "nor does a folder in its place");
        }

        private static void Scanning()
        {
            Check(new ReplayLibrary(Path.Combine(NewFolder(), "none")).Scan().Count == 0, "no folder, no replays");

            var shelf = new Shelf(3);
            shelf.Mine("pinned old", 0, pinned: true);
            shelf.Put("pinned new", 9, pinned: true);
            shelf.Put("friend", 2);
            shelf.Put("newer mod", 1);
            shelf.Put("damaged", 1);
            string newer = shelf.PathOf("newer mod"), damaged = shelf.PathOf("damaged");
            byte[] bytes = File.ReadAllBytes(newer);
            bytes[8] = 2;
            File.WriteAllBytes(newer, bytes);
            Damage(damaged, SlotStart + 12);
            File.WriteAllText(shelf.PathOf("a text"), "just text");
            File.WriteAllText(shelf.PathOf("empty"), "");
            // None of these is a replay.
            File.WriteAllText(Path.Combine(shelf.Folder, SavedSpots.FileName), "# spots");
            File.WriteAllText(shelf.PathOf("mine 1") + ".new", "x");
            Directory.CreateDirectory(Path.Combine(shelf.Folder, "reports"));
            File.WriteAllText(Path.Combine(shelf.Folder, "reports", "mine 1.sbgreplay.txt"), "x");
            Directory.CreateDirectory(shelf.PathOf("a folder"));
            File.Copy(shelf.PathOf("mine 1"), Path.Combine(shelf.Folder, "reports", "deeper.sbgreplay"));
            File.Move(shelf.PathOf("mine 2"), Path.Combine(shelf.Folder, "mine 2.SBGReplay"));

            List<ReplayEntry> all;
            using (new FileStream(shelf.PathOf("mine 3"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                all = shelf.Library.Scan();
            Check(NamesIn(all) == "pinned new, pinned old, friend, mine 2, mine 1, a text, damaged, empty, mine 3, newer mod", "pinned first, then newest first, those that can't be read last: " + NamesIn(all));
            string Problem(string name) => all.Single(e => Path.GetFileNameWithoutExtension(e.Path) == name).Problem;
            Check(Problem("damaged") == "This file is damaged." && Problem("a text") == "This isn't a replay file." && Problem("empty") == "This isn't a replay file."
                  && Problem("newer mod") == "This replay was made by a newer version of the mod." && Problem("mine 3") == "This file is in use by another program.", "damaged files are listed with the reason, not hidden");
            Check(all.All(e => (e.Info == null) == (e.Problem != null)), "each has a description or a reason");
            Check(all.Where(e => e.RecordedHere).Select(e => Path.GetFileNameWithoutExtension(e.Path)).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "mine 1", "mine 2", "pinned old" }), "whose they are");
            Check(all.First(e => e.Name.StartsWith("mine 1")).Bytes == new FileInfo(shelf.PathOf("mine 1")).Length && all.All(e => e.Path == Path.Combine(shelf.Folder, e.Name)), "how big they are, and where");
            all.Clear();
            Check(shelf.Library.Scan().Count == 10, "each list is a new one");
        }

        private static void ManyReplays()
        {
            var shelf = new Shelf(300);
            // As big as a long match, but without taking the room.
            for (int i = 1; i <= 300; i++)
                using (var file = new FileStream(shelf.PathOf("mine " + i), FileMode.Open))
                    file.SetLength(50_000_000);
            var clock = Stopwatch.StartNew();
            List<ReplayEntry> all = shelf.Library.Scan();
            Check(all.Count == 300 && all.All(e => e.Problem == null) && clock.Elapsed.TotalSeconds < 3, $"300 replays are listed from their fronts alone: {clock.ElapsedMilliseconds} ms");
            clock.Restart();
            List<string> said = shelf.CleanUp(99);
            Check(said.Count == 201 && clock.Elapsed.TotalSeconds < 5 && shelf.Library.Scan().Count == 99 && shelf.Has("mine 202", "mine 300") && !shelf.Has("mine 201"), $"and 201 of them deleted: {clock.ElapsedMilliseconds} ms");
        }

        /// <summary>What a failure says to the player. Null when it went well; anything but a sentence is a mistake.</summary>
        private static string Says(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (ReplayFormatException e)
            {
                return e.Message;
            }
        }

        private static void NotesAndPins()
        {
            string f = Sample.File(note: "old", holes: 2);
            byte[] blocks = Tail(f, Front);
            var library = new ReplayLibrary(Path.GetDirectoryName(f));
            ReplayEntry e = library.Scan().Single(x => x.Path == f);
            library.SetPinned(e, false);
            Check(!e.Info.Pinned && !InfoOf(f).Pinned && e.Info.Note == "old", "a pin comes off");
            library.SetNote(e, "Mossy got me 🚀");
            library.SetPinned(e, true);
            Check(e.Info.Pinned && e.Info.Note == "Mossy got me 🚀" && InfoOf(f).Pinned && NoteOf(f) == "Mossy got me 🚀", "notes and pins are in the file, and in the entry");
            ReplayInfo expected = Sample.Info("Mossy got me 🚀", 2);
            Check(Same(InfoOf(f), expected) && Tail(f, Front).SequenceEqual(blocks), "and nothing else is touched");

            void Note(string typed, string kept, string what)
            {
                library.SetNote(e, typed);
                Check(NoteOf(f) == kept && e.Info.Note == kept, what + ": " + e.Info.Note);
            }
            Note("  one\r\ntwo\tthree\nfour\u2028five \n", "one two three four five", "line breaks and tabs are spaces, and the ends are trimmed");
            Note(new string('n', 400), new string('n', 280), "a note is cut to 280 characters");
            Note("  " + new string('n', 279) + "🚀", new string('n', 279), "without splitting one, and not before the ends are trimmed");
            Note(new string('n', 279) + " more", new string('n', 279), "a cut doesn't leave a space");
            Note(null, "", "no note is an empty one");
            Note(" \n ", "", "and so is a blank one");

            // Somebody else changed it since the list was made.
            ReplayReader.SaveInfo(f, Noted(f, "from elsewhere"));
            library.SetPinned(e, false);
            Check(NoteOf(f) == "from elsewhere" && e.Info.Note == "from elsewhere", "a pin doesn't bring back an old note");

            // What goes wrong.
            library.SetNote(e, "kept");
            using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(Says(() => library.SetNote(e, "x")) == ReplayFormatException.InUse && Says(() => library.SetPinned(e, true)) == ReplayFormatException.InUse && e.Info.Note == "kept" && !e.Info.Pinned, "a file in use says so, and the entry stays as it is");
            ReplayReader.SaveInfo(f, TextIds(230));
            e = library.Scan().Single(x => x.Path == f);
            Check(Says(() => library.SetNote(e, new string('n', 280))) == ReplayFormatException.NoRoom && e.Info.Note == "" && NoteOf(f) == "", "a note with no room says so, and the entry says what the file says");
            string readOnly = Sample.File(note: "kept");
            if (WriteProtected(readOnly))
            {
                e = library.Scan().Single(x => x.Path == readOnly);
                Check(Says(() => library.SetNote(e, "x")) == ReplayFormatException.Protected && NoteOf(readOnly) == "kept" && e.Info.Note == "kept", "a write-protected file says so");
            }
            string replaced = Sample.File(note: "mine");
            e = library.Scan().Single(x => x.Path == replaced);
            ReplayInfo other = Sample.Info("theirs");
            other.StartedUtc = Day(40);
            ReplayReader.SaveInfo(replaced, other);
            Check(Says(() => library.SetNote(e, "x")) == ReplayFormatException.Replaced && NoteOf(replaced) == "theirs", "another replay in its place is left alone");
            Damage(replaced, NewestSlot(replaced));
            Damage(replaced, SlotStart + 12);
            Check(Says(() => library.SetNote(e, "x")) == ReplayFormatException.Damaged, "one that was damaged meanwhile says so");
            File.Delete(replaced);
            Check(Says(() => library.SetNote(e, "x")) == ReplayFormatException.Gone && Says(() => library.SetPinned(e, true)) == ReplayFormatException.Gone, "and one that is gone");

            foreach ((Exception from, string words) in new (Exception, string)[]
                     {
                         (new IOException("no", unchecked((int)0x80070020)), ReplayFormatException.InUse), (new IOException("no", unchecked((int)0x80070021)), ReplayFormatException.InUse),
                         (new IOException("no"), "other"), (new UnauthorizedAccessException(), "other"), (new ReplayFormatException(ReplayFormatException.NoRoom), ReplayFormatException.NoRoom),
                     })
                Check(ReplayReader.InWords(from, "other").Message == words, "every failure is a sentence: " + from.GetType().Name);
        }

        /// <summary>False where the one who runs the tests may write to everything.</summary>
        private static bool WriteProtected(string path)
        {
            File.SetAttributes(path, FileAttributes.ReadOnly);
            return (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
        }

        private static void DeletedByThePlayer()
        {
            var shelf = new Shelf(2);
            shelf.Mine("pinned", 3, pinned: true);
            shelf.Put("friend", 4);
            shelf.Put("damaged", 5);
            Damage(shelf.PathOf("damaged"), SlotStart + 12);
            string reports = Path.Combine(shelf.Folder, "reports");
            Directory.CreateDirectory(reports);
            foreach (string name in new[] { "pinned.sbgreplay.txt", "pinned.sbgreplay.watched.txt", "friend.sbgreplay.txt", "menu.txt" })
                File.WriteAllText(Path.Combine(reports, name), "x");
            ReplayEntry gone = shelf.Entry("mine 1");
            shelf.Library.Delete(shelf.Entry("pinned"));
            Check(shelf.Names() == "damaged, friend, mine 1, mine 2", "a pinned one goes, and only that: " + shelf.Names());
            Check(string.Join(", ", Directory.GetFiles(reports).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal)) == "friend.sbgreplay.txt, menu.txt", "with its reports");
            shelf.Library.Delete(shelf.Entry("friend"));
            shelf.Library.Delete(shelf.Entry("damaged"));
            shelf.Library.Delete(gone);
            Check(shelf.Names() == "mine 2", "so do one that somebody sent and one that can't be read: " + shelf.Names());
            Check(Says(() => shelf.Library.Delete(gone)) == null, "one that is gone already is fine");
            ReplayEntry nowhere = Made(Path.Combine(shelf.Folder, "no folder", "x.sbgreplay"), 1);
            Check(Says(() => shelf.Library.Delete(nowhere)) == null, "with its folder, too");

            ReplayEntry e = shelf.Entry("mine 2");
            using (new FileStream(e.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(Says(() => shelf.Library.Delete(e))?.Contains("in use") == true && shelf.Has("mine 2"), "a locked file says so, and stays");
            shelf.Put("mine 2", 30);
            Check(Says(() => shelf.Library.Delete(e)) == ReplayFormatException.Replaced && shelf.Has("mine 2"), "another replay in its place isn't the one that was meant");
            File.WriteAllText(e.Path, "not a replay");
            Check(Says(() => shelf.Library.Delete(e)) == ReplayFormatException.Replaced && shelf.Has("mine 2"), "nor is another file");

            File.Delete(e.Path);
            Directory.CreateDirectory(e.Path);
            Check(Says(() => shelf.Library.Delete(e)) == ReplayFormatException.CantOpen && Directory.Exists(e.Path), "nor is one that can't be looked at any more");
            Check(Says(() => shelf.Library.Delete(new ReplayEntry { Path = e.Path })) == ReplayFormatException.CantDelete && Directory.Exists(e.Path), "and a folder is never deleted");

            shelf.Mine("protected", 1);
            e = shelf.Entry("protected");
            if (WriteProtected(e.Path))
                Check(Says(() => shelf.Library.Delete(e)) == ReplayFormatException.Protected && shelf.Has("protected"), "a write-protected one says so");
        }

        /// <summary>A row that couldn't be read says nothing about what is there now.</summary>
        private static void DeletedAsListed()
        {
            var shelf = new Shelf(2);
            HeldReplays.Record(shelf.PathOf("mine 1"), HeldReplays.NextTurn());
            ReplayEntry saving = shelf.Entry("mine 1"), locked;
            HeldReplays.Close(shelf.PathOf("mine 1"), saved: true);
            using (new FileStream(shelf.PathOf("mine 2"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                locked = shelf.Entry("mine 2");
            Check(Says(() => shelf.Library.Delete(saving)) == ReplayFormatException.Readable && Says(() => shelf.Library.Delete(locked)) == ReplayFormatException.Readable && shelf.Has("mine 1", "mine 2"),
                "one that can be read by now isn't deleted before it is seen: " + shelf.Names());
            shelf.Library.Delete(shelf.Entry("mine 1"));
            Check(shelf.Names() == "mine 2", "with a new list it is");
        }

        private static void DoubtfulDescriptions()
        {
            // The pin is in the newest description, and that is damaged: what is left says there is none.
            var shelf = new Shelf(4);
            shelf.Library.SetPinned(shelf.Entry("mine 1"), true);
            Damage(shelf.PathOf("mine 1"), NewestSlot(shelf.PathOf("mine 1")));
            ReplayEntry e = shelf.Entry("mine 1");
            Check(e.Problem == null && !e.Info.Pinned && e.IsDoubtful && !shelf.Entry("mine 2").IsDoubtful, "one whose newest description is damaged is listed by the one before");
            List<string> said = shelf.CleanUp(1);
            Check(shelf.Names() == "mine 1, mine 4" && said.Count == 2, "and stays, as it could be pinned: " + shelf.Names());
            shelf.Library.SetNote(e, "again");
            Check(!e.IsDoubtful && !shelf.Entry("mine 1").IsDoubtful, "changing it writes over the damaged one");
            shelf.CleanUp(1);
            Check(shelf.Names() == "mine 4", "and then it is like any other: " + shelf.Names());

            // Nor does it count, as a pinned one wouldn't.
            shelf = new Shelf(3);
            shelf.Library.SetPinned(shelf.Entry("mine 3"), true);
            Damage(shelf.PathOf("mine 3"), NewestSlot(shelf.PathOf("mine 3")));
            Check(shelf.CleanUp(2).Count == 0 && shelf.Library.Scan().Count == 3, "it takes nobody's place: " + shelf.Names());

            // Damaged between the list and the delete.
            shelf = new Shelf(2);
            shelf.Library.SetNote(shelf.Entry("mine 1"), "x");
            shelf.CleanUp(1, () => { Damage(shelf.PathOf("mine 1"), NewestSlot(shelf.PathOf("mine 1"))); return false; });
            Check(shelf.Has("mine 1"), "nor does one go that was damaged since then: " + shelf.Names());

            // Zeros where the newest should be: the number of the other says that there was one.
            shelf = new Shelf(2);
            ReplayEntry second = shelf.Entry("mine 1");
            shelf.Library.SetNote(second, "x");
            shelf.Library.SetNote(second, "y");
            shelf.Library.SetPinned(second, true);
            byte[] bytes = File.ReadAllBytes(shelf.PathOf("mine 1"));
            Array.Clear(bytes, SlotStart + SlotBytes, SlotBytes);
            File.WriteAllBytes(shelf.PathOf("mine 1"), bytes);
            shelf.CleanUp(1);
            Check(!shelf.Entry("mine 1").Info.Pinned && shelf.Has("mine 1"), "or one that was wiped: " + shelf.Names());

            // What the recorder leaves: one description, both, or half of a block after them.
            shelf = new Shelf(3);
            shelf.Library.SetNote(shelf.Entry("mine 2"), "x");
            File.AppendAllText(shelf.PathOf("mine 3"), "half a block");
            Check(shelf.Library.Scan().All(one => one.Problem == null && !one.IsDoubtful) && shelf.CleanUp(1).Count == 2, "a replay with only one description is sound, and so is one that was cut off");
        }

        private static void SavedLast()
        {
            // Two matches finish in one frame, the newer one first. The clock was wrong for it.
            var shelf = new Shelf(3);
            shelf.Mine("newest", 0);
            HeldReplays.Record(shelf.PathOf("mine 3"), HeldReplays.NextTurn());
            HeldReplays.Record(shelf.PathOf("newest"), HeldReplays.NextTurn());
            HeldReplays.Close(shelf.PathOf("newest"), saved: true);
            HeldReplays.Close(shelf.PathOf("mine 3"), saved: true);
            shelf.CleanUp(1);
            Check(shelf.Names() == "mine 3, newest", "of two that finish together, the one that began last was saved last: " + shelf.Names());
            HeldReplays.Record(shelf.PathOf("mine 3"), HeldReplays.NextTurn());
            HeldReplays.Close(shelf.PathOf("mine 3"), saved: false);
            Check(HeldReplays.IsSavedLast(shelf.PathOf("newest")), "one that failed wasn't saved");

            string folder = NewFolder();
            MatchFile first = null, last = null;
            Logged(() =>
            {
                first = new MatchFile(folder, Coast(), null);
                last = new MatchFile(folder, Coast(), null);
                foreach (MatchFile file in new[] { last, first })
                {
                    OneHole(file, 1);
                    file.Finish(null);
                    file.Close(20000);
                }
            });
            Check(first.IsSaved && last.IsSaved && HeldReplays.IsSavedLast(Path.Combine(folder, last.Name)), "a match's file knows its turn");
        }

        private static void ScanningWhileDeleting()
        {
            var shelf = new Shelf(300);
            using var stop = new ManualResetEventSlim();
            int odd = 0, scans = 0;
            var scanning = new Thread(() =>
            {
                do
                {
                    odd += shelf.Library.Scan().Count(e => e.Problem != null);
                    scans++;
                }
                while (!stop.IsSet);
            });
            scanning.Start();
            List<string> said = shelf.CleanUp(5);
            stop.Set();
            scanning.Join();
            Check(odd == 0 && said.Count == 295 && said.All(s => !s.StartsWith("!")), $"a list that is made while files go has none of those: {odd} in {scans}, {said.Count} said");

            // On Windows a held file can't be read, and a file that is read can't be held.
            object files = typeof(ReplayLibrary).GetField("_files", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            System.Threading.Tasks.Task<int> scan;
            bool early;
            lock (files)
            {
                scan = System.Threading.Tasks.Task.Run(() => shelf.Library.Scan().Count);
                early = scan.Wait(200);
            }
            Check(!early && scan.Wait(20000) && scan.Result == 5, "nobody lists a file while it is being changed or deleted");
        }

        private static void CleaningUp()
        {
            var shelf = new Shelf(5);
            shelf.Mine("pinned", 0, pinned: true);
            shelf.Mine("partial", 6, partial: true);
            shelf.Put("friend", 0);
            Directory.CreateDirectory(Path.Combine(shelf.Folder, "reports"));
            foreach (string name in new[] { "mine 1", "mine 5" })
                File.WriteAllText(Path.Combine(shelf.Folder, "reports", name + ".sbgreplay.txt"), "x");
            File.WriteAllText(Path.Combine(shelf.Folder, "mine 1.txt"), "my own notes");
            Check(shelf.CleanUp(0).Count == 0 && shelf.CleanUp(6).Count == 0 && shelf.Library.Scan().Count == 8, "0 keeps all, and up to the number all stay");
            List<string> said = shelf.CleanUp(3);
            Check(shelf.Names() == "friend, mine 4, mine 5, partial, pinned", "the oldest go, partial ones count, pinned and friends' don't: " + shelf.Names());
            Check(said.SequenceEqual(new[] { 1, 2, 3 }.Select(i => $"Deleted mine {i}.sbgreplay to make room: ReplaysToKeep is 3.")), "one line for each, the oldest first: " + string.Join(" | ", said));
            Check(string.Join(", ", Directory.GetFiles(Path.Combine(shelf.Folder, "reports")).Select(Path.GetFileName)) == "mine 5.sbgreplay.txt" && File.Exists(Path.Combine(shelf.Folder, "mine 1.txt")), "their reports go with them, and nothing else");
            shelf.CleanUp(1);
            Check(shelf.Names() == "friend, partial, pinned", "1 keeps your newest: " + shelf.Names());
            Check(new Shelf().CleanUp(1).Count == 0, "an empty folder is fine");
            var none = new List<string>();
            new ReplayLibrary(Path.Combine(shelf.Folder, "none")).DeleteOld(1, () => false, (line, _) => none.Add(line));
            Check(none.Count == 0, "and so is none");
        }

        private static void CleaningUpLeavesAlone()
        {
            // A friend's file that has a name one of yours had.
            var shelf = new Shelf(3);
            shelf.Put("mine 1", 20);
            shelf.Put("mine 2", 0);
            Check(shelf.CleanUp(1).Count == 0 && shelf.Has("mine 1", "mine 2", "mine 3"), "a friend's file with your old name stays: " + shelf.Names());

            // The list as it was before it held starts, and one written by both.
            shelf = new Shelf();
            foreach (int i in new[] { 1, 2, 3 })
            {
                shelf.Put("old " + i, i);
                shelf.List("OLD " + i + ".sbgreplay");
            }
            shelf.Put("other", 0);
            shelf.Mine("new", 4);
            shelf.CleanUp(2);
            Check(shelf.Names() == "new, old 3, other", "names alone still count, in any case: " + shelf.Names());

            foreach (string how in new[] { "gone", "renamed", "a folder", "locked", "rubbish" })
            {
                shelf = new Shelf(3);
                string list = Path.Combine(shelf.Folder, RecordedHere.FileName);
                FileStream held = null;
                switch (how)
                {
                    case "gone": File.Delete(list); break;
                    case "renamed": File.Move(list, list + ".old"); break;
                    case "a folder": File.Delete(list); Directory.CreateDirectory(list); break;
                    case "locked": held = new FileStream(list, FileMode.Open, FileAccess.ReadWrite, FileShare.None); break;
                    default: File.WriteAllBytes(list, Encoding.UTF8.GetBytes("\0\0mine 1.sbgreplay\nmine 2.sbgreplay|\nmine 3.sbgreplay|12")); break;
                }
                List<string> said;
                using (held)
                    said = shelf.CleanUp(1);
                bool tells = how == "a folder" || how == "locked";
                Check(shelf.Library.Scan().Count == 3 && said.Count == (tells ? 1 : 0) && said.All(s => s.StartsWith("!") && s.Contains(RecordedHere.FileName)), $"with the list {how}, nothing is deleted: " + string.Join(" | ", said));
            }

            // Those that can't be read or deleted now.
            shelf = new Shelf(6);
            Damage(shelf.PathOf("mine 1"), SlotStart + 12);
            string elsewhere = Path.Combine(NewFolder(), "real.sbgreplay");
            Directory.CreateDirectory(Path.GetDirectoryName(elsewhere));
            File.Move(shelf.PathOf("mine 2"), elsewhere);
            bool linked = Link(elsewhere, shelf.PathOf("mine 2"));
            shelf.CleanUp(1);
            Check(File.Exists(elsewhere) && shelf.Has("mine 1") && (!linked || shelf.Has("mine 2")) && !shelf.Has("mine 5") && shelf.Has("mine 6"), "damaged ones and links stay, and so does what those lead to: " + shelf.Names());

            shelf = new Shelf(4);
            bool isProtected = WriteProtected(shelf.PathOf("mine 1"));
            var blocked = new List<string>();
            FileStream open = null;
            // Opened by another program after the list was made.
            blocked = shelf.CleanUp(1, () => { open ??= new FileStream(shelf.PathOf("mine 2"), FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; });
            open.Dispose();
            Check(shelf.Names() == (isProtected ? "mine 1, mine 2, mine 4" : "mine 2, mine 4"), "one that is in use or protected stays, and the rest goes on: " + shelf.Names());
            Check(blocked.Count(s => s == "!Couldn't delete mine 2.sbgreplay to make room: This file is in use by another program.") == 1 && blocked.Count(s => s.StartsWith("!")) == (isProtected ? 2 : 1), "with one warning each: " + string.Join(" | ", blocked));
        }

        private static bool Link(string to, string at)
        {
            using Process made = Process.Start("ln", $"-s \"{to}\" \"{at}\"");
            made.WaitForExit();
            return made.ExitCode == 0;
        }

        private static void ChangedBeforeDeleting()
        {
            // Runs something once, when the list is made and the first file is about to go.
            List<string> After(Shelf shelf, int keep, Action change)
            {
                bool done = false;
                return shelf.CleanUp(keep, () =>
                {
                    if (!done)
                    {
                        done = true;
                        change();
                    }
                    return false;
                });
            }

            var shelf = new Shelf(3);
            ReplayEntry e = shelf.Entry("mine 1");
            List<string> said = After(shelf, 1, () => shelf.Library.SetPinned(e, true));
            Check(shelf.Names() == "mine 1, mine 3" && said.Count == 1, "pinned since then stays: " + shelf.Names());
            shelf = new Shelf(3);
            After(shelf, 1, () => { ReplayInfo info = InfoOf(shelf.PathOf("mine 1")); info.Pinned = true; ReplayReader.SaveInfo(shelf.PathOf("mine 1"), info); });
            Check(shelf.Names() == "mine 1, mine 3", "by whomever: " + shelf.Names());
            shelf = new Shelf(3);
            e = shelf.Entry("mine 3");
            said = After(shelf, 2, () => shelf.Library.SetPinned(e, true));
            Check(shelf.Names() == "mine 1, mine 2, mine 3" && said.Count == 0, "one that isn't over the number any more, as a newer one was pinned, stays: " + shelf.Names());
            shelf = new Shelf(3);
            e = shelf.Entry("mine 2");
            After(shelf, 2, () => shelf.Library.Delete(e));
            Check(shelf.Names() == "mine 1, mine 3", "or as a newer one was deleted: " + shelf.Names());
            shelf = new Shelf(3);
            After(shelf, 1, () => shelf.Put("mine 1", 0));
            Check(shelf.Names() == "mine 1, mine 3", "one that was replaced stays: " + shelf.Names());
            shelf = new Shelf(3);
            said = After(shelf, 1, () => File.WriteAllText(shelf.PathOf("mine 1"), "something else"));
            Check(shelf.Names() == "mine 1, mine 3", "whatever it is now: " + shelf.Names());
            shelf = new Shelf(3);
            said = After(shelf, 1, () => File.Delete(shelf.PathOf("mine 1")));
            Check(shelf.Names() == "mine 3" && said.Count == 1, "one that is gone is nothing to talk about: " + string.Join(" | ", said));

            shelf = new Shelf(4);
            int asked = 0;
            shelf.CleanUp(1, () => ++asked > 1);
            Check(shelf.Names() == "mine 2, mine 3, mine 4", "and it stops when it is told to: " + shelf.Names());
        }

        private static void ReplaysInUse()
        {
            // Being recorded: not counted, not deleted, not changed.
            var shelf = new Shelf(4);
            HeldReplays.Record(shelf.PathOf("mine 4"), HeldReplays.NextTurn());
            HeldReplays.Record(shelf.PathOf("MINE 1"), HeldReplays.NextTurn());
            ReplayEntry e = shelf.Entry("mine 4");
            Check(e.Problem == ReplayFormatException.StillSaved && e.Info == null, "one that is being recorded says so: " + e.Problem);
            Check(Says(() => shelf.Library.SetPinned(e, true)) == ReplayFormatException.StillSaved && Says(() => shelf.Library.Delete(e)) == ReplayFormatException.StillSaved, "and can't be changed or deleted");
            shelf.CleanUp(1);
            Check(shelf.Names() == "mine 1, mine 3, mine 4", "it stays, however old, and doesn't count: " + shelf.Names());
            HeldReplays.Close(shelf.PathOf("mine 1"), saved: false);
            HeldReplays.Close(shelf.PathOf("mine 4"), saved: true);
            shelf.CleanUp(1);
            Check(shelf.Names() == "mine 4", "until it is closed: " + shelf.Names());

            // The clock was wrong: what was just saved has the oldest date.
            shelf = new Shelf(3);
            shelf.Mine("now", 0);
            HeldReplays.Record(shelf.PathOf("now"), HeldReplays.NextTurn());
            HeldReplays.Close(shelf.PathOf("now"), saved: true);
            Check(shelf.CleanUp(3).Count == 0 && shelf.Library.Scan().Count == 4, "what was just saved stays, whatever its date, and nothing goes instead: " + shelf.Names());
            shelf.Library.SetPinned(shelf.Entry("now"), true);
            shelf.Library.SetPinned(shelf.Entry("now"), false);
            Check(shelf.Library.Scan().Count == 4, "it can be pinned at once");

            shelf = new Shelf(3);
            using (var replay = new OpenReplay(shelf.PathOf("mine 1")))
            {
                replay.Open().Wait();
                Check(shelf.CleanUp(1).Count == 1 && shelf.Names() == "mine 1, mine 3", "one that is watched stays: " + shelf.Names());
                e = shelf.Entry("mine 1");
                Check(Says(() => shelf.Library.Delete(e)) == "You are watching this replay." && shelf.Has("mine 1"), "for the player, too, who is told why");
                shelf.Library.SetNote(e, "while watching");
                Check(NoteOf(e.Path) == "while watching", "but it can have a note");
                var again = new OpenReplay(shelf.PathOf("mine 1"));
                again.Dispose();
                again.Dispose();
                shelf.CleanUp(1);
                Check(shelf.Has("mine 1"), "one who stops watching doesn't speak for the other");
            }
            shelf.CleanUp(1);
            Check(shelf.Names() == "mine 3", "until it is closed: " + shelf.Names());
        }

        private static void CleaningUpBehindTheGame()
        {
            var shelf = new Shelf(30);
            WriteProtected(shelf.PathOf("mine 1"));
            var cleanup = new Cleanup(shelf.Folder);
            List<string> lines = Logged(() =>
            {
                for (int i = 0; i < 20; i++)
                    cleanup.Start(10);
                Check(cleanup.Flush(20000) && _lines.Count == 0, "it says nothing from its own thread");
                cleanup.Look();
                Check(_lines.Count == 1, "one line in a frame");
                for (int i = 0; i < 100; i++)
                    cleanup.Look();
            });
            List<string> deleted = lines.Where(l => l.StartsWith("Info: Deleted ")).ToList();
            Check(deleted.Distinct().Count() == deleted.Count && deleted.Count == 30 - shelf.Library.Scan().Count && deleted.Count >= 19 && shelf.Has("mine 21", "mine 30"), "each is deleted and told once, however often it is asked: " + deleted.Count);

            shelf = new Shelf(3);
            cleanup = new Cleanup(shelf.Folder);
            lines = Logged(() =>
            {
                cleanup.Stop();
                cleanup.Start(1);
                cleanup.Flush(20000);
                cleanup.Look();
            });
            Check(shelf.Library.Scan().Count == 3 && lines.Count == 0, "once the game quits it doesn't begin");

            string inTheWay = Sample.TempPath("txt");
            File.WriteAllText(inTheWay, "");
            cleanup = new Cleanup(inTheWay);
            lines = Logged(() =>
            {
                cleanup.Start(1);
                cleanup.Flush(20000);
                cleanup.Stop();
            });
            Check(lines.Count <= 1 && lines.All(l => l.StartsWith("Warning: ")), "a folder that can't be read costs a line at most, and stopping says what waits: " + string.Join(" | ", lines));
        }

        /// <summary>What the file of a match does for all this.</summary>
        private static void CleaningUpAfterAMatch()
        {
            string folder = NewFolder();
            MatchFile file = null;
            Logged(() =>
            {
                file = new MatchFile(folder, Coast(), null);
                OneHole(file, 1);
                Until(() => file.Name != null && File.Exists(Path.Combine(folder, file.Name)) && new FileInfo(Path.Combine(folder, file.Name)).Length > Front);
                Check(new ReplayLibrary(folder).Scan().Single().Problem == ReplayFormatException.StillSaved && !file.IsSaved, "a match that is being recorded is known as such");
                file.Finish(null);
                file.Close(20000);
            });
            ReplayEntry e = new ReplayLibrary(folder).Scan().Single();
            Check(file.IsSaved && e.Problem == null && e.RecordedHere, "and when it is saved it is one of yours");
            Check(File.ReadAllText(Path.Combine(folder, RecordedHere.FileName)) == RecordedHere.Line(file.Name, Coast().StartedUtc) + Environment.NewLine, "the list has its start");

            string blocked = Sample.TempPath("txt");
            File.WriteAllText(blocked, "in the way");
            Logged(() =>
            {
                file = new MatchFile(blocked, Coast(), null);
                file.Finish(null);
                file.Close(20000);
            });
            Check(file.Failed && !file.IsSaved, "one that failed isn't saved");
        }

        private static void RowTexts()
        {
            ReplayInfo Info(int holes = 9, int of = 9, int players = 8, string mode = "Free for all", string partial = null, string version = "SBG 1.5.1-868-steam")
            {
                var info = new ReplayInfo { CourseHoles = of, PlayerCount = players, Mode = mode, Partial = partial != null, PartialReason = partial ?? "", GameVersion = version };
                for (int i = 0; i < holes; i++)
                    info.Holes.Add(new HoleSummary { Name = "" });
                return info;
            }
            foreach ((ReplayInfo info, string text) in new[]
                     {
                         (Info(5, 9, 16), "5 of 9 holes, 16 players"), (Info(mode: "Teams"), "9 holes, teams, 8 players"), (Info(1, 1, 1), "1 hole, 1 player"), (Info(1, 9, 1), "1 of 9 holes, 1 player"),
                         (Info(3, 0, 2), "3 holes, 2 players"), (Info(3, 2, 2), "3 holes, 2 players"), (Info(0, 9, 2), "0 of 9 holes, 2 players"), (Info(mode: ""), "9 holes, 8 players"), (Info(mode: null), "9 holes, 8 players"),
                     })
                Check(RowText.Holes(info) == text, "holes: " + RowText.Holes(info));

            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                foreach (string culture in new[] { "", "de-DE", "ar-SA", "th-TH" })
                {
                    CultureInfo.CurrentCulture = new CultureInfo(culture);
                    var now = new DateTime(2026, 12, 24, 20, 0, 0, DateTimeKind.Local);
                    foreach ((DateTime local, string text) in new[]
                             {
                                 (new DateTime(2026, 12, 24, 18, 31, 0), "Today, 6:31 PM"), (new DateTime(2026, 12, 24, 0, 0, 0), "Today, 12:00 AM"), (new DateTime(2026, 12, 23, 23, 59, 0), "Yesterday, 11:59 PM"),
                                 (new DateTime(2026, 12, 23, 9, 5, 0), "Yesterday, 9:05 AM"), (new DateTime(2026, 12, 22, 23, 59, 0), "Dec 22"), (new DateTime(2026, 12, 17, 12, 0, 0), "Dec 17"), (new DateTime(2025, 12, 17, 12, 0, 0), "Dec 17, 2025"),
                                 (new DateTime(2026, 12, 25, 12, 0, 0), "Dec 25"), (new DateTime(2027, 1, 2, 12, 0, 0), "Jan 2, 2027"),
                             })
                    {
                        string said = RowText.Date(DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime(), now);
                        Check(said == text, $"dates with '{culture}': {said}");
                    }
                    Check(RowText.Date(now.ToUniversalTime(), now.ToUniversalTime()) == "Today, 8:00 PM", "whichever time now is given in");
                }
                var newYear = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Local);
                Check(RowText.Date(newYear.AddHours(-11).ToUniversalTime(), newYear) == "Yesterday, 11:00 PM", "yesterday can be last year");
                Check(RowText.Date(new DateTime(0, DateTimeKind.Utc), newYear).Length > 0 && RowText.Date(DateTime.MaxValue, newYear).Length > 0, "a file can say any date");
            }
            finally { CultureInfo.CurrentCulture = before; }

            const string v = "SBG 1.5.1-868-steam", older = "Older game version: holes may look different", newer = "Newer game version: holes may look different";
            foreach ((ReplayInfo info, string text) in new[]
                     {
                         (Info(), ""), (Info(partial: "joined on hole 5"), "Partial: joined on hole 5"), (Info(partial: ""), "Partial"), (Info(version: "SBG 1.5.0-850-steam"), older), (Info(version: "SBG 1.5.1-99-steam"), older),
                         (Info(version: "SBG 1.5.1-869-steam"), newer), (Info(version: "SBG 1.10.0-1-steam"), newer), (Info(version: "SBG 1.5.1-868-other"), ""), (Info(version: "SBG 1.5.1"), ""), (Info(version: ""), ""), (Info(version: null), ""),
                         (Info(version: "?"), ""), (Info(version: "SBG 99999999999999.1.1-1"), ""), (Info(partial: "left on hole 2", version: "SBG 1.5.0-850-steam"), "Partial: left on hole 2"),
                     })
                Check(RowText.Tag(info, v) == text, "tags: " + RowText.Tag(info, v));
            Check(RowText.Tag(Info(), null) == "" && RowText.Tag(Info(), "?") == "", "no tag when this version isn't known");
        }
    }
}
