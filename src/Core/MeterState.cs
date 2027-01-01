using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the game's own display says about how its swing meter moves.</summary>
    internal struct MeterStyle
    {
        /// <summary>How much bigger it is for a moment when a swing gets too strong and when it is let go, and for how long.</summary>
        internal float OverPop, OverPopSeconds, ReleasePop, ReleasePopSeconds;
        internal float LevelFadeSeconds;
        /// <summary>At this many degrees to the side the flag is gone, and this far from the middle.</summary>
        internal float FlagMaxYaw, FlagMaxX;
    }

    /// <summary>How the swing meter looks at a moment.</summary>
    internal struct MeterState
    {
        /// <summary>The values of <see cref="ScreenSlots.MeterPhase"/>. They are in the files.</summary>
        internal const int Idle = 0, Charging = 1, Over = 2, Released = 3, Cancelled = 4;

        /// <summary>The game shakes it by up to so many degrees, 30 times a second.</summary>
        private const float ShakeDegrees = 3, ShakesPerSecond = 30, ShakeEnds = .1f;
        private const float MaxPower = 2;

        /// <summary>Whether the replay says anything about it.</summary>
        internal bool IsThere;
        /// <summary>Of the whole meter, and of the level in it.</summary>
        internal float Alpha, LevelAlpha;
        /// <summary>Over 1 for a swing that is too strong.</summary>
        internal float Power;
        internal int Percent;
        internal bool IsOver;
        internal float Scale, Tilt;
        internal float FlagAlpha, FlagX, FlagHeight;

        internal static MeterState At(ScreenTrack screen, int time, in MeterStyle style)
        {
            var now = new MeterState { Scale = 1, IsThere = screen.Has(time, ScreenSlots.MeterOpen) };
            now.Alpha = Eased.Switch(screen.Slot(ScreenSlots.MeterOpen), time, Eased.On, new Ease(.2f, EaseKind.Out), new Ease(.2f, EaseKind.In));
            now.Power = Mathf.Clamp(screen.At(time, ScreenSlots.MeterPower), 0, MaxPower);
            now.Percent = screen.Whole(time, ScreenSlots.MeterPercent, 0, 999);
            now.IsOver = now.Power > 1;
            now.Move(screen.Slot(ScreenSlots.MeterPhase), time, style);

            if (screen.At(time, ScreenSlots.FlagShown) > 0)
                now.PutFlag(screen.At(time, ScreenSlots.FlagYaw), screen.At(time, ScreenSlots.FlagPower), style);
            return now;
        }

        /// <param name="yaw">How far the hole is to the side, in degrees.</param>
        /// <param name="power">What reaches it.</param>
        internal void PutFlag(float yaw, float power, in MeterStyle style)
        {
            float away = style.FlagMaxYaw > 0 ? Mathf.Clamp01(Math.Abs(yaw) / style.FlagMaxYaw) : 1;
            FlagX = (yaw < 0 ? -away : away) * style.FlagMaxX;
            FlagAlpha = 1 - away;
            FlagHeight = Mathf.Clamp(power, 0, MaxPower);
        }

        private void Move(NumberTrack phases, int time, in MeterStyle style)
        {
            int at = phases == null ? -1 : phases.Find(time);
            if (at < 0)
                return;
            float phase = phases.Values[at];
            int passed = time - phases.Times[at];
            switch (phase)
            {
                case Charging:
                case Over:
                    LevelAlpha = 1;
                    break;
                case Released:
                case Cancelled:
                    // What was over when the hole began has faded.
                    LevelAlpha = at == 0 ? 0 : 1 - new Ease(style.LevelFadeSeconds, EaseKind.In).After(passed);
                    break;
            }
            if (at == 0)
                return;
            if (phase == Over)
                Scale = 1 + style.OverPop * (1 - new Ease(style.OverPopSeconds, EaseKind.Out).After(passed));
            else if (phase == Released)
                Scale = 1 + style.ReleasePop * (1 - new Ease(style.ReleasePopSeconds, EaseKind.In).After(passed));
            if (phase == Over)
                Tilt = Shake(passed);
            else if (phases.Values[at - 1] == Over)
                Tilt = Shake(phases.Times[at] - phases.Times[at - 1]) * (1 - new Ease(ShakeEnds, EaseKind.Out).After(passed));
        }

        /// <summary>A shake that looks random and is the same at the same time.</summary>
        private static float Shake(int ticks)
        {
            float shakes = Eased.Seconds(ticks) * ShakesPerSecond;
            var whole = (int)shakes;
            return Mathf.Lerp(Turn(whole), Turn(whole + 1), shakes - whole);
        }

        /// <summary>To one side and the other in turn, more or less far.</summary>
        private static float Turn(int shake)
        {
            if (shake == 0)
                return 0;
            float strength = .4f + .6f * (unchecked((uint)shake * 2654435761u) >> 24) / 255f;
            return (shake % 2 == 0 ? -strength : strength) * ShakeDegrees;
        }
    }
}
