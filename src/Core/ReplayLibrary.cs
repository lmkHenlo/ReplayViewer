using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ReplayViewer
{
    /// <summary>A file in the list of replays.</summary>
    internal sealed class ReplayEntry
    {
        internal string Path;
        /// <summary>Null when it can't be read.</summary>
        internal ReplayInfo Info;
        /// <summary>Why it can't be read, in a sentence for the player. Null when it can.</summary>
        internal string Problem;
        /// <summary>It was recorded on this computer, as far as is known: only then may it be deleted to make room.</summary>
        internal bool RecordedHere;
        /// <summary>Its newest description is damaged, so it may have been pinned: it isn't deleted to make room either.</summary>
        internal bool IsDoubtful;
        internal long Bytes;
        /// <summary>When the file was last written: all that is known of one that can't be read.</summary>
        internal DateTime WrittenUtc;

        internal string Name => System.IO.Path.GetFileName(Path);
    }

    /// <summary>
    /// The replays in a folder: lists them, keeps their notes and pins, and deletes them. Works on any thread and waits for the
    /// disk. What goes wrong is a <see cref="ReplayFormatException"/> with a sentence for the player.
    /// </summary>
    internal sealed class ReplayLibrary
    {
        /// <summary>How often the clean-up looks again when files change under its hands. Then they stay until the next match.</summary>
        private const int MostLooks = 20;

        private enum Outcome { Deleted, Stays, Changed }

        /// <summary>
        /// Held while a file is changed or deleted, whichever library does it, so that a pin comes either before a file is
        /// looked at for the last time or after it is gone.
        /// </summary>
        private static readonly object _files = new object();
        /// <summary>How many changes there have been. A list from before the last one can't say any more what is over the number.</summary>
        private static int _changes;

        private readonly string _folder;

        internal ReplayLibrary(string folder) => _folder = folder;

        /// <summary>
        /// Every replay in the folder: pinned ones first, then the newest, and those that can't be read last. Reads only the
        /// front of each. Those that go meanwhile aren't in it. The list and what is in it are the caller's own.
        /// </summary>
        internal List<ReplayEntry> Scan() => Scan(RecordedHere.Read(_folder));

        private List<ReplayEntry> Scan(RecordedHere list)
        {
            var all = new List<ReplayEntry>();
            foreach (FileInfo file in Files())
                if (string.Equals(file.Extension, ReplayNames.Extension, StringComparison.OrdinalIgnoreCase))
                {
                    ReplayEntry entry;
                    // One at a time, so that nobody waits for the whole folder. On Windows the clean-up can't hold a file that is
                    // read here, nor can one that it holds be read.
                    lock (_files)
                        entry = EntryOf(file, list);
                    if (entry != null)
                        all.Add(entry);
                }
            all.Sort(InOrder);
            return all;
        }

        private FileInfo[] Files()
        {
            try
            {
                return new DirectoryInfo(_folder).GetFiles();
            }
            catch (DirectoryNotFoundException)
            {
                return Array.Empty<FileInfo>();
            }
            catch (Exception e)
            {
                throw new ReplayFormatException(ReplayFormatException.NoFolder, e);
            }
        }

        /// <summary>Null when the file is gone.</summary>
        private ReplayEntry EntryOf(FileInfo file, RecordedHere list)
        {
            var entry = new ReplayEntry { Path = Path.Combine(_folder, file.Name) };
            try
            {
                entry.Bytes = file.Length;
                entry.WrittenUtc = file.LastWriteTimeUtc;
                if (HeldReplays.IsRecorded(entry.Path))
                    throw new ReplayFormatException(ReplayFormatException.StillSaved);
                Read(entry);
                // What a link leads to can be anywhere, and anyone's.
                entry.RecordedHere = (file.Attributes & FileAttributes.ReparsePoint) == 0 && list.Has(file.Name, entry.Info.StartedUtc);
            }
            catch (Exception e)
            {
                if (!File.Exists(entry.Path))
                    return null;
                entry.Info = null;
                entry.Problem = ReplayReader.InWords(e, ReplayFormatException.CantOpen).Message;
            }
            return entry;
        }

        /// <summary>The order of <see cref="Scan()"/>.</summary>
        internal static int InOrder(ReplayEntry a, ReplayEntry b)
        {
            int Group(ReplayEntry one) => one.Info == null ? 2 : one.Info.Pinned ? 0 : 1;
            int order = Group(a).CompareTo(Group(b));
            return order != 0 ? order : a.Info == null ? Retention.ByName(a, b) : Retention.NewestFirst(a, b);
        }

        private static ReplayInfo Read(string path)
        {
            using ReplayReader reader = ReplayReader.Open(path);
            return reader.Info;
        }

        private static void Read(ReplayEntry e)
        {
            using ReplayReader reader = ReplayReader.Open(e.Path);
            e.Info = reader.Info;
            e.IsDoubtful = reader.IsDoubtful;
            e.Problem = null;
        }

        /// <summary>Puts a note in the file, on one line and cut to what fits. The entry has it, too.</summary>
        internal void SetNote(ReplayEntry e, string note) => Change(e, info => info.Note = OneLine(note));

        internal void SetPinned(ReplayEntry e, bool pinned) => Change(e, info => info.Pinned = pinned);

        private static string OneLine(string typed)
        {
            var note = new StringBuilder((typed ?? "").Replace("\r\n", "\n"));
            for (int i = 0; i < note.Length; i++)
                if (char.IsControl(note[i]) || note[i] == '\u2028' || note[i] == '\u2029')
                    note[i] = ' ';
            string line = note.ToString().Trim();
            if (line.Length <= ReplayLimits.MaxNote)
                return line;
            int keep = char.IsHighSurrogate(line[ReplayLimits.MaxNote - 1]) ? ReplayLimits.MaxNote - 1 : ReplayLimits.MaxNote;
            return line.Substring(0, keep).TrimEnd();
        }

        /// <summary>Changes the description that is in the file now, which can be another than when the list was made.</summary>
        private static void Change(ReplayEntry e, Action<ReplayInfo> change)
        {
            lock (_files)
            {
                try
                {
                    if (HeldReplays.IsRecorded(e.Path))
                        throw new ReplayFormatException(ReplayFormatException.StillSaved);
                    ReplayInfo info = Read(e.Path);
                    if (!IsSame(e, info))
                        throw new ReplayFormatException(ReplayFormatException.Replaced);
                    if (Is(e.Path, FileAttributes.ReadOnly))
                        throw new ReplayFormatException(ReplayFormatException.Protected);
                    _changes++;
                    try
                    {
                        change(info);
                        ReplayReader.SaveInfo(e.Path, info);
                    }
                    finally
                    {
                        Refresh(e);
                    }
                }
                catch (Exception x)
                {
                    throw ReplayReader.InWords(x, ReplayFormatException.CantChange);
                }
            }
        }

        /// <summary>However it went, the entry says what the file says. When that can't be read, it stays as it was.</summary>
        private static void Refresh(ReplayEntry e)
        {
            try
            {
                Read(e);
            }
            catch (ReplayFormatException)
            {
                // Whoever called is told what went wrong.
            }
        }

        /// <summary>
        /// Whether the file still is the replay that was listed: the start is saved to a ten millionth of a second. One that
        /// couldn't be read then is only known by its name.
        /// </summary>
        private static bool IsSame(ReplayEntry e, ReplayInfo now) => e.Info == null || now != null && now.StartedUtc == e.Info.StartedUtc;

        private static bool Is(string path, FileAttributes what) => (File.GetAttributes(path) & what) != 0;

        /// <summary>
        /// Deletes a replay because the player said so, whatever it is. One that is gone already is fine. Another one that has
        /// taken its place isn't touched, nor is one that couldn't be read when it was listed and can be now: the player hasn't
        /// seen what it is.
        /// </summary>
        internal void Delete(ReplayEntry e)
        {
            lock (_files)
            {
                RefuseHeld(e.Path);
                try
                {
                    if (Is(e.Path, FileAttributes.ReadOnly))
                        throw new ReplayFormatException(ReplayFormatException.Protected);
                    using (FileStream held = HoldIfPossible(e))
                    {
                        ReplayInfo now = held == null ? null : InfoOf(held, out _);
                        if (e.Info == null && now != null)
                            throw new ReplayFormatException(ReplayFormatException.Readable);
                        if (held != null && !IsSame(e, now))
                            throw new ReplayFormatException(ReplayFormatException.Replaced);
                        // Watching it can have begun just before it was held.
                        RefuseHeld(e.Path);
                        File.Delete(e.Path);
                    }
                }
                catch (Exception x) when (x is FileNotFoundException || x is DirectoryNotFoundException)
                {
                    return;
                }
                catch (Exception x)
                {
                    throw ReplayReader.InWords(x, ReplayFormatException.CantDelete);
                }
                _changes++;
                DeleteReports(e.Name);
            }
        }

        private static void RefuseHeld(string path)
        {
            if (HeldReplays.IsRecorded(path))
                throw new ReplayFormatException(ReplayFormatException.StillSaved);
            if (HeldReplays.IsWatched(path))
                throw new ReplayFormatException(ReplayFormatException.Watched);
        }

        /// <summary>
        /// Null when it is gone, or when it can't be opened and never could: it may still be possible to delete it. One that
        /// could be read before can be another by now, so that is an error, and so is one that is in use.
        /// </summary>
        private static FileStream HoldIfPossible(ReplayEntry e)
        {
            try
            {
                return ReplayReader.Hold(e.Path);
            }
            catch (ReplayFormatException x) when (x.Message == ReplayFormatException.Gone || e.Info == null && x.Message != ReplayFormatException.InUse)
            {
                return null;
            }
        }

        /// <summary>Null when it isn't a sound replay.</summary>
        private static ReplayInfo InfoOf(FileStream file, out bool isDoubtful)
        {
            try
            {
                return ReplayReader.InfoOf(file, out isDoubtful);
            }
            catch (ReplayFormatException)
            {
                isDoubtful = true;
                return null;
            }
        }

        /// <summary>
        /// Deletes the oldest replays over the number (see <see cref="Retention"/>), but never one that is being recorded or
        /// watched, or the one that was saved last.
        /// </summary>
        /// <param name="stopped">Asked before each file whether to leave it at that.</param>
        /// <param name="say">Gets a line for each one that is deleted, and for each that can't be, which is a problem.</param>
        internal void DeleteOld(int keep, Func<bool> stopped, Action<string, bool> say)
        {
            if (keep <= 0)
                return;
            RecordedHere list = RecordedHere.Read(_folder);
            if (list.Problem != null)
                say($"{RecordedHere.FileName} can't be read, so no replays are deleted to make room ({list.Problem.GetType().Name}: {list.Problem.Message}).", true);
            var tried = new HashSet<string>();
            bool again = true;
            for (int i = 0; i < MostLooks && again; i++)
                again = !DeleteOnce(keep, list, tried, stopped, say);
        }

        /// <summary>False when something isn't as it was listed: who is over the number has to be worked out again.</summary>
        private bool DeleteOnce(int keep, RecordedHere list, HashSet<string> tried, Func<bool> stopped, Action<string, bool> say)
        {
            int changes;
            lock (_files)
                changes = _changes;
            foreach (ReplayEntry e in Retention.Extra(Scan(list), keep))
            {
                if (tried.Contains(e.Path))
                    continue;
                if (stopped())
                    return true;
                Outcome outcome;
                try
                {
                    lock (_files)
                        outcome = changes == _changes ? DeleteOld(e) : Outcome.Changed;
                }
                catch (Exception x)
                {
                    tried.Add(e.Path);
                    say($"Couldn't delete {e.Name} to make room: {ReplayReader.InWords(x, ReplayFormatException.CantDelete).Message}", true);
                    continue;
                }
                if (outcome == Outcome.Changed)
                    return false;
                if (outcome == Outcome.Deleted)
                    say($"Deleted {e.Name} to make room: ReplaysToKeep is {keep}.", false);
            }
            return true;
        }

        /// <summary>
        /// Looks at a file once more and deletes it if it still is what was listed. It is held meanwhile, so that nobody can
        /// begin to use it, or change it, in between.
        /// </summary>
        private Outcome DeleteOld(ReplayEntry e)
        {
            if (!File.Exists(e.Path) || Is(e.Path, FileAttributes.ReparsePoint))
                return Outcome.Changed;
            FileStream held;
            try
            {
                held = ReplayReader.Hold(e.Path);
            }
            catch (ReplayFormatException) when (MustStay(e.Path))
            {
                return Outcome.Stays;
            }
            using (held)
            {
                // Asked only now: watching it could begin until it was held.
                if (MustStay(e.Path))
                    return Outcome.Stays;
                // Windows wouldn't, and whoever protected it meant something by it.
                if (Is(e.Path, FileAttributes.ReadOnly))
                    throw new ReplayFormatException(ReplayFormatException.Protected);
                ReplayInfo now = InfoOf(held, out bool isDoubtful);
                if (now == null || isDoubtful || now.Pinned || !IsSame(e, now))
                    return Outcome.Changed;
                File.Delete(e.Path);
            }
            DeleteReports(e.Name);
            return Outcome.Deleted;
        }

        private static bool MustStay(string path) => HeldReplays.IsRecorded(path) || HeldReplays.IsWatched(path) || HeldReplays.IsSavedLast(path);

        /// <summary>The check reports about a replay that is gone.</summary>
        private void DeleteReports(string name)
        {
            foreach (string ending in new[] { Reports.Recorded, Reports.Watched, Reports.Portraits })
                try
                {
                    File.Delete(Path.Combine(_folder, Reports.FolderName, name + ending));
                }
                catch (Exception)
                {
                    // There are none, or they stay: nobody misses anything.
                }
        }
    }
}
