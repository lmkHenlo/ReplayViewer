using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>How the game shows a text that pops up over a head (TextPopupUiSettings).</summary>
    internal struct PopupStyle
    {
        /// <summary>Further from the camera than the first it fades, and at the second it is gone. In metres.</summary>
        internal float FadeStart, FadeEnd;
        /// <summary>How big it is from far away, next to 1 from near.</summary>
        internal float MinScale, MinSizeDistance, MaxSizeDistance;
        /// <summary>How many times its size it is when it pops up, and how long that takes to pass.</summary>
        internal float Pop, PopSeconds;
        /// <summary>How long it stays, and how long it fades after that.</summary>
        internal float Seconds, FadeSeconds;
        /// <summary>How far it goes up, in metres, in so many seconds. It goes on like that while it fades.</summary>
        internal float Rise, RiseSeconds;

        /// <summary>From when it pops up until it is gone, in ticks.</summary>
        internal int Length => Ticks.From(Math.Min(Math.Max(Seconds + FadeSeconds, 0), 60));
    }

    /// <summary>A text over a head at a moment, as the game works it out (TextPopupUi).</summary>
    internal struct PopupState
    {
        internal float Scale, Alpha;

        /// <summary>How far it has gone up, in metres.</summary>
        internal static float Rise(in PopupStyle style, float age) => style.RiseSeconds > 0 ? style.Rise * age / style.RiseSeconds : style.Rise;

        /// <param name="age">In seconds.</param>
        /// <param name="distance">From the camera to where it has gone, in metres.</param>
        internal static PopupState At(in PopupStyle style, float age, float distance)
        {
            float popped = MarkerState.Part(0, style.PopSeconds, age), left = 1 - MarkerState.Part(style.Seconds, style.Seconds + style.FadeSeconds, age);
            return new PopupState
            {
                Scale = Mathf.Lerp(1, style.MinScale, MarkerState.Part(style.MaxSizeDistance, style.MinSizeDistance, distance)) * Mathf.Lerp(style.Pop, 1, popped * popped),
                Alpha = age < 0 ? 0 : (1 - MarkerState.Part(style.FadeStart, style.FadeEnd, distance)) * left * left,
            };
        }
    }

    /// <summary>A text that is over a player's head.</summary>
    internal struct OverheadText
    {
        internal EntityTrack Player;
        internal string Text;
        internal bool IsPenalty;
        /// <summary>In seconds.</summary>
        internal float Age;
    }

    /// <summary>The texts that popped up over heads in a hole, and which are there at a moment, whatever was asked for before.</summary>
    internal sealed class OverheadTexts
    {
        /// <summary>Several times what there ever is at once. A file can hold more.</summary>
        internal const int Most = 50;

        private readonly HoleTimeline _hole;
        private readonly List<MatchEvent> _all = new List<MatchEvent>();
        private readonly int _length, _penaltyLength;

        /// <param name="length">How long one stays, in ticks.</param>
        /// <param name="penaltyLength">The same for a penalty.</param>
        internal OverheadTexts(HoleTimeline hole, int length, int penaltyLength)
        {
            _hole = hole;
            _length = length;
            _penaltyLength = penaltyLength;
            foreach (MatchEvent e in hole.Events)
                if (IsOne(e))
                    _all.Add(e);
        }

        internal static bool Any(HoleTimeline hole)
        {
            foreach (MatchEvent e in hole.Events)
                if (IsOne(e))
                    return true;
            return false;
        }

        private static bool IsOne(in MatchEvent e) => e.Kind == EventKind.Popup && !string.IsNullOrEmpty(e.Text);

        /// <summary>Puts those that are there in a list, in the order they came.</summary>
        internal void At(int time, List<OverheadText> into)
        {
            into.Clear();
            int low = 0, high = _all.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_all[middle].Time <= time)
                    low = middle + 1;
                else
                    high = middle;
            }
            int longest = Math.Max(_length, _penaltyLength);
            for (int i = low - 1, looked = 0; i >= 0 && time - _all[i].Time < longest && looked < Most; i--, looked++)
            {
                MatchEvent e = _all[i];
                bool isPenalty = e.Number == 1;
                EntityTrack player = _hole.Entity(e.Actor);
                if (time - e.Time < (isPenalty ? _penaltyLength : _length) && player != null && WasThere(player, e.Time, time))
                    into.Add(new OverheadText { Player = player, Text = e.Text, IsPenalty = isPenalty, Age = Eased.Seconds(time - e.Time) });
            }
            into.Reverse();
        }

        /// <summary>The game takes away the texts of somebody who hides or leaves, and they don't come back.</summary>
        private static bool WasThere(EntityTrack player, int from, int to)
        {
            if (!player.Here(to) || player.Presence.Find(from) != player.Presence.Find(to))
                return false;
            StepTrack looks = player.Step(StepKind.Look, 0);
            for (int i = looks == null ? -1 : looks.Find(to); i >= 0 && looks.Times[i] > from; i--)
                if (((Look)looks.Values[i].Value & Look.Visible) == 0)
                    return false;
            return true;
        }
    }
}
