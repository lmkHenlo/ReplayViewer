using System;
using System.Text;
using UnityEngine;

namespace ReplayViewer
{
    internal enum FollowedKind { Player, Cart, Ball }

    /// <summary>What a player aims, as far as the game's camera goes somewhere else for it. Swing is also for all other items.</summary>
    internal enum Stance { None, Swing, FreezeBomb, Thunderstorm, Wall }

    /// <summary>What a camera follows, at a moment.</summary>
    internal struct Followed
    {
        /// <summary>The slot of the player animator's numbers that says how far a swing is drawn back.</summary>
        private const int SwingCharge = 16;
        /// <summary>The layer of the player's animator that draws back, and its states while it does.</summary>
        private const int UpperBody = 1;
        private static readonly int[] Charging =
        {
            StateOf("Upper body.Swing.Charge swing.Charge regular swing"), StateOf("Upper body.Swing.Fully charged swing cycle.Fully charged regular swing"),
            StateOf("Upper body.Swing.Charge swing.Charge putt"), StateOf("Upper body.Swing.Fully charged swing cycle.Fully charged putt"),
        };
        /// <summary>A file can say any size.</summary>
        private const float Smallest = .1f, Largest = 10;

        internal EntityTrack Thing;
        internal FollowedKind Kind;
        internal Vector3 P;
        internal Quaternion R;
        /// <summary>The time that this shows: the last one at which it could be seen.</summary>
        internal int Seen;
        /// <summary>How many times as big as others a player is.</summary>
        internal float Size;
        internal Stance Aims;
        /// <summary>From 0 to 1.</summary>
        internal float Charge;

        /// <summary>What the engine knows a state by.</summary>
        private static int StateOf(string name)
        {
            byte[] text = Encoding.ASCII.GetBytes(name);
            return unchecked((int)Crc32.Of(text, 0, text.Length));
        }

        /// <returns>False for what is never seen in the hole.</returns>
        internal static bool Find(HoleTimeline hole, Watchable who, bool ball, int time, out Followed found)
        {
            found = new Followed { Size = 1, Thing = ball ? who.BallAt(time) : null, Kind = FollowedKind.Ball };
            // Without a place where the ball shows next or showed last, it is the player.
            ball = found.Thing != null;
            if (!ball)
            {
                found.Thing = who.Track;
                found.Kind = FollowedKind.Player;
            }
            if (found.Thing == null || !LastSeen.Of(found.Thing, time, out found.Seen))
                return false;
            if (!ball)
                found.LookAt(hole);
            return hole.PlaceOf(found.Thing, found.Kind == FollowedKind.Cart ? hole.CarrierTime(found.Thing.Id, found.Seen) : found.Seen, out found.P, out found.R);
        }

        private void LookAt(HoleTimeline hole)
        {
            EntityTrack player = Thing;
            if (player.Node(PlayerNodes.Bones) is NodeTrack bones)
            {
                bones.At(Seen, out NodePose size);
                Size = Mathf.Clamp(size.S.y, Smallest, Largest);
            }
            player.Pose.At(Seen, out _, out _, out int carrier, out _);
            if (hole.Entity(carrier) is EntityTrack cart && cart.HasPlace)
            {
                Thing = cart;
                Kind = FollowedKind.Cart;
                return;
            }
            Aims = StanceOf(player, Seen);
            if (Aims == Stance.Swing && IsCharging(player, Seen))
                Charge = Mathf.Clamp01(player.Number(SwingCharge)?.At(Seen) ?? 0);
        }

        /// <summary>The number stays as it was after a swing, so only the animation tells whether the next one is drawn back.</summary>
        private static bool IsCharging(EntityTrack player, int time)
        {
            if (!(player.Anim(0, UpperBody) is AnimTrack arms))
                return false;
            arms.At(time, out AnimPose pose);
            return Array.IndexOf(Charging, pose.Next != 0 ? pose.Next : pose.State) >= 0;
        }

        private static Stance StanceOf(EntityTrack player, int time)
        {
            var look = (Look)player.Step(StepKind.Look, 0).At(time);
            if ((look & Look.AimingSwing) != 0)
                return Stance.Swing;
            if ((look & Look.AimingItem) == 0)
                return Stance.None;
            switch ((EquipmentType)(player.Step(StepKind.RightHand, 0)?.At(time) ?? 0))
            {
                case EquipmentType.FreezeBomb:
                    return Stance.FreezeBomb;
                case EquipmentType.ThunderstormBottle:
                case EquipmentType.ThunderstormCap:
                case EquipmentType.ThunderstormWhole:
                    return Stance.Thunderstorm;
                case EquipmentType.Wall:
                    return Stance.Wall;
                default:
                    return Stance.Swing;
            }
        }

        /// <summary>Whether there is no way from the one to the other: it is something else now, or it was put somewhere else.</summary>
        internal static bool IsCut(in Followed before, in Followed now) =>
            !ReferenceEquals(before.Thing, now.Thing) || now.Thing != null && now.Thing.Pose.IsBroken(before.Seen, now.Seen);
    }

    /// <summary>How far from its usual place the camera is.</summary>
    internal struct Offset
    {
        /// <summary>In metres to the right, up and ahead, as the camera sees it.</summary>
        internal Vector3 Way;
        /// <summary>In metres further back.</summary>
        internal float Distance;
    }

    /// <summary>Moves the camera to where it is for aiming, and back.</summary>
    internal sealed class OffsetMove
    {
        private Offset _from, _to;
        private float _length, _passed;
        private bool _speedsUp;

        internal Offset Now { get; private set; }
        internal bool IsOn { get; private set; }

        /// <param name="speedsUp">Whether it begins slowly, or ends so.</param>
        internal void Begin(Offset to, float seconds, bool speedsUp)
        {
            _from = Now;
            _to = to;
            _length = seconds;
            _passed = 0;
            _speedsUp = speedsUp;
            IsOn = true;
        }

        internal void Step(float seconds)
        {
            if (!IsOn)
                return;
            _passed += seconds;
            IsOn = _passed < _length;
            if (!IsOn)
            {
                Now = _to;
                return;
            }
            float way = _passed / _length;
            way = _speedsUp ? way * way : 1 - (1 - way) * (1 - way);
            Now = new Offset { Way = Stretch.Blend(_from.Way, _to.Way, way), Distance = Stretch.Blend(_from.Distance, _to.Distance, way) };
        }
    }
}
