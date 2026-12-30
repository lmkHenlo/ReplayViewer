using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The effects over the whole of the screen at a moment.</summary>
    internal struct ScreenTints
    {
        /// <summary>More than the game ever uses.</summary>
        private const float Most = 10;
        private const int LastTeam = 2;

        internal bool Stealth, Flash, Impact, Crt;
        internal float StealthBlend, FlashBright, FlashDuplicate, FlashOffset;
        /// <summary>For how many seconds a camera's flash is on.</summary>
        internal float FlashSince;
        /// <summary>How much of the game's display shows. A camera's flash hides it as far as it is bright.</summary>
        internal float Display => Flash ? 1 - Mathf.Clamp01(FlashBright) : 1;
        internal Vector2 ImpactAt;
        /// <summary>The game's number of the team that the explosion was from. 0 when that isn't known.</summary>
        internal int ImpactTeam;

        internal static ScreenTints At(ScreenTrack screen, int time) => new ScreenTints
        {
            Stealth = screen.At(time, ScreenSlots.StealthOn) > 0,
            StealthBlend = Mathf.Clamp(screen.At(time, ScreenSlots.StealthBlend), 0, Most),
            Flash = screen.At(time, ScreenSlots.FlashOn) > 0,
            FlashSince = On(screen.Slot(ScreenSlots.FlashOn), time),
            FlashBright = Mathf.Clamp(screen.At(time, ScreenSlots.FlashBright), 0, Most),
            FlashDuplicate = Mathf.Clamp(screen.At(time, ScreenSlots.FlashDuplicate), 0, Most),
            FlashOffset = Mathf.Clamp(screen.At(time, ScreenSlots.FlashOffset), -Most, Most),
            Impact = screen.At(time, ScreenSlots.ImpactOn) > 0,
            ImpactAt = new Vector2(Mathf.Clamp(screen.At(time, ScreenSlots.ImpactX), -Most, Most), Mathf.Clamp(screen.At(time, ScreenSlots.ImpactY), -Most, Most)),
            ImpactTeam = TeamOf(screen.Has(time, ScreenSlots.ImpactTeam) ? screen.At(time, ScreenSlots.ImpactTeam) : 0),
            Crt = screen.At(time, ScreenSlots.CrtOn) > 0,
        };

        /// <summary>For how many seconds a switch is on. 0 while it isn't.</summary>
        private static float On(NumberTrack track, int time)
        {
            int at = track == null ? -1 : track.Find(time);
            return at < 0 || track.Values[at] <= 0 ? 0 : Eased.Seconds(time - track.Times[at]);
        }

        /// <summary>A team by the game's number. A file can hold any.</summary>
        internal static int TeamOf(float saved) => saved == 1 || saved == LastTeam ? (int)saved : 0;
    }

    /// <summary>The crosshair at a moment.</summary>
    internal struct CrosshairState
    {
        /// <summary>The game's numbers: the last one it has, and the railgun's, without its scope and with it.</summary>
        internal const int Last = 12, Railgun = 8, Scope = 9;

        /// <summary>By the game's number. 0 for none.</summary>
        internal int Type;
        /// <summary>Seconds since it came up. Endless when that isn't known.</summary>
        internal float Since;
        /// <summary>When it came up.</summary>
        internal int From;
        internal float Charge;
        /// <summary>Seconds since the charge was full. Endless while it isn't, and when it has been since before.</summary>
        internal float SinceFull;

        /// <summary>What another player saw: it is told apart by the view alone, as what is worked out of others has no scope.</summary>
        internal static CrosshairState OfOther(ScreenTrack screen, bool hasScope, int time)
        {
            CrosshairState now = At(screen, false, time);
            if (hasScope && now.Type == Railgun)
                now.Type = Scope;
            return now;
        }

        /// <param name="firstPerson">Whether you aimed through a scope, for replays that don't say which crosshair there was.</param>
        internal static CrosshairState At(ScreenTrack screen, bool firstPerson, int time)
        {
            var now = new CrosshairState { Since = float.PositiveInfinity, SinceFull = float.PositiveInfinity };
            NumberTrack types = screen.Slot(ScreenSlots.Crosshair);
            if (types == null)
            {
                now.Type = firstPerson ? Scope : 0;
                return now;
            }
            int at = types.Find(time);
            float type = at < 0 ? 0 : types.Values[at];
            now.Type = type >= 1 && type <= Last ? (int)type : 0;
            if (now.Type == 0)
                return now;
            now.From = types.Times[at];
            now.Since = Eased.Since(types, time);
            now.Charge = Mathf.Clamp01(screen.At(time, ScreenSlots.RailgunCharge));
            NumberTrack charge = screen.Slot(ScreenSlots.RailgunCharge);
            int full = charge == null ? -1 : charge.Find(time);
            if (full > 0 && charge.Values[full] >= 1 && charge.Values[full - 1] < 1 && charge.Times[full] >= now.From)
                now.SinceFull = Eased.Seconds(time - charge.Times[full]);
            return now;
        }
    }

    /// <summary>The line of a shot that is aimed, at a moment.</summary>
    internal struct PreviewState
    {
        internal bool IsShown;
        internal Vector3 From, Direction;

        internal static PreviewState At(ScreenTrack screen, int time)
        {
            float Place(byte slot) => Mathf.Clamp(screen.At(time, slot), -SegmentCodec.MaxDistance, SegmentCodec.MaxDistance);
            float yaw = Mathf.Clamp(screen.At(time, ScreenSlots.PreviewYaw), -180, 180) * Mathf.Deg2Rad, pitch = Mathf.Clamp(screen.At(time, ScreenSlots.PreviewPitch), -90, 90) * Mathf.Deg2Rad;
            return new PreviewState
            {
                IsShown = screen.Has(time, ScreenSlots.PreviewShown) && screen.At(time, ScreenSlots.PreviewShown) > 0,
                From = new Vector3(Place(ScreenSlots.PreviewX), Place(ScreenSlots.PreviewY), Place(ScreenSlots.PreviewZ)),
                Direction = new Vector3(Mathf.Cos(pitch) * Mathf.Sin(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Cos(yaw)),
            };
        }
    }
}
