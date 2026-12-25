using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Something that moves through the world. Its path is a smooth curve through the samples, with a break where it hit
    /// something, jumped, rested or got on or off something.
    /// </summary>
    internal abstract class PathTrack<T> : Track<T>
    {
        protected PathTrack(int bytes) : base(bytes) { }

        protected abstract Vector3 Place(int i);

        protected abstract Mark MarkOf(int i);

        /// <summary>Whether there is no way from a sample to the next: it stays where it is until then.</summary>
        protected virtual bool Held(int i) => (MarkOf(i + 1) & Mark.Jump) != 0;

        /// <summary>Whether it was put somewhere else, or got on or off something, between two times.</summary>
        internal bool IsBroken(int from, int to)
        {
            int first = Math.Min(from, to);
            for (int i = Find(Math.Max(from, to)); i > 0 && Times[i] > first; i--)
                if (Held(i - 1))
                    return true;
            return false;
        }

        /// <summary>The place that far between a sample and the next.</summary>
        protected Vector3 Along(int i, float fraction)
        {
            Vector3 from = Place(i), way = Place(i + 1) - from, straight = from + way * fraction;
            int ticks = Times[i + 1] - Times[i];
            if (ticks > Stretch.Quiet)
                return straight;
            float left = 1 - fraction;
            return straight + (Bend(i, i - 1, way, ticks) * left - Bend(i + 1, i + 1, way, ticks) * fraction) * (left * fraction);
        }

        /// <summary>
        /// How much further than <paramref name="way"/> it would get at the speed it has at sample <paramref name="at"/>,
        /// one end of the way. <paramref name="other"/> is the stretch on that sample's other side. When that says nothing
        /// about this one, the speed is this one's own.
        /// </summary>
        private Vector3 Bend(int at, int other, Vector3 way, int ticks)
        {
            if (other < 0 || other + 1 >= Count || (MarkOf(at) & Mark.Corner) != 0 || Held(other))
                return Vector3.zero;
            int otherTicks = Times[other + 1] - Times[other];
            if (otherTicks > Stretch.Quiet)
                return Vector3.zero;
            return Stretch.Speed(way, ticks, Place(other + 1) - Place(other), otherTicks) * ticks - way;
        }
    }

    internal sealed class PoseTrack : PathTrack<PoseSample>
    {
        internal const int Bytes = 4 + 48;

        internal PoseTrack() : base(Bytes) { }

        /// <summary>Where it is, relative to that part of its carrier when it has one.</summary>
        internal void At(int time, out Vector3 p, out Quaternion r, out int carrier, out uint carrierNode)
        {
            if (Count == 0)
            {
                p = Vector3.zero;
                r = Quaternion.identity;
                carrier = 0;
                carrierNode = 0;
                return;
            }
            int i = Find(time, Stretch.Interval, out float fraction);
            ref PoseSample from = ref Values[i];
            carrier = from.Carrier;
            carrierNode = from.CarrierNode;
            bool still = fraction == 0 || Held(i);
            p = still ? from.P : Along(i, fraction);
            r = still ? from.R : Rotation.Slerp(from.R, Values[i + 1].R, fraction);
        }

        protected override Vector3 Place(int i) => Values[i].P;

        protected override Mark MarkOf(int i) => Values[i].Mark;

        // Places relative to different things can't be compared.
        protected override bool Held(int i) =>
            base.Held(i) || Values[i].Carrier != Values[i + 1].Carrier || Values[i].CarrierNode != Values[i + 1].CarrierNode;
    }

    /// <summary>The recording player's view at a moment.</summary>
    internal struct CameraPose
    {
        internal Vector3 P;
        internal Quaternion R;
        internal float Fov;
        internal bool FirstPerson;
    }

    internal sealed class CameraTrack : PathTrack<CameraSample>
    {
        internal const int Bytes = 4 + 40;

        internal CameraTrack() : base(Bytes) { }

        internal void At(int time, out CameraPose pose)
        {
            if (Count == 0)
            {
                pose = new CameraPose { R = Quaternion.identity };
                return;
            }
            int i = Find(time, Stretch.CameraInterval, out float fraction);
            ref CameraSample from = ref Values[i];
            pose = new CameraPose { P = from.P, R = from.R, Fov = from.Fov, FirstPerson = from.FirstPerson };
            if (fraction == 0 || Held(i))
                return;
            pose.P = Along(i, fraction);
            pose.R = Rotation.Slerp(from.R, Values[i + 1].R, fraction);
            pose.Fov = Stretch.Blend(from.Fov, Values[i + 1].Fov, fraction);
        }

        protected override Vector3 Place(int i) => Values[i].P;

        protected override Mark MarkOf(int i) => Values[i].Mark;
    }
}
