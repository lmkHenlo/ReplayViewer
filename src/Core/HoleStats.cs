using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ReplayViewer
{
    /// <summary>What recording a hole cost, and how much was recorded: a line for the log and details for the report.</summary>
    internal sealed class HoleStats
    {
        private const double Slow = .5;
        private static readonly string[] Types =
            { "Entities", "Poses", "Anims", "Numbers", "Steps", "Nodes", "Shaders", "Lines", "Calls", "Camera", "Screen", "Events", "Records" };

        internal readonly int Number;
        /// <summary>In ticks.</summary>
        internal int Length;
        internal int Players, Things;

        private readonly int[] _samples = new int[Types.Length];
        private int _frames, _slow, _worstAt, _corners, _jumps;
        private long _first, _total, _worst;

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
            foreach (PoseSample pose in data.Poses)
                if (pose.Mark == Mark.Corner)
                    _corners++;
                else if (pose.Mark == Mark.Jump)
                    _jumps++;
        }

        internal string Line(long bytes) =>
            Text($"Hole {Number} recorded: {Clock(Length)}, {Size(bytes)}, {Milliseconds(_total) / Math.Max(_frames, 1):F2} ms a frame on average, ")
            + Text($"{Milliseconds(Math.Max(_first, _worst)):F2} ms at worst, {Many(Players, "player")}, {Many(Things, "thing")}.");

        /// <summary>What the line leaves out: the hole's first frame does far more than the others, so it is told apart.</summary>
        internal string Details() =>
            Text($"{_frames:N0} frames, {_frames / Math.Max(Ticks.ToSeconds(Length), .001):F0} a second. The first took {Milliseconds(_first):F2} ms, ")
            + Text($"the slowest after it {Milliseconds(_worst):F2} ms at {Clock(_worstAt)}. {_slow:N0} took over {Slow} ms.");

        internal string Samples()
        {
            var text = new StringBuilder();
            for (int i = 0; i < Types.Length; i++)
                text.Append(i == 0 ? "" : ", ").Append(Types[i]).Append(' ').Append(_samples[i].ToString("N0", CultureInfo.InvariantCulture));
            text.Append(Text($", Corner marks {_corners:N0}, Jump marks {_jumps:N0}"));
            return text.ToString();
        }

        /// <summary>Minutes and seconds, rounded like the seconds of a description.</summary>
        internal static string Clock(int ticks)
        {
            var seconds = (int)Math.Round(Ticks.ToSeconds(ticks));
            return Text($"{seconds / 60}:{seconds % 60:00}");
        }

        internal static string Size(long bytes) => bytes < 100_000 ? Text($"{bytes / 1000.0:F0} KB") : Text($"{bytes / 1e6:F1} MB");

        internal static string Many(int count, string thing) => count == 1 ? "1 " + thing : count.ToString(CultureInfo.InvariantCulture) + " " + thing + "s";

        private static double Milliseconds(long cost) => cost * 1000.0 / Stopwatch.Frequency;

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
