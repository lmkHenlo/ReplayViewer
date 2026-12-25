using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Places for the camera that the player has saved, up to nine for each hole, in a text file that a person can read. It is
    /// read when it is first needed. Lines that make no sense, such as somebody's own notes, are left alone.
    /// </summary>
    internal sealed class SavedSpots
    {
        internal const string FileName = "camera-spots.txt";
        internal const int Most = 9;
        private const string Heading = "# Camera spots of Replay Viewer: hole, number, place (3), turned to, down, zoom, # name of the hole";
        /// <summary>A line has about 100 characters.</summary>
        private const long LargestFile = 1_000_000;
        /// <summary>From the middle of the world, in metres.</summary>
        private const float Furthest = 100_000;
        private const int Parts = 8;

        private readonly string _file;
        /// <summary>The lines of the file, and which of them each spot is. Null until it has been read.</summary>
        private List<string> _lines;
        private readonly Dictionary<(string Hole, int Number), (int Line, CameraPose Pose)> _spots = new Dictionary<(string, int), (int, CameraPose)>();
        private readonly object _lock = new object();
        /// <summary>What is to be written next. Null when that is done.</summary>
        private string _waiting;
        private bool _writing;
        private volatile Exception _problem;
        /// <summary>Why the file couldn't be read. It is left as it is then.</summary>
        private Exception _unread;

        internal SavedSpots(string file) => _file = file;

        /// <summary>Why the file couldn't be written the last time. Null when it could.</summary>
        internal Exception Problem => _problem;

        /// <param name="hole">The asset id of its scene.</param>
        internal bool TryGet(string hole, int number, out CameraPose pose)
        {
            Read();
            bool found = _spots.TryGetValue((hole, number), out (int, CameraPose Pose) spot);
            pose = spot.Pose;
            return found;
        }

        /// <param name="name">What the hole is called, for whoever reads the file.</param>
        internal void Save(string hole, string name, int number, in CameraPose pose)
        {
            Read();
            Rotation.Angles(pose.R, out float yaw, out float pitch);
            string line = FormattableString.Invariant($"{hole} {number}  {pose.P.x:0.###} {pose.P.y:0.###} {pose.P.z:0.###}  {yaw:0.##} {pitch:0.##}  {pose.Fov:0.#}  # {OneLine(name)}");
            // As it will be when it is read.
            if (!TryRead(line, out _, out _, out CameraPose kept))
                return;
            if (_spots.TryGetValue((hole, number), out (int Line, CameraPose) old))
                _lines[old.Line] = line;
            else
            {
                if (_lines.Count == 0)
                    _lines.Add(Heading);
                old.Line = _lines.Count;
                _lines.Add(line);
            }
            _spots[(hole, number)] = (old.Line, kept);
            if (_unread != null)
                _problem = _unread;
            else
                Write(string.Join(Environment.NewLine, _lines) + Environment.NewLine);
        }

        private static string OneLine(string name) => string.Join(" ", (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private void Read()
        {
            if (_lines != null)
                return;
            _lines = new List<string>();
            try
            {
                var file = new FileInfo(_file);
                if (!file.Exists)
                    return;
                if (file.Length > LargestFile)
                    throw new IOException("the file is too big");
                _lines.AddRange(File.ReadAllLines(_file));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Writing now would lose what is in it.
                _unread = e;
                Plugin.Log?.LogWarning($"The camera spots couldn't be read ({e.Message}).");
            }
            for (int i = 0; i < _lines.Count; i++)
                if (TryRead(_lines[i], out string hole, out int number, out CameraPose pose))
                    _spots[(hole, number)] = (i, pose);
        }

        private static bool TryRead(string line, out string hole, out int number, out CameraPose pose)
        {
            hole = null;
            number = 0;
            pose = default;
            string[] parts = line.Split('#')[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != Parts || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out number) || number < 1 || number > Most)
                return false;
            hole = parts[0];
            var numbers = new float[Parts - 2];
            for (int i = 0; i < numbers.Length; i++)
                if (!float.TryParse(parts[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]) || !(Math.Abs(numbers[i]) < 1e10))
                    return false;
            pose = new CameraPose { P = new Vector3(numbers[0], numbers[1], numbers[2]), R = Rotation.FromAngles(numbers[3], numbers[4]), Fov = Mathf.Clamp(numbers[5], Zoom.Closest, Zoom.Widest) };
            return Math.Abs(pose.P.x) < Furthest && Math.Abs(pose.P.y) < Furthest && Math.Abs(pose.P.z) < Furthest;
        }

        /// <summary>Off the game's thread. Of texts that come faster than the disk is, only the last counts.</summary>
        private void Write(string text)
        {
            lock (_lock)
            {
                _waiting = text;
                if (_writing)
                    return;
                _writing = true;
            }
            ThreadPool.QueueUserWorkItem(_ => WriteAll());
        }

        /// <summary>Waits until all is written; false when that takes longer than given.</summary>
        internal bool Flush(int milliseconds)
        {
            lock (_lock)
                return !_writing || Monitor.Wait(_lock, milliseconds);
        }

        private void WriteAll()
        {
            while (true)
            {
                string text;
                lock (_lock)
                {
                    text = _waiting;
                    _waiting = null;
                    if (text == null)
                    {
                        _writing = false;
                        Monitor.PulseAll(_lock);
                        return;
                    }
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_file));
                    // Whatever happens, there is always a whole file.
                    string made = _file + ".new";
                    File.WriteAllText(made, text);
                    if (File.Exists(_file))
                        File.Replace(made, _file, null);
                    else
                        File.Move(made, _file);
                    _problem = null;
                }
                catch (Exception e)
                {
                    _problem = e;
                }
            }
        }
    }
}
