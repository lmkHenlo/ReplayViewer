using System;
using System.Collections.Generic;
using System.Globalization;

namespace ReplayViewer
{
    /// <summary>What a player's card says beside their picture.</summary>
    internal readonly struct Standing
    {
        /// <summary>Their strokes, or a short word for how they are done. The same text each time for the same thing.</summary>
        internal readonly string Words;
        internal readonly bool IsNumber;
        /// <summary>They aren't on the hole. Hidden for a moment isn't that.</summary>
        internal readonly bool IsDim;

        internal Standing(string words, bool isDim, bool isNumber = false)
        {
            Words = words;
            IsDim = isDim;
            IsNumber = isNumber;
        }

        /// <summary>They have holed out, which a flag says.</summary>
        internal bool IsHoled => ReferenceEquals(Words, Standings.Holed);
    }

    /// <summary>
    /// How each player of a hole is doing at a moment: their strokes, or how they are done. It depends on the time alone, so it
    /// is right after a jump and in reverse.
    /// </summary>
    internal sealed class Standings
    {
        // The game's numbers of how a player is done, PlayerMatchResolution. The three after these are ways to only watch.
        private const int Scored = 1, Eliminated = 2, LastWatching = 5;
        private const int MostStrokes = 999;
        /// <summary>The game says why somebody is out at about the time that they are.</summary>
        private const int Near = 2 * Ticks.PerSecond;

        /// <summary>Isn't written.</summary>
        internal const string Holed = "In the hole";
        /// <summary>There is only room for a few letters.</summary>
        private const string Watching = "Watching", Joining = "Joining", Gone = "Left", OutOfTime = "Time up", Out = "Out";

        private static readonly string[] _strokes = new string[MostStrokes + 1];

        private readonly List<Watchable> _people;
        /// <summary>The ones who were out because of the time, by their id and since when.</summary>
        private readonly HashSet<(int, int)> _late = new HashSet<(int, int)>();

        internal Standings(HoleTimeline hole, List<Watchable> people)
        {
            _people = people;
            foreach (MatchEvent e in hole.Events)
            {
                if (e.Icon != (int)InfoFeedIconType.TimedOut || e.Kind != EventKind.Elimination && e.Kind != EventKind.SelfElimination)
                    continue;
                int who = e.Kind == EventKind.Elimination ? e.Target : e.Actor;
                StepTrack result = hole.Entity(who)?.Step(StepKind.Result, 0);
                int at = result?.Find((int)Math.Min((long)e.Time + Near, int.MaxValue)) ?? -1;
                if (at >= 0 && result.Values[at].Value == Eliminated && Math.Abs((long)result.Times[at] - e.Time) <= Near)
                    _late.Add((who, result.Times[at]));
            }
        }

        /// <param name="player">Their place in the list of all.</param>
        internal Standing At(int player, int time)
        {
            EntityTrack track = _people[player].Track;
            if (track == null)
                return new Standing(Watching, true);
            int here = track.Presence.Find(time);
            if (here < 0)
                return new Standing(Joining, true);
            if (!track.Presence.Values[here])
                return new Standing(Gone, true);
            StepTrack result = track.Step(StepKind.Result, 0);
            int at = result?.Find(time) ?? -1, now = at < 0 ? 0 : result.Values[at].Value;
            if (now == Scored)
                return new Standing(Holed, false);
            if (now == Eliminated)
                // Their body is there a little longer.
                return new Standing(_late.Contains((track.Id, result.Times[at])) ? OutOfTime : Out, !LastSeen.Shows(track, time));
            if (now > Eliminated && now <= LastWatching)
                return new Standing(Watching, true);
            return new Standing(Strokes(track.Step(StepKind.Strokes, 0)?.At(time) ?? 0), false, true);
        }

        private static string Strokes(int count)
        {
            count = Math.Min(Math.Max(count, 0), MostStrokes);
            return _strokes[count] ??= count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
