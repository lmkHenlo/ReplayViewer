using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What one layer of an animator shows at a moment.</summary>
    internal struct AnimPose
    {
        internal int State;
        /// <summary>How far through, counting whole rounds up: 2.25 is a quarter into the third.</summary>
        internal float Phase;
        /// <summary>What it is changing to, or 0, and how much of that shows.</summary>
        internal int Next;
        internal float NextPhase, Blend;
        internal float Weight;
    }

    /// <summary>
    /// What one layer of an animator plays. An animation never runs backward from one sample to the next: until the
    /// sample that shows something else, or the same from its beginning, it plays on.
    /// </summary>
    internal sealed class AnimTrack : Track<AnimSample>
    {
        internal const int Bytes = 4 + 40;
        /// <summary>The most rounds a tick that an animation plays on at, far above any real one.</summary>
        private const float Fastest = 4f / Stretch.Interval;
        internal uint Node;
        internal int Layer;
        /// <summary>
        /// It was saved in straight lines (<see cref="AnimGate"/>): between two samples that show the same it goes evenly
        /// from one to the other, however far apart they are, and hasn't stood still.
        /// </summary>
        internal bool InLines;

        internal AnimTrack() : base(Bytes) { }

        internal void At(int time, out AnimPose pose)
        {
            if (Count == 0)
            {
                pose = default;
                return;
            }
            int i = Find(time, Stretch.Interval, out float fraction);
            if (IsLine(i))
                fraction = (time - Times[i]) / (float)Moving(i);
            ref AnimSample from = ref Values[i];
            pose = new AnimPose { State = from.State, Phase = from.Phase, Next = from.Next, NextPhase = from.NextPhase, Blend = from.Blend, Weight = from.Weight };
            if (fraction > 0)
                Play(ref pose, i, fraction);
            pose.Blend = Mathf.Clamp01(pose.Blend);
            pose.Weight = Mathf.Clamp01(pose.Weight);
        }

        /// <summary>Moves what a sample shows that far toward the next.</summary>
        private void Play(ref AnimPose pose, int i, float fraction)
        {
            ref AnimSample from = ref Values[i], to = ref Values[i + 1];
            int ticks = Moving(i);
            float passed = ticks * fraction;
            pose.Weight = Stretch.Blend(from.Weight, to.Weight, fraction);

            bool same = to.State == from.State && to.Phase >= from.Phase;
            pose.Phase = same ? Stretch.Blend(from.Phase, to.Phase, fraction) : from.Phase + Onward(i, false) * passed;
            if (same && from.Next == 0 && to.Next != 0)
            {
                // The change began somewhere in between.
                pose.Next = to.Next;
                pose.NextPhase = to.NextPhase - After(i + 1, true) * (ticks - passed);
                if (to.NextPhase >= 0)
                    pose.NextPhase = Mathf.Max(pose.NextPhase, 0);
                pose.Blend = to.Blend * fraction;
                return;
            }

            // Where the change is at the next sample. When that doesn't say, it goes on.
            float nextPhase = float.NegativeInfinity, blend = from.Blend;
            if (same && to.Next == from.Next)
            {
                nextPhase = to.NextPhase;
                blend = to.Blend;
            }
            else if (same)
                blend = to.State == from.Next ? 1 : 0;
            else if (from.Next != 0 && to.State == from.Next)
            {
                nextPhase = to.Phase;
                blend = 1;
            }
            pose.NextPhase = nextPhase >= from.NextPhase ? Stretch.Blend(from.NextPhase, nextPhase, fraction) : from.NextPhase + Onward(i, true) * passed;
            pose.Blend = Stretch.Blend(from.Blend, blend, fraction);
        }

        /// <summary>How far an animation gets in a tick when it plays on after a sample: its state, or its next one.</summary>
        private float Onward(int i, bool next)
        {
            int animation = next ? Values[i].Next : Values[i].State;
            if (animation == 0)
                return 0;
            if (Speed(i - 1, next, next, out float speed) || !next && Speed(i - 1, true, false, out speed))
                return speed;
            if (Values[i + 1].State == animation)
                return After(i + 1, false);
            return Values[i + 1].Next == animation ? After(i + 1, true) : 0;
        }

        /// <summary>The speed a sample's animation has from there on, or 0 when the next sample doesn't say.</summary>
        private float After(int i, bool next) =>
            Speed(i, next, next, out float speed) || next && Speed(i, true, false, out speed) ? speed : 0;

        /// <summary>
        /// The speed of an animation between a sample and the next. False when they don't both show it, or it began again.
        /// </summary>
        /// <param name="fromNext">Whether it is what the first sample was changing to, not its state.</param>
        /// <param name="toNext">The same for the second.</param>
        private bool Speed(int i, bool fromNext, bool toNext, out float speed)
        {
            speed = 0;
            if (i < 0 || i + 1 >= Count)
                return false;
            ref AnimSample from = ref Values[i], to = ref Values[i + 1];
            float way = (toNext ? to.NextPhase : to.Phase) - (fromNext ? from.NextPhase : from.Phase);
            if ((fromNext ? from.Next : from.State) != (toNext ? to.Next : to.State) || way < 0)
                return false;
            speed = Mathf.Min(way / Moving(i), Fastest);
            return true;
        }

        /// <summary>For how many ticks before the next sample it was moving.</summary>
        private int Moving(int i) => IsLine(i) ? Times[i + 1] - Times[i] : Stretch.Moving(Times[i], Times[i + 1], Stretch.Interval);

        /// <summary>Whether a straight line leads from a sample to the next.</summary>
        private bool IsLine(int i)
        {
            if (!InLines || i + 1 >= Count)
                return false;
            ref AnimSample from = ref Values[i], to = ref Values[i + 1];
            return to.State == from.State && to.Next == from.Next && to.Phase >= from.Phase && to.NextPhase >= from.NextPhase;
        }
    }
}
