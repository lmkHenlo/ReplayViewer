using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace ReplayViewer
{
    /// <summary>What it took to show a hole, in milliseconds, and what was there to show.</summary>
    internal sealed class WatchedHole
    {
        internal string Title;
        internal int Players, Balls;
        internal double Unpacking, Scene, Bodies, Outfits;
        internal PartLoads Parts = new PartLoads();
        internal ThingCounts Things = new ThingCounts();
        internal readonly EffectReport Effects = new EffectReport();
        internal readonly HoleSounds Sounds = new HoleSounds();
        /// <summary>What there was to show of the player's own screen.</summary>
        internal readonly List<string> OnScreen = new List<string>();
        /// <summary>What became of the portrait of each player, and how long all of them took. Empty when none were wanted.</summary>
        internal readonly List<string> Portraits = new List<string>();
        internal double PortraitTime;
        /// <summary>For each <see cref="Situation"/>. Null when your real camera isn't known.</summary>
        internal Accuracy[] Rebuilt;

        /// <summary>How close your camera would be if it had been rebuilt, or null.</summary>
        internal string RebuiltLine()
        {
            var parts = new List<string>();
            for (int i = 0; i < Rebuilt?.Length; i++)
                if (Rebuilt[i] is Accuracy one)
                    parts.Add(FormattableString.Invariant($"{Doing[i]} {one.Yaw:F1} and {one.YawWorstTenth:F0} around, {one.Pitch:F1} and {one.PitchWorstTenth:F0} down ({one.Seconds:F0} s)"));
            return parts.Count == 0 ? null : string.Join("; ", parts);
        }

        private static readonly string[] Doing = { "aiming a swing", "aiming an item", "running", "all else" };
    }

    /// <summary>
    /// What is worth knowing about how a replay was watched. Hardly anything of it can be tried outside the game, so this
    /// says whether what was shown is what was recorded, and what it cost.
    /// </summary>
    internal sealed class WatchReport
    {
        /// <summary>Unity's errors while the replay was open.</summary>
        internal readonly MessageTally Errors = new MessageTally();
        internal readonly AnimatorChecks Animations = new AnimatorChecks();
        internal readonly ViewTimes Views = new ViewTimes();
        internal readonly EyesReport Eyes = new EyesReport();
        /// <summary>How close the marks of the ground are that are worked out.</summary>
        internal readonly GroundReport Ground = new GroundReport();
        /// <summary>The players' portraits, for a file beside the report. Null when nobody makes any.</summary>
        internal PortraitSheet Sheet;
        /// <summary>Names the settings that somebody has changed.</summary>
        internal Func<IEnumerable<string>> ChangedSettings = Array.Empty<string>;
        /// <summary>How the replay's sounds were made.</summary>
        internal Func<IEnumerable<string>> Sound = Array.Empty<string>;
        /// <summary>How closing went.</summary>
        internal string End = "Still open.";

        private readonly string _file, _mod, _game;
        private readonly List<WatchedHole> _holes = new List<WatchedHole>();
        private readonly List<string> _off = new List<string>();
        private float _worstPlayer, _worstBall, _worstThing;
        private int _notDrawn;
        private int _frames;
        private double _seconds;
        private Cost _before, _after, _rest, _camera;
        private int _filmed, _aims;
        private double _aiming;

        /// <summary>By the <see cref="Stopwatch"/>.</summary>
        private struct Cost
        {
            private long _total, _worst;

            internal void Add(long cost)
            {
                _total += cost;
                _worst = Math.Max(_worst, cost);
            }

            internal double Average(int frames) => Milliseconds(_total) / frames;
            internal double Worst => Milliseconds(_worst);
        }

        internal WatchReport(string file, string mod, string game)
        {
            _file = file;
            _mod = mod;
            _game = game;
        }

        internal static double Milliseconds(long cost) => cost * 1000.0 / Stopwatch.Frequency;

        internal WatchedHole Begin(HoleInfo hole)
        {
            var watched = new WatchedHole { Title = $"Hole {hole.Number}, {hole.Name}" };
            _holes.Add(watched);
            return watched;
        }

        /// <summary>Something that isn't shown any more, or never was. Said once.</summary>
        internal void Off(string what)
        {
            what = MessageTally.WithoutIds(what);
            if (!_off.Contains(what))
                _off.Add(what);
        }

        /// <summary>A ball that should be seen has nothing to draw it with, in one frame.</summary>
        internal void NotDrawn() => _notDrawn++;

        /// <summary>How far, in metres, something is from where it was recorded. All but players and balls count together.</summary>
        internal void Place(float off, EntityKind kind)
        {
            if (kind == EntityKind.Player)
                _worstPlayer = Math.Max(_worstPlayer, off);
            else if (kind == EntityKind.Ball)
                _worstBall = Math.Max(_worstBall, off);
            else
                _worstThing = Math.Max(_worstThing, off);
        }

        /// <summary>A frame while the replay plays, and what this mod did in it, by the <see cref="Stopwatch"/>.</summary>
        internal void Frame(long beforeAnimations, long afterAnimations, long rest, double seconds)
        {
            _frames++;
            _seconds += seconds;
            _before.Add(beforeAnimations);
            _after.Add(afterAnimations);
            _rest.Add(rest);
        }

        /// <summary>What the camera took of a frame, by the <see cref="Stopwatch"/>. It moves while the replay is paused, too.</summary>
        internal void Camera(long cost)
        {
            _filmed++;
            _camera.Add(cost);
        }

        /// <summary>Working out where so many other players looked took that long, on a thread of its own.</summary>
        internal void Aims(int players, double milliseconds)
        {
            _aims += players;
            _aiming += milliseconds;
        }

        internal string Text()
        {
            var text = new StringBuilder();
            text.Append("Replay Viewer ").Append(_mod).Append(", game ").Append(_game).Append('\n').Append(_file).Append("\n\n");
            if (_holes.Count == 0)
                text.Append("No hole was shown.\n");
            foreach (WatchedHole hole in _holes)
            {
                text.Append(hole.Title).Append(": ").Append(HoleStats.Many(hole.Players, "player")).Append(", ").Append(HoleStats.Many(hole.Balls, "ball"))
                    .Append(Text($". Unpacking {hole.Unpacking:F0} ms, scene {hole.Scene:F0} ms, bodies {hole.Bodies:F0} ms, outfits {hole.Outfits:F0} ms. "))
                    .Append(Text($"Outfit parts and ball skins: {hole.Parts.Asked}, {hole.Parts.Failed} failed, {hole.Parts.Late} late.\n"));
                foreach (string line in hole.Things.Lines().Concat(hole.Effects.Lines()).Concat(hole.Sounds.Lines()))
                    text.Append("  ").Append(line).Append('\n');
                if (hole.OnScreen.Count > 0)
                    text.Append("  Screen: ").Append(string.Join(", ", hole.OnScreen)).Append(".\n");
                if (hole.Portraits.Count > 0)
                    text.Append(Text($"  Portraits, {hole.PortraitTime:F0} ms:\n    ")).Append(string.Join("\n    ", hole.Portraits)).Append('\n');
                if (hole.RebuiltLine() is string rebuilt)
                    text.Append("  Your camera, rebuilt, is off by (median and worst tenth, in degrees): ").Append(rebuilt).Append(".\n");
            }
            text.Append("\nAnimations: ").Append(string.Join("\n  ", Animations.Lines()));
            text.Append(Text($"\nPlaces: players at most {_worstPlayer:F4} m from where they were recorded, balls {_worstBall:F4} m, objects {_worstThing:F4} m; {_notDrawn} times a ball wasn't drawn.\n"));
            text.Append(Costs()).Append('\n');
            text.Append("Views: ").Append(Views.Line());
            if (_filmed > 0)
                text.Append(Text($". The camera took {_camera.Average(_filmed):F3} ms a frame on average, {_camera.Worst:F2} ms at worst"));
            if (_aims > 0)
                text.Append(Text($". Rebuilding {HoleStats.Many(_aims, "camera")} took {_aiming:F0} ms beside the game"));
            text.Append(".\n");
            string[] eyes = Eyes.Lines().ToArray();
            if (eyes.Length > 0)
                text.Append("First person: ").Append(string.Join("\n  ", eyes)).Append('\n');
            if (Ground.Line() is string ground)
                text.Append(ground).Append('\n');
            string[] sound = Sound().ToArray();
            if (sound.Length > 0)
                MatchReport.List(text, "Sound", sound);
            MatchReport.List(text, "Turned off", _off);
            MatchReport.List(text, MatchReport.SettingsTitle, ChangedSettings());
            MatchReport.List(text, "Unity errors", Errors.Lines());
            text.Append('\n').Append(End).Append('\n');
            return text.ToString();
        }

        private string Costs()
        {
            if (_frames == 0)
                return "It never played.";
            double frame = _seconds / _frames;
            return Text($"{_frames:N0} frames while it played, {frame * 1000:F1} ms each on average ({1 / Math.Max(frame, 1e-6):F0} a second). ")
                   + Text($"Of that, before the animations {_before.Average(_frames):F2} ms on average, {_before.Worst:F2} ms at worst; ")
                   + Text($"after them {_after.Average(_frames):F2} ms, {_after.Worst:F2} ms; the rest {_rest.Average(_frames):F2} ms, {_rest.Worst:F2} ms.");
        }

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
