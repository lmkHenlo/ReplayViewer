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
    /// read when it is first needed in a replay. Lines that make no sense, such as somebody's own notes, are left alone, and so is what
    /// another copy of the game has saved meanwhile.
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
        /// <summary>Null until the file has been read.</summary>
        private Dictionary<(string Hole, int Number), CameraPose> _spots;
        private readonly object _lock = new object();
        /// <summary>The lines that aren't in the file yet.</summary>
        private Dictionary<(string Hole, int Number), string> _waiting = new Dictionary<(string, int), string>();
        private bool _writing;
        private volatile Exception _problem;

        internal SavedSpots(string file) => _file = file;

        /// <summary>Why the file couldn't be written the last time. Null when it could.</summary>
        internal Exception Problem => _problem;

        /// <summary>For the next replay: somebody may have changed the file. Not while something still has to go into it.</summary>
        internal void ReadAgain()
        {
            lock (_lock)
                if (!_writing && _waiting.Count == 0)
                    _spots = null;
        }

        /// <param name="hole">The asset id of its scene.</param>
        internal bool TryGet(string hole, int number, out CameraPose pose)
        {
            Read();
            return _spots.TryGetValue((hole, number), out pose);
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
            _spots[(hole, number)] = kept;
            lock (_lock)
            {
                _waiting[(hole, number)] = line;
                if (_writing)
                    return;
                _writing = true;
            }
            ThreadPool.QueueUserWorkItem(_ => WriteAll());
        }

        private static string OneLine(string name) => string.Join(" ", (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private void Read()
        {
            if (_spots != null)
                return;
            _spots = new Dictionary<(string, int), CameraPose>();
            try
            {
                foreach (string line in Lines())
                    if (TryRead(line, out string hole, out int number, out CameraPose pose))
                        _spots[(hole, number)] = pose;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log?.LogWarning($"The camera spots couldn't be read ({e.Message}).");
            }
        }

        private List<string> Lines()
        {
            var file = new FileInfo(_file);
            if (file.Exists && file.Length > LargestFile)
                throw new IOException("the file is too big");
            return file.Exists ? new List<string>(File.ReadAllLines(_file)) : new List<string>();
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
            pose = new CameraPose { P = new Vector3(numbers[0], numbers[1], numbers[2]), R = Rotation.FromAngles(numbers[3], numbers[4]), Fov = Mathf.Clamp(numbers[5], Zoom.Least, Zoom.Most) };
            return Math.Abs(pose.P.x) < Furthest && Math.Abs(pose.P.y) < Furthest && Math.Abs(pose.P.z) < Furthest;
        }

        /// <summary>Waits until all is written; false when that takes longer than given.</summary>
        internal bool Flush(int milliseconds)
        {
            lock (_lock)
                return !_writing || Monitor.Wait(_lock, milliseconds);
        }

        /// <summary>Off the game's thread.</summary>
        private void WriteAll()
        {
            while (true)
            {
                Dictionary<(string Hole, int Number), string> writing;
                lock (_lock)
                {
                    if (_waiting.Count == 0)
                    {
                        Rest();
                        return;
                    }
                    writing = _waiting;
                    _waiting = new Dictionary<(string, int), string>();
                }
                try
                {
                    Write(writing);
                    _problem = null;
                }
                catch (Exception e)
                {
                    _problem = e;
                    lock (_lock)
                    {
                        bool isLast = _waiting.Count == 0;
                        // They go along with the next one that is saved.
                        foreach (KeyValuePair<(string, int), string> spot in writing)
                            _waiting.TryAdd(spot.Key, spot.Value);
                        if (!isLast)
                            continue;
                        Rest();
                        return;
                    }
                }
            }
        }

        private void Rest()
        {
            _writing = false;
            Monitor.PulseAll(_lock);
        }

        /// <summary>Into the file as it is now. When that can't be read it is left alone, as writing would lose what is in it.</summary>
        private void Write(Dictionary<(string Hole, int Number), string> spots)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            List<string> lines = Lines();
            var at = new Dictionary<(string, int), int>();
            for (int i = 0; i < lines.Count; i++)
                if (TryRead(lines[i], out string hole, out int number, out _))
                    at[(hole, number)] = i;
            if (lines.Count == 0)
                lines.Add(Heading);
            foreach (KeyValuePair<(string, int), string> spot in spots)
                if (at.TryGetValue(spot.Key, out int line))
                    lines[line] = spot.Value;
                else
                    lines.Add(spot.Value);
            // Whatever happens, there is always a whole file.
            string made = _file + ".new";
            File.WriteAllLines(made, lines);
            if (File.Exists(_file))
                File.Replace(made, _file, null);
            else
                File.Move(made, _file);
        }
    }
}
