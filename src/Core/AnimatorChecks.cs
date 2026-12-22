using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>
    /// For the check report: compares what the players' animators show with what they were told to. Only the running game
    /// can tell, as the engine may change to another state by itself.
    /// </summary>
    internal sealed class AnimatorChecks
    {
        private const float Close = .01f;
        private const int MostPairs = 10;

        /// <summary>How often one state was asked for and another shown, and with which set of animations.</summary>
        private readonly Dictionary<(int Asked, int Shown, bool Next, string Set), int> _wrong = new Dictionary<(int, int, bool, string), int>();
        private int _checks, _wrongStates, _wrongPhases, _wrongRounds, _changes, _wrongNext, _wrongBlends;
        private float _worstPhase, _worstBlend;

        internal void State(int asked, float askedPhase, int shown, float shownPhase, string set)
        {
            _checks++;
            if (asked != shown)
            {
                _wrongStates++;
                Wrong(asked, shown, false, set);
                return;
            }
            float off = Math.Abs(shownPhase - askedPhase);
            if (off <= Close)
                return;
            _wrongPhases++;
            // Not Math.Max: the engine can give something that isn't a number, and that would stay.
            if (off > _worstPhase)
                _worstPhase = off;
            // An animation that loops looks the same then.
            if (Math.Abs(off - Math.Round(off)) <= Close)
                _wrongRounds++;
        }

        /// <summary>The same for what a layer is changing to, and how much of that shows.</summary>
        internal void Change(int asked, float askedBlend, int shown, float shownBlend, string set)
        {
            _changes++;
            if (asked != shown)
            {
                _wrongNext++;
                Wrong(asked, shown, true, set);
                return;
            }
            float off = Math.Abs(shownBlend - askedBlend);
            if (off <= Close)
                return;
            _wrongBlends++;
            if (off > _worstBlend)
                _worstBlend = off;
        }

        internal IEnumerable<string> Lines()
        {
            if (_checks == 0)
            {
                yield return "Nothing was compared.";
                yield break;
            }
            yield return Text($"{_checks:N0} compared: {Many(_wrongStates, "wrong state")}, {Many(_wrongPhases, "wrong phase")} (worst {_worstPhase:F3}, {_wrongRounds:N0} of them only by whole rounds). ")
                         + Text($"{Many(_changes, "change")}: {Many(_wrongNext, "wrong next state")}, {Many(_wrongBlends, "wrong blend")} (worst {_worstBlend:F3}).");
            foreach (var one in _wrong.OrderByDescending(one => one.Value).Take(MostPairs))
                yield return Text($"asked {(one.Key.Next ? "next " : "")}{one.Key.Asked:x8}, shown {one.Key.Shown:x8}, {(string.IsNullOrEmpty(one.Key.Set) ? "no name" : one.Key.Set)}: {one.Value:N0}");
        }

        private void Wrong(int asked, int shown, bool next, string set)
        {
            var pair = (asked, shown, next, set);
            _wrong.TryGetValue(pair, out int count);
            _wrong[pair] = count + 1;
        }

        private static string Many(int count, string thing) => Text($"{count:N0} {thing}{(count == 1 ? "" : "s")}");

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
