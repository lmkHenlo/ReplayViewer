namespace ReplayViewer
{
    /// <summary>
    /// The seconds that were left for the hole once somebody had finished it, as everyone in the match saw them. It is no one
    /// player's, so it is the same in every view. Replays from before it was saved have none.
    /// </summary>
    internal readonly struct EndCountdown
    {
        /// <summary>The slot's values: it isn't there, it runs, or it runs in overtime, for balls that were still rolling.</summary>
        internal const int None = 0, Running = 1, Overtime = 2;
        private const int MostSeconds = 9999;

        internal readonly bool IsShown, IsOvertime;
        /// <summary>The last seconds before the end or the overtime, which stand out.</summary>
        internal readonly bool IsUrgent;
        internal readonly int Seconds;
        /// <summary>How long it has said this, in ticks. Endless when it has from the start.</summary>
        internal readonly int Since;

        private EndCountdown(bool isOvertime, int seconds, int since, int urgentFrom)
        {
            IsShown = true;
            IsOvertime = isOvertime;
            Seconds = System.Math.Max(seconds, 0);
            Since = since;
            IsUrgent = !isOvertime && seconds <= urgentFrom;
        }

        /// <param name="urgentFrom">So many seconds are urgent, and less.</param>
        internal static EndCountdown At(ScreenTrack screen, int time, int urgentFrom)
        {
            if (!screen.Has(time, ScreenSlots.Countdown) || !screen.Has(time, ScreenSlots.CountdownTime))
                return default;
            int state = screen.Whole(time, ScreenSlots.Countdown, None, Overtime);
            if (state == None)
                return default;
            NumberTrack seconds = screen.Slot(ScreenSlots.CountdownTime);
            int at = seconds.Find(time);
            return new EndCountdown(state == Overtime, screen.Whole(time, ScreenSlots.CountdownTime, 0, MostSeconds), at == 0 ? int.MaxValue : time - seconds.Times[at], urgentFrom);
        }

        /// <summary>Whether a hole has one at any time.</summary>
        internal static bool IsIn(ScreenTrack screen)
        {
            NumberTrack state = screen.Slot(ScreenSlots.Countdown);
            for (int i = 0; i < state?.Count; i++)
                if (state.Values[i] >= Running)
                    return true;
            return false;
        }

        /// <summary>How big the number is, next to its usual size: each of the last seconds begins larger.</summary>
        internal float Pop(float factor, in Ease ease) => IsUrgent && Since != int.MaxValue ? factor + (1 - factor) * ease.After(Since) : 1;
    }
}
