using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>What somebody was doing while the camera was at their eyes.</summary>
    internal enum EyesDoing { Standing, Running, Swing, Item, KnockedOut, InAir, Cart, Other }

    /// <summary>
    /// For the check report: how first person went. What a golfer looks like from inside can only be seen in the game, so this
    /// says where the head was, how restless the view was, and what was drawn right in front of it.
    /// </summary>
    internal sealed class EyesReport
    {
        /// <summary>Slower than the first, in metres a second, is standing. Faster than the second is running.</summary>
        private const float Still = .5f, Runs = 3;
        // The player animator's numbers, see PlayerNumbers.Slots.
        private const int Speed = 6, Grounded = 15;
        private const int MostNames = 30, MostKnown = 500;
        /// <summary>Less than this, in metres, is what is left of a pull that goes away softly.</summary>
        private const float Pull = .01f;

        private static readonly string[] Names = { "standing", "running", "swing", "item", "knocked out", "in the air or diving", "in a cart", "other" };

        /// <summary>Heights, from the lowest to the highest. The middle one is right to a centimetre.</summary>
        private sealed class Heights
        {
            private const float Lowest = -2, Step = .01f;
            private readonly int[] _at = new int[600];
            private int _count;
            private float _least = float.PositiveInfinity, _most = float.NegativeInfinity;

            internal void Add(float height)
            {
                if (!float.IsFinite(height))
                    return;
                _count++;
                _least = Math.Min(_least, height);
                _most = Math.Max(_most, height);
                _at[(int)Math.Min(Math.Max((height - Lowest) / Step + .5f, 0), _at.Length - 1)]++;
            }

            internal string Line()
            {
                if (_count == 0)
                    return "unknown";
                int at = 0;
                for (int left = (_count + 1) / 2 - _at[0]; left > 0; left -= _at[at])
                    at++;
                return FormattableString.Invariant($"{_least:F2} / {Math.Min(Math.Max(Lowest + at * Step, _least), _most):F2} / {_most:F2}");
            }
        }

        private sealed class Kind
        {
            internal readonly Heights Head = new Heights(), Eyes = new Heights();
            internal double Seconds;
            internal float Fastest, Turns;
            /// <summary>How often the eyes were pulled back from a wall, how far at most, in metres, and for how long at most, in seconds.</summary>
            internal int Pulls;
            internal float Furthest;
            internal double Longest;
        }

        private readonly Kind[] _all = new Kind[Names.Length];
        private readonly Dictionary<string, int> _near = new Dictionary<string, int>(FileText.Keys);
        /// <summary>How long, by how much of the head's movement showed, in percent.</summary>
        private readonly SortedDictionary<int, double> _shares = new SortedDictionary<int, double>();
        /// <summary>The same by the player's size, in halves.</summary>
        private readonly SortedDictionary<int, double> _sizes = new SortedDictionary<int, double>();
        /// <summary>How long each effect was hidden, and how long it was left there near the eyes.</summary>
        private readonly Dictionary<string, double> _hiddenEffects = new Dictionary<string, double>(FileText.Keys), _shownEffects = new Dictionary<string, double>(FileText.Keys);
        /// <summary>What they were doing when the eyes were pulled back, and for how long they are by now. Null while they aren't.</summary>
        private Kind _pulled;
        private double _pulledFor;
        private double _hidden, _seconds;
        /// <summary>The last time that the view was through another player's scope, how often it was, and for how long.</summary>
        private ScopeStay _scope;
        private int _scopes, _shots;
        private double _inScopes;
        private float? _nearPlane;
        private bool _hadHead, _lackedHead;
        private int _parts, _looks;
        private long _took, _worst;

        internal static EyesDoing DoingAt(EntityTrack player, in EyeSight now)
        {
            if (now.Rides)
                return EyesDoing.Cart;
            if (now.IsKnockedOut)
                return EyesDoing.KnockedOut;
            if (Falls.Dives(player, now.Time) || player.Number(Grounded)?.At(now.Time) < .5f)
                return EyesDoing.InAir;
            if (now.AimsItem)
                return EyesDoing.Item;
            if (((Look)(player.Step(StepKind.Look, 0)?.At(now.Time) ?? 0) & Look.AimingSwing) != 0 || SwingStates.IsSwinging(player, now.Time))
                return EyesDoing.Swing;
            float speed = player.Number(Speed)?.At(now.Time) ?? 0;
            return speed > Runs ? EyesDoing.Running : speed < Still ? EyesDoing.Standing : EyesDoing.Other;
        }

        /// <summary>How near the hole's camera drew before.</summary>
        internal void NearPlane(float metres) => _nearPlane ??= metres;

        /// <summary>What of a double only casts its shadow.</summary>
        /// <param name="isHead">The head could be told from the rest.</param>
        internal void Parts(bool isHead, int count)
        {
            _hadHead |= isHead;
            _lackedHead |= !isHead;
            _parts = Math.Max(_parts, count);
        }

        /// <summary>A frame through somebody's eyes.</summary>
        /// <param name="head">How high over the feet, in metres, as if they were of the usual size. Null when there is no head.</param>
        internal void Pass(EyesDoing doing, float? head, float eyes, double seconds)
        {
            Kind kind = _all[(int)doing] ??= new Kind();
            kind.Seconds += seconds;
            _seconds += seconds;
            if (head != null)
                kind.Head.Add(head.Value);
            kind.Eyes.Add(eyes);
        }

        /// <summary>From one frame to the next, in a second of the replay: how far the eyes moved beside the body, and the view turned.</summary>
        internal void Moved(EyesDoing doing, float metres, float degrees)
        {
            Kind kind = _all[(int)doing] ??= new Kind();
            kind.Fastest = Math.Max(kind.Fastest, metres);
            kind.Turns = Math.Max(kind.Turns, degrees);
        }

        /// <summary>What was set in a frame, as it can change while the replay is open.</summary>
        /// <param name="share">In percent.</param>
        internal void Seen(bool hasBody, int share, double seconds)
        {
            Add(_shares, share, seconds);
            if (!hasBody)
                _hidden += seconds;
        }

        private static void Add<T>(IDictionary<T, double> to, T what, double seconds)
        {
            to.TryGetValue(what, out double before);
            to[what] = before + seconds;
        }

        /// <summary>How many times as big as others whoever is looked through was in a frame.</summary>
        internal void OfSize(float size, double seconds)
        {
            if (float.IsFinite(size))
                Add(_sizes, (int)Math.Round(size * 2), seconds);
        }

        /// <summary>How far the eyes were pulled back in a frame, in metres. 0 when nothing was in their way.</summary>
        internal void Pulled(EyesDoing doing, float metres, double seconds)
        {
            if (metres < Pull)
            {
                _pulled = null;
                return;
            }
            if (_pulled == null)
            {
                _pulled = _all[(int)doing] ??= new Kind();
                _pulled.Pulls++;
                _pulledFor = 0;
            }
            _pulledFor += seconds;
            _pulled.Furthest = Math.Max(_pulled.Furthest, metres);
            _pulled.Longest = Math.Max(_pulled.Longest, _pulledFor);
        }

        /// <summary>A frame through another player's scope.</summary>
        internal void Scope(ScopeStay stay, double seconds)
        {
            if (stay != _scope)
            {
                _scopes++;
                if (stay.Hit != null)
                    _shots++;
            }
            _scope = stay;
            _inScopes += seconds;
        }

        /// <summary>An effect that goes with whoever is looked through, or is near their eyes, in a frame.</summary>
        internal void Effect(string key, bool isHidden, double seconds)
        {
            Dictionary<string, double> to = isHidden ? _hiddenEffects : _shownEffects;
            if (to.Count < MostKnown || to.ContainsKey(key))
                Add(to, key, seconds);
        }

        /// <summary>Something that is drawn right in front of the eyes.</summary>
        internal void Near(string name)
        {
            name = MessageTally.WithoutIds(name);
            if (_near.TryGetValue(name, out int times))
                _near[name] = times + 1;
            else if (_near.Count < MostKnown)
                _near.Add(name, 1);
        }

        /// <summary>What looking for that took of a frame, by the <see cref="System.Diagnostics.Stopwatch"/>.</summary>
        internal void Looked(long cost)
        {
            _looks++;
            _took += cost;
            _worst = Math.Max(_worst, cost);
        }

        internal IEnumerable<string> Lines()
        {
            foreach (string line in _seconds == 0 ? Enumerable.Empty<string>() : EyeLines())
                yield return line;
            if (_scopes > 0)
                yield return $"through another player's scope {HoleStats.Many(_scopes, "time")}, {FormattableString.Invariant($"{_inScopes:F1}")} s, of these {_shots} with a shot";
        }

        private IEnumerable<string> EyeLines()
        {
            yield return FormattableString.Invariant($"{_seconds:F0} s. The near plane was {(_nearPlane == null ? "never changed" : FormattableString.Invariant($"{_nearPlane:F3} m before"))}. ")
                         + $"The head was {(_hadHead ? _lackedHead ? "sometimes found" : "found" : _lackedHead ? "not found, so the whole body was hidden" : "never asked for")}; at most {_parts} parts were only shadows.";
            for (int i = 0; i < _all.Length; i++)
                if (_all[i] is Kind one)
                    yield return FormattableString.Invariant($"{Names[i]} {one.Seconds:F0} s: head {one.Head.Line()} m, eyes {one.Eyes.Line()} m, at most {one.Fastest:F1} m and {one.Turns:F0} degrees a second");
            yield return FormattableString.Invariant($"body hidden {_hidden:F0} s; head movement {string.Join(", ", _shares.Select(one => FormattableString.Invariant($"{one.Key}% {one.Value:F0} s")))}");
            if (_sizes.Count > 0)
                yield return "sizes: " + string.Join(", ", _sizes.Select(one => FormattableString.Invariant($"{one.Key / 2f}x {one.Value:F0} s")));
            string pulls = string.Join("; ", Enumerable.Range(0, _all.Length).Where(i => _all[i]?.Pulls > 0).OrderByDescending(i => _all[i].Pulls)
                .Select(i => FormattableString.Invariant($"{Names[i]} {HoleStats.Many(_all[i].Pulls, "time")}, at most {_all[i].Furthest:F2} m and {_all[i].Longest:F1} s")));
            yield return "pulled back from walls: " + (pulls == "" ? "never" : pulls);
            yield return $"effects hidden: {Longest(_hiddenEffects)}; left within 1 m: {Longest(_shownEffects)}";
            if (_looks > 0)
                yield return "drawn within 0.4 m: " + (_near.Count == 0 ? "nothing" : string.Join(", ", _near.OrderByDescending(one => one.Value).ThenBy(one => one.Key, StringComparer.Ordinal).Take(MostNames).Select(one => $"{one.Key} {one.Value}x")))
                             + FormattableString.Invariant($". Looking took {WatchReport.Milliseconds(_took) / _looks:F3} ms a frame on average, {WatchReport.Milliseconds(_worst):F2} ms at worst");
        }

        private static string Longest(Dictionary<string, double> effects) => effects.Count == 0 ? "none"
            : string.Join(", ", effects.OrderByDescending(one => one.Value).ThenBy(one => one.Key, StringComparer.Ordinal).Take(MostNames).Select(one => FormattableString.Invariant($"{one.Key} {one.Value:F0} s")));
    }
}
