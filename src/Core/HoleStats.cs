using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ReplayViewer
{
    /// <summary>What a hole's first frame does beside what every frame does.</summary>
    internal enum FirstFrame { Reading, File, Thread, Captures }

    /// <summary>What recording a hole cost, and how much was recorded: a line for the log and details for the report.</summary>
    internal sealed class HoleStats
    {
        private const double Slow = .5;
        private static readonly string[] Types =
            { "Entities", "Poses", "Anims", "Numbers", "Steps", "Nodes", "Shaders", "Lines", "Calls", "Camera", "Screen", "Events", "Records", "Bursts", "Sounds", "SoundPlaces", "SoundValues" };

        internal readonly int Number;
        /// <summary>In ticks.</summary>
        internal int Length;
        internal int Players;
        /// <summary>How often it was saved which picture somebody has.</summary>
        internal int Pictures;

        private readonly int[] _samples = new int[Types.Length];
        /// <summary>How many calls there were with each number.</summary>
        private readonly int[] _calls = new int[byte.MaxValue + 1];
        /// <summary>The same for what was on the screen, by slot. The marks of the ground count together.</summary>
        private readonly int[] _screen = new int[ScreenSlots.Marks + 1];
        /// <summary>And for what happened, by kind.</summary>
        private readonly int[] _events = new int[byte.MaxValue + 1];
        private readonly long[] _firstParts = new long[4];
        /// <summary>How many things there were of each kind.</summary>
        private readonly SortedDictionary<EntityKind, int> _things = new SortedDictionary<EntityKind, int>();
        private int _frames, _slow, _worstAt, _corners, _jumps;
        private long _first, _total, _worst;
        private int _thingFrames, _thingsWorstAt, _effectsWorstAt;
        private long _thingsFirst, _thingsTotal, _thingsWorst, _effectsTotal, _effectsWorst;
        private readonly List<(string Key, int Bursts, int Others)> _effects = new List<(string, int, int)>();
        private readonly List<(string Name, int Count)> _sounds = new List<(string, int)>();
        private long _soundsTotal, _soundsWorst;
        private int _soundFrames, _soundsWorstAt;
        /// <summary>Sounds of menus and of talking, which aren't recorded, and those there was no room for.</summary>
        internal int SoundsLeftOut, SoundsMissed;
        /// <summary>The most that were followed at once.</summary>
        internal int SoundsAtOnce;
        /// <summary>
        /// The most that the sound engine was told of how fast the camera moves, in metres a second. Without any, nothing the game
        /// plays changes its pitch in passing.
        /// </summary>
        internal float FastestEar;
        private readonly List<(string Name, int Count)> _endless = new List<(string, int)>();
        private readonly SortedDictionary<string, int> _soundsLeft = new SortedDictionary<string, int>(StringComparer.Ordinal);

        /// <param name="number">The course's number of the hole, from 1.</param>
        internal HoleStats(int number) => Number = number;

        /// <summary>Adds a frame: its cost by the <see cref="Stopwatch"/>, and when it was. The first one starts the hole.</summary>
        internal void Add(long cost, int now)
        {
            _total += cost;
            if (_frames++ == 0)
            {
                _first = cost;
                return;
            }
            if (Milliseconds(cost) > Slow)
                _slow++;
            if (cost <= _worst)
                return;
            _worst = cost;
            _worstAt = now;
        }

        /// <summary>Tells what part of the first frame's cost went to one thing. Can be told in several goes.</summary>
        internal void AddFirst(FirstFrame part, long cost) => _firstParts[(int)part] += cost;

        /// <summary>
        /// Adds what a frame's work on carts, items, hazards and the like cost. It is part of the frame's whole cost. The
        /// first one is the hole's first frame.
        /// </summary>
        internal void AddThings(long cost, int now)
        {
            _thingsTotal += cost;
            if (_thingFrames++ == 0)
                _thingsFirst = cost;
            else if (cost > _thingsWorst)
            {
                _thingsWorst = cost;
                _thingsWorstAt = now;
            }
        }

        /// <summary>Adds what a frame's work on effects cost. It is part of what all things cost.</summary>
        internal void AddEffects(long cost, int now)
        {
            _effectsTotal += cost;
            // The first frame is told of as a whole.
            if (_thingFrames < 2 || cost <= _effectsWorst)
                return;
            _effectsWorst = cost;
            _effectsWorstAt = now;
        }

        /// <summary>Adds how many effects of one kind there were: those that only played once where they were, and others.</summary>
        internal void CountEffects(string key, int bursts, int others)
        {
            if (bursts + others > 0)
                _effects.Add((key, bursts, others));
        }

        /// <summary>Adds what a frame's work on sounds cost, with what listening to the game cost before it.</summary>
        internal void AddSounds(long cost, int now)
        {
            _soundsTotal += cost;
            if (_soundFrames++ == 0 || cost <= _soundsWorst)
                return;
            _soundsWorst = cost;
            _soundsWorstAt = now;
        }

        /// <summary>Adds how many sounds with one name there were.</summary>
        internal void CountSounds(string name, int count)
        {
            if (count > 0)
                _sounds.Add((name, count));
        }

        /// <summary>Those that should have ended by themselves, but never told that they did.</summary>
        internal void CountEndless(string name, int count)
        {
            if (count > 0)
                _endless.Add((name, count));
        }

        /// <summary>One that the hole ended before. A short one among them never told that it was over.</summary>
        internal void CountGoing(string name) => _soundsLeft[name] = (_soundsLeft.TryGetValue(name, out int count) ? count : 0) + 1;

        internal void CountThing(EntityKind kind) => _things[kind] = (_things.TryGetValue(kind, out int count) ? count : 0) + 1;

        internal void Count(SegmentData data)
        {
            _samples[0] += data.Entities.Count;
            _samples[1] += data.Poses.Count;
            _samples[2] += data.Anims.Count;
            _samples[3] += data.Numbers.Count;
            _samples[4] += data.Steps.Count;
            _samples[5] += data.Nodes.Count;
            _samples[6] += data.Shaders.Count;
            _samples[7] += data.Lines.Count;
            _samples[8] += data.Calls.Count;
            _samples[9] += data.Camera.Count;
            _samples[10] += data.Screen.Count;
            _samples[11] += data.Events.Count;
            _samples[12] += data.Players.Count;
            _samples[13] += data.Bursts.Count;
            _samples[14] += data.Sounds.Count;
            _samples[15] += data.SoundPlaces.Count;
            _samples[16] += data.SoundValues.Count;
            foreach (CallSample call in data.Calls)
                _calls[call.Call]++;
            foreach (ScreenSample one in data.Screen)
                _screen[Math.Min((int)one.Slot, ScreenSlots.Marks)]++;
            foreach (MatchEvent e in data.Events)
                _events[(byte)e.Kind]++;
            foreach (PoseSample pose in data.Poses)
                if (pose.Mark == Mark.Corner)
                    _corners++;
                else if (pose.Mark == Mark.Jump)
                    _jumps++;
        }

        internal string Line(long bytes) =>
            Text($"Hole {Number} recorded: {Clock(Length)}, {Size(bytes)}, {Milliseconds(_total) / Math.Max(_frames, 1):F2} ms a frame on average, ")
            + Text($"{Milliseconds(Math.Max(_first, _worst)):F2} ms at worst, {Many(Players, "player")}, {Many(_things.Values.Sum(), "thing")}.");

        /// <summary>What the line leaves out: the hole's first frame does far more than the others, so it is told apart.</summary>
        internal string Details() =>
            Text($"{_frames:N0} frames, {_frames / Math.Max(Ticks.ToSeconds(Length), .001):F0} a second. The first took {Milliseconds(_first):F2} ms, ")
            + Text($"the slowest after it {Milliseconds(_worst):F2} ms at {Clock(_worstAt)}. {_slow:N0} took over {Slow} ms.")
            + (Pictures == 0 ? "" : Text($" {Many(Pictures, "player picture")}."));

        internal string First()
        {
            double Part(FirstFrame part) => Milliseconds(_firstParts[(int)part]);
            long rest = _first;
            foreach (long part in _firstParts)
                rest -= part;
            return Text($"The first frame: reading the hole {Part(FirstFrame.Reading):F2} ms, preparing the file {Part(FirstFrame.File):F2} ms, ")
                   + Text($"starting its thread {Part(FirstFrame.Thread):F2} ms, the captures {Part(FirstFrame.Captures):F2} ms, the rest {Milliseconds(rest):F2} ms.");
        }

        /// <summary>Which things there were, and what all but the players and balls cost.</summary>
        internal string Things()
        {
            string counts = string.Join(", ", _things.Select(one => Text($"{one.Key} {one.Value:N0}")));
            return Text($"Things: {(counts == "" ? "none" : counts)}. All but balls cost {Milliseconds(_thingsTotal) / Math.Max(_thingFrames, 1):F3} ms a frame on average, ")
                   + Text($"{Milliseconds(_thingsFirst):F2} ms in the first and {Milliseconds(_thingsWorst):F2} ms at worst after it, at {Clock(_thingsWorstAt)}.");
        }

        /// <summary>Which effects there were, the most frequent first, and what they cost.</summary>
        internal string Effects()
        {
            string names = string.Join(", ", _effects.OrderByDescending(one => one.Bursts + one.Others).ThenBy(one => one.Key, StringComparer.Ordinal)
                .Select(one => Text($"{one.Key} {one.Bursts + one.Others:N0}")));
            return Text($"Effects: {Many(_effects.Count, "kind")}, {_effects.Sum(one => one.Bursts):N0} bursts, {_effects.Sum(one => one.Others):N0} others. ")
                   + Text($"They cost {Milliseconds(_effectsTotal) / Math.Max(_thingFrames, 1):F3} ms a frame on average and {Milliseconds(_effectsWorst):F2} ms at worst after the first, at {Clock(_effectsWorstAt)}.")
                   + (names == "" ? "" : " " + names + ".");
        }

        /// <summary>Which sounds there were, the most frequent first, and what listening to them and saving them cost.</summary>
        internal string Sounds()
        {
            string Names(IEnumerable<(string Name, int Count)> all) => string.Join(", ", all.OrderByDescending(one => one.Count).ThenBy(one => one.Name, StringComparer.Ordinal)
                .Select(one => Text($"{Short(one.Name)} {one.Count:N0}")));
            string names = Names(_sounds), left = Names(_soundsLeft.Select(one => (one.Key, one.Value))), endless = Names(_endless);
            return Text($"Sounds: {Many(_sounds.Count, "kind")}, {_sounds.Sum(one => one.Count):N0} in all, {SoundsLeftOut:N0} of menus and voice chat left out")
                   + (SoundsMissed == 0 ? ". " : Text($", {SoundsMissed:N0} missed, as too many were going. "))
                   + Text($"At most {SoundsAtOnce:N0} were going at once, the listener moved at {FastestEar:F0} m/s at most. ")
                   + Text($"They cost {Milliseconds(_soundsTotal) / Math.Max(_soundFrames, 1):F3} ms a frame on average and {Milliseconds(_soundsWorst):F2} ms at worst after the first, at {Clock(_soundsWorstAt)}.")
                   + (names == "" ? "" : " " + names + ".") + (left == "" ? "" : " Still going at the end: " + left + ".") + (endless == "" ? "" : " Never told that they were over: " + endless + ".");
        }

        internal string Samples()
        {
            var text = new StringBuilder();
            for (int i = 0; i < Types.Length; i++)
                text.Append(i == 0 ? "" : ", ").Append(Types[i]).Append(' ').Append(_samples[i].ToString("N0", CultureInfo.InvariantCulture));
            text.Append(Text($", Corner marks {_corners:N0}, Jump marks {_jumps:N0}"));
            foreach ((string what, int[] counts) in new[] { ("calls by number", _calls), ("screen by slot", _screen) })
            {
                string numbers = NumberedCounts(counts);
                if (numbers != "")
                    text.Append(", ").Append(what).Append(": ").Append(numbers);
            }
            string events = string.Join(", ", Enumerable.Range(0, _events.Length).Where(kind => _events[kind] > 0).Select(kind => Text($"{(EventKind)kind} {_events[kind]:N0}")));
            if (events != "")
                text.Append(", events by kind: ").Append(events);
            return text.ToString();
        }

        /// <summary>For counts by number: "1 x 20, 14 x 300". Empty when all are 0.</summary>
        internal static string NumberedCounts(int[] counts)
        {
            var text = new StringBuilder();
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0)
                    text.Append(text.Length == 0 ? "" : ", ").Append(Text($"{i} x {counts[i]:N0}"));
            return text.ToString();
        }

        /// <summary>
        /// What a practice run cost, for telling it from the game's own loading: on entering a scene, or for null at the
        /// game's start.
        /// </summary>
        internal static string Practice(long cost, string scene) =>
            Text($"Practice run: {Milliseconds(cost):F0} ms {(scene == null ? "at the game's start" : "on entering " + scene)}.");

        /// <summary>Minutes and seconds, rounded like the seconds of a description.</summary>
        internal static string Clock(int ticks)
        {
            var seconds = (int)Math.Round(Ticks.ToSeconds(ticks));
            return Text($"{seconds / 60}:{seconds % 60:00}");
        }

        internal static string Size(long bytes) => bytes < 100_000 ? Text($"{bytes / 1000.0:F0} KB") : Text($"{bytes / 1e6:F1} MB");

        /// <summary>A sound's name without what all of them begin with.</summary>
        internal static string Short(string sound) => sound.StartsWith("event:/", StringComparison.Ordinal) ? sound.Substring(7) : sound;

        internal static string Many(int count, string thing) => count == 1 ? "1 " + thing : count.ToString(CultureInfo.InvariantCulture) + " " + thing + "s";

        private static double Milliseconds(long cost) => cost * 1000.0 / Stopwatch.Frequency;

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
