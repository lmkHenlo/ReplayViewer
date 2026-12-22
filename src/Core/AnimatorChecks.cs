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

        private enum Kind { State, Next, NextPhase, Unasked, Weight }

        /// <summary>How often one thing was asked for and another shown, and with which set of animations.</summary>
        private readonly Dictionary<(int Asked, int Shown, Kind Kind, string Set), int> _wrong = new Dictionary<(int, int, Kind, string), int>();
        private int _checks, _wrongStates, _wrongPhases, _wrongRounds, _changes, _wrongNext, _wrongBlends, _wrongNextPhases, _unasked, _wrongWeights;
        private float _worstPhase, _worstBlend, _worstNextPhase, _furthestUnasked, _worstWeight;

        internal void State(int asked, float askedPhase, int shown, float shownPhase, string set)
        {
            _checks++;
            if (asked != shown)
            {
                _wrongStates++;
                Wrong(asked, shown, Kind.State, set);
                return;
            }
            float off = Math.Abs(shownPhase - askedPhase);
            if (!IsWrong(off, ref _wrongPhases, ref _worstPhase))
                return;
            // An animation that loops looks the same then.
            if (Math.Abs(off - Math.Round(off)) <= Close)
                _wrongRounds++;
        }

        /// <summary>The same for what a layer is changing to, and how much of that shows.</summary>
        internal void Change(int asked, float askedPhase, float askedBlend, int shown, float shownPhase, float shownBlend, string set)
        {
            _changes++;
            if (asked != shown)
            {
                _wrongNext++;
                Wrong(asked, shown, Kind.Next, set);
                return;
            }
            IsWrong(Math.Abs(shownBlend - askedBlend), ref _wrongBlends, ref _worstBlend);
            if (IsWrong(Math.Abs(shownPhase - askedPhase), ref _wrongNextPhases, ref _worstNextPhase))
                Wrong(asked, shown, Kind.NextPhase, set);
        }

        /// <summary>A layer is changing although it wasn't told to.</summary>
        internal void Unasked(int state, int goingTo, float howFar, string set)
        {
            _unasked++;
            if (howFar > _furthestUnasked)
                _furthestUnasked = howFar;
            Wrong(state, goingTo, Kind.Unasked, set);
        }

        /// <summary>How much of the layer for the upper body shows, and the states it was asked for and plays.</summary>
        internal void Weight(int askedState, int shownState, float asked, float shown, string set)
        {
            if (IsWrong(Math.Abs(shown - asked), ref _wrongWeights, ref _worstWeight))
                Wrong(askedState, shownState, Kind.Weight, set);
        }

        internal IEnumerable<string> Lines()
        {
            if (_checks == 0)
            {
                yield return "Nothing was compared.";
                yield break;
            }
            yield return Text($"{_checks:N0} compared: {Many(_wrongStates, "wrong state")}, {Many(_wrongPhases, "wrong phase")} (worst {_worstPhase:F3}, {_wrongRounds:N0} of them only by whole rounds). ")
                         + Text($"{Many(_changes, "change")}: {Many(_wrongNext, "wrong next state")}, {Many(_wrongBlends, "wrong blend")} (worst {_worstBlend:F3}), {Many(_wrongNextPhases, "wrong next phase")} (worst {_worstNextPhase:F3}). ")
                         + Text($"{Many(_unasked, "change")} nobody asked for (furthest {_furthestUnasked:F3}). {Many(_wrongWeights, "wrong weight")} of the upper body (worst {_worstWeight:F3}).");
            foreach (var one in _wrong.OrderByDescending(one => one.Value).Take(MostPairs))
                yield return Text($"{Pair(one.Key.Asked, one.Key.Shown, one.Key.Kind)}, {(string.IsNullOrEmpty(one.Key.Set) ? "no name" : one.Key.Set)}: {one.Value:N0}");
        }

        private static bool IsWrong(float off, ref int count, ref float worst)
        {
            if (off <= Close)
                return false;
            count++;
            // Not Math.Max: the engine can give something that isn't a number, and that would stay.
            if (off > worst)
                worst = off;
            return true;
        }

        private static string Pair(int asked, int shown, Kind kind)
        {
            switch (kind)
            {
                case Kind.Next:
                    return Text($"asked next {asked:x8}, shown {shown:x8}");
                case Kind.NextPhase:
                    return Text($"asked phase of next {asked:x8}, shown another");
                case Kind.Unasked:
                    return Text($"asked no change from {asked:x8}, going to {shown:x8}");
                case Kind.Weight:
                    return Text($"asked weight at {asked:x8}, shown {shown:x8}");
                default:
                    return Text($"asked {asked:x8}, shown {shown:x8}");
            }
        }

        private void Wrong(int asked, int shown, Kind kind, string set)
        {
            var pair = (asked, shown, kind, set);
            _wrong.TryGetValue(pair, out int count);
            _wrong[pair] = count + 1;
        }

        private static string Many(int count, string thing) => Text($"{count:N0} {thing}{(count == 1 ? "" : "s")}");

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
