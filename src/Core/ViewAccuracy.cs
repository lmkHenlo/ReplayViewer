using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>What a player was doing, as far as it matters for how well their camera can be guessed.</summary>
    internal enum Situation { AimingSwing, AimingItem, Running, Else }

    /// <summary>How far, in degrees, the camera that was rebuilt is from the real one.</summary>
    internal sealed class Accuracy
    {
        internal double Seconds;
        /// <summary>The middle one of all moments, and the one that a tenth of them are worse than.</summary>
        internal float Yaw, YawWorstTenth, Pitch, PitchWorstTenth;
    }

    /// <summary>
    /// The one who recorded a replay is the only one whose real camera is known. Rebuilding it as if they were somebody else
    /// shows how well that goes.
    /// </summary>
    internal static class ViewAccuracy
    {
        /// <summary>Further from the player than this, in metres, the camera was somewhere else.</summary>
        private const float Furthest = 15;
        /// <summary>Slower than this, in metres a second, isn't running.</summary>
        private const float Running = 3;
        private const int Speed = 6;

        /// <summary>The kind of moment, or null when the camera wasn't the player's own.</summary>
        internal static Situation? Of(HoleTimeline hole, EntityTrack me, int time)
        {
            if (hole.Camera.Count == 0 || !LastSeen.Shows(me, time) || hole.Screen.At(time, ScreenSlots.Watched) != 0 || !hole.PlaceOf(me, time, out UnityEngine.Vector3 place, out _))
                return null;
            hole.Camera.At(time, out CameraPose real);
            if ((real.P - place).sqrMagnitude > Furthest * Furthest)
                return null;
            var look = (Look)(me.Step(StepKind.Look, 0)?.At(time) ?? 0);
            me.Pose.At(time, out _, out _, out int carrier, out _);
            if (carrier != 0 || (look & Look.KnockedOut) != 0)
                return Situation.Else;
            if ((look & Look.AimingSwing) != 0)
                return Situation.AimingSwing;
            if ((look & Look.AimingItem) != 0)
                return Situation.AimingItem;
            return me.Number(Speed)?.At(time) > Running ? Situation.Running : Situation.Else;
        }

        /// <summary>One for each <see cref="Situation"/>, over all holes together. Null for one that never was.</summary>
        internal static Accuracy[] Measure(IEnumerable<(HoleTimeline Hole, EntityTrack Me, AimTrack Rebuilt)> holes)
        {
            int kinds = Enum.GetValues(typeof(Situation)).Length;
            var yaws = Enumerable.Range(0, kinds).Select(_ => new List<float>()).ToArray();
            var pitches = Enumerable.Range(0, kinds).Select(_ => new List<float>()).ToArray();
            foreach ((HoleTimeline hole, EntityTrack me, AimTrack rebuilt) in holes)
                for (int time = 0; time <= hole.Length && time < rebuilt.Yaw.Length * AimTrack.Interval; time += AimTrack.Interval)
                {
                    if (!(Of(hole, me, time) is Situation situation))
                        continue;
                    hole.Camera.At(time, out CameraPose real);
                    Rotation.Angles(real.R, out float yaw, out float pitch);
                    rebuilt.At(time, out float ourYaw, out float ourPitch);
                    yaws[(int)situation].Add(Math.Abs(Rotation.Between(yaw, ourYaw)));
                    pitches[(int)situation].Add(Math.Abs(pitch - ourPitch));
                }
            var found = new Accuracy[kinds];
            for (int i = 0; i < kinds; i++)
            {
                if (yaws[i].Count == 0)
                    continue;
                yaws[i].Sort();
                pitches[i].Sort();
                found[i] = new Accuracy
                {
                    Seconds = yaws[i].Count * (AimTrack.Interval / (double)Ticks.PerSecond),
                    Yaw = Share(yaws[i], .5), YawWorstTenth = Share(yaws[i], .9), Pitch = Share(pitches[i], .5), PitchWorstTenth = Share(pitches[i], .9),
                };
            }
            return found;
        }

        private static float Share(List<float> sorted, double share) => sorted[(int)((sorted.Count - 1) * share)];
    }
}
