using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What is known at a moment of the player whose eyes a camera is at.</summary>
    internal struct EyeSight
    {
        /// <summary>The time that this is of, in ticks: the last one at which they could be seen.</summary>
        internal int Time;
        /// <summary>Their own place, also in a cart, and which way the body is turned, in degrees.</summary>
        internal Vector3 Place;
        internal float Facing;
        /// <summary>How many times as big as others they are.</summary>
        internal float Size;
        /// <summary>Where the head of their double is. Null when that can't be told now.</summary>
        internal Vector3? Head;
        internal bool Rides, IsKnockedOut, AimsItem;

        /// <summary>Whether anything is known of where they looked.</summary>
        internal bool HasCamera;
        /// <summary>It is their real camera, which was recorded with its place. Else it was rebuilt, and only says where it pointed.</summary>
        internal bool IsRecorded;
        internal Vector3 CameraAt;
        /// <summary>Where it pointed, in degrees: around and down.</summary>
        internal float Yaw, Pitch;

        /// <summary>All but the camera and the head.</summary>
        internal static EyeSight Of(HoleTimeline hole, EntityTrack player, int seen)
        {
            var now = new EyeSight { Time = seen, Size = Followed.SizeOf(player, seen), Rides = HeadNames.Rides(player, seen) };
            hole.PlaceOf(player, seen, out now.Place, out Quaternion turn);
            Rotation.Angles(turn, out now.Facing, out _);
            var look = (Look)(player.Step(StepKind.Look, 0)?.At(seen) ?? 0);
            now.IsKnockedOut = (look & Look.KnockedOut) != 0;
            now.AimsItem = (look & Look.AimingItem) != 0 && !now.IsKnockedOut && !now.Rides;
            return now;
        }

        internal void Sees(in CameraPose recorded)
        {
            HasCamera = IsRecorded = true;
            CameraAt = recorded.P;
            Rotation.Angles(recorded.R, out Yaw, out Pitch);
        }

        internal void Sees(float yaw, float pitch)
        {
            HasCamera = true;
            Yaw = yaw;
            Pitch = pitch;
        }
    }

    /// <summary>
    /// The camera at a player's eyes. A game that is played from behind has none, so it is made of three things: a place above
    /// the feet that the head moves a little, the way the body is turned, and the way their own camera looked. The horizon stays
    /// level. All that is soft goes by the time that passes in the replay, so that it stands still in a pause and is the same
    /// at every speed and in reverse.
    /// </summary>
    internal sealed class EyeLook
    {
        /// <summary>How high the eyes are, for somebody of the usual size, in metres. The game measures aims from there, too.</summary>
        internal const float Height = 1.5f;
        /// <summary>From where on they go along with more of the head's movement, and from where on with all, in metres: with somebody who falls or dives.</summary>
        private const float Little = .35f, Much = .9f;
        /// <summary>To this many degrees beside the body they look where the camera does. Further around they turn back ahead.</summary>
        internal const float Widest = 60;
        /// <summary>How far down the eyes look when the camera behind the player rests, in degrees.</summary>
        internal const float RestingPitch = 4;
        private const float Steepest = FreeFly.Steepest;
        /// <summary>What comes after something else has gone most of the way in so many seconds.</summary>
        private const float HeadSoftness = .12f, BodySoftness = .3f, DistanceSoftness = .15f;
        /// <summary>How long it takes to go from one way of looking to another.</summary>
        private const float AimSeconds = .2f, KnockoutSeconds = .3f;
        /// <summary>The way from where a body surely is to the eyes begins so far over the feet at most, in metres, and what goes along it is so big around.</summary>
        private const float Safe = .5f, Round = .15f, Roundest = .3f;
        /// <summary>What a way goes along flatter than this counts as so flat, or something round would be stopped by it from far away.</summary>
        private const float Flattest = .1f;
        /// <summary>What comes back out of a wall has gone most of the way in so many seconds.</summary>
        private const float WallSoftness = .15f;
        /// <summary>What the crosshair is on is at least so far ahead of the eyes, in metres. Nearer it would be beside them.</summary>
        private const float Nearest = 1;

        /// <summary>
        /// The ways to look: ahead of the body, where the camera did but not far beside the body, where the camera did whatever
        /// the body does, to the spot under the crosshair, and exactly as the camera did.
        /// </summary>
        private enum Way { Body, Camera, CameraAlone, Crosshair, Aim }

        private readonly float _restingPitch;
        /// <summary>Infinity for none.</summary>
        private readonly Func<Vector3, Vector3, float> _ahead;
        /// <summary>From 0 to 1. Null when nobody can tell.</summary>
        private readonly Func<Vector3, Vector3, float, float> _free;
        private int _time;
        /// <summary>How far the head is from where it is when they stand, softened.</summary>
        private Vector3 _off;
        private bool _hasHead;
        /// <summary>How much of the way to where the eyes belong they are, softened.</summary>
        private float _open = 1;
        private float _facing;
        /// <summary>One by how far away the crosshair's spot is, softened.</summary>
        private float _nearness;
        private Way _way;
        private float _yaw, _pitch;
        /// <summary>What was between the old way of looking and the new one when it changed, and how much time is left of that.</summary>
        private float _yawLeft, _pitchLeft, _left, _length;

        /// <param name="restingPitch">How far down the game's camera looks when nobody has turned it.</param>
        /// <param name="ahead">From where, and which way: how far away the first thing is.</param>
        /// <param name="free">From where, to where, and how big around: how much of the way is free.</param>
        internal EyeLook(float restingPitch, Func<Vector3, Vector3, float> ahead, Func<Vector3, Vector3, float, float> free = null)
        {
            _restingPitch = Rests(restingPitch);
            _ahead = ahead;
            _free = free;
        }

        /// <summary>How far from where they belong the eyes were in the last move, in metres, as something was in the way.</summary>
        internal float Pulled { get; private set; }

        /// <summary>Where the eyes are and look. The rest of the pose is for others to say.</summary>
        /// <param name="cut">What came before was somewhere else, some other time or somebody else.</param>
        /// <param name="share">How much of the head's movement they go along with while it is a small one, from 0 to 1.</param>
        internal CameraPose Move(in EyeSight now, bool cut, float share = 0)
        {
            float passed = cut ? float.PositiveInfinity : Math.Abs((float)now.Time - _time) / Ticks.PerSecond;
            _time = now.Time;
            Vector3 eyes = Outside(now, now.Place + Raised(now, cut, passed, share), passed);
            _facing = cut ? now.Facing : Rotation.Between(0, _facing + Rotation.Between(_facing, now.Facing) * After(passed, BodySoftness));
            Look(now, eyes, cut, passed);
            return new CameraPose { P = eyes, R = Rotation.FromAngles(_yaw, _pitch) };
        }

        /// <summary>How much of the way something soft goes in a time.</summary>
        private static float After(float passed, float softness) => 1 - Mathf.Exp(-passed / softness);

        /// <summary>From the feet to the eyes. Up is up in the world, whatever way the body is turned.</summary>
        private Vector3 Raised(in EyeSight now, bool cut, float passed, float share)
        {
            if (cut)
            {
                _hasHead = false;
                _off = Vector3.zero;
            }
            if (IsOff(now, out Vector3 off))
            {
                _off = _hasHead ? Stretch.Blend(_off, off, After(passed, HeadSoftness)) : off;
                _hasHead = true;
            }
            return Raised(now, _off, share);
        }

        private static Vector3 Raised(in EyeSight now, Vector3 off, float share)
        {
            // Whoever sits is lower, and that isn't a movement.
            float all = now.Rides ? 1 : ShareAt(off.magnitude / now.Size, share);
            return Height * now.Size * Vector3.up + off * all;
        }

        /// <summary>How far the head is from where it is when they stand. False when that can't be told.</summary>
        private static bool IsOff(in EyeSight now, out Vector3 off)
        {
            off = Vector3.zero;
            if (!(now.Head is Vector3 head))
                return false;
            off = head - now.Place - HeadNames.HeadHeight * now.Size * Vector3.up;
            return float.IsFinite(off.sqrMagnitude);
        }

        /// <summary>Where the eyes of somebody would be if nothing about them were soft and nothing in their way: also of one whom nobody looks through.</summary>
        /// <param name="share">As in <see cref="Move"/>.</param>
        internal static Vector3 Usually(in EyeSight now, float share) => now.Place + Raised(now, IsOff(now, out Vector3 off) ? off : Vector3.zero, share);

        /// <summary>
        /// Where the eyes can be: not in a wall, a roof or a slope, where a head can get that lies down or is a giant's. They are
        /// pulled back toward the player's middle as far as it takes, at once, and are let go of softly.
        /// </summary>
        private Vector3 Outside(in EyeSight now, Vector3 eyes, float passed)
        {
            Pulled = 0;
            float height = eyes.y - now.Place.y;
            // Carts go close to things, and whoever sits in one is in the open.
            if (_free == null || now.Rides)
            {
                _open = 1;
                return eyes;
            }
            // With the head below the feet no way leads down to it, so nothing is looked for. What pulled until then lets go as softly as ever.
            Vector3 safe = now.Place + Mathf.Clamp(height / 2, 0, Safe * now.Size) * Vector3.up;
            float free = height > 0 ? _free(safe, eyes, Mathf.Min(Round * now.Size, Roundest)) : 1;
            // Written so that a number that is none is no wall.
            free = free < 1 ? Mathf.Max(free, 0) : 1;
            _open = Mathf.Min(free, _open + (free - _open) * After(passed, WallSoftness));
            if (free == 1 && _open > .999f)
                _open = 1;
            if (_open == 1)
                return eyes;
            Vector3 there = Stretch.Blend(safe, eyes, _open);
            Pulled = (eyes - there).magnitude;
            return there;
        }

        /// <summary>
        /// How far something round can go until it touches a surface that a line along its middle hits. For something that touches
        /// it from the start, which the engine leaves out when it is asked for that: whoever lies on the ground is as low as that.
        /// </summary>
        /// <param name="hit">How far away the line hits it.</param>
        /// <param name="steepness">How squarely, from 0 for along it to 1.</param>
        internal static float Reach(float hit, float steepness, float radius) => Mathf.Max(hit - radius / Mathf.Max(steepness, Flattest), 0);

        /// <summary>How far the line has to go, to find what something round would touch on a way that long.</summary>
        internal static float Line(float way, float radius) => way + radius / Flattest;

        /// <summary>How much of the head's movement counts when it is that far from its rest, in metres.</summary>
        internal static float ShareAt(float off, float share)
        {
            float way = Mathf.Clamp01((off - Little) / (Much - Little));
            return share + (1 - share) * Smooth(way);
        }

        internal static float Smooth(float way) => way * way * (3 - 2 * way);

        /// <summary>
        /// How far beside the body the eyes look when the camera looks that far beside it, in degrees within 180. The camera can
        /// look at the player's face, and nobody runs along with their head turned to their back.
        /// </summary>
        internal static float Beside(float camera)
        {
            float far = Math.Abs(camera);
            return far <= Widest ? camera : Math.Sign(camera) * Widest * (1 - Smooth(Mathf.Clamp01((far - Widest) / (180 - Widest))));
        }

        /// <summary>How far down the eyes look for a camera behind the player that looks so far down, in degrees.</summary>
        /// <param name="resting">How far down that one looks when nobody has turned it.</param>
        internal static float Down(float camera, float resting) => Bent(camera, Rests(resting), RestingPitch);

        /// <summary>The other way round: how far down a camera behind the player looks for eyes that look so far down.</summary>
        internal static float Behind(float eyes, float resting) => Bent(eyes, RestingPitch, Rests(resting));

        /// <summary>A line with a bend in it, which leaves straight up and straight down as they are.</summary>
        private static float Bent(float at, float bend, float to)
        {
            at = Mathf.Clamp(at, -Steepest, Steepest);
            return at < bend ? -Steepest + (at + Steepest) * (to + Steepest) / (bend + Steepest) : Steepest - (Steepest - at) * (Steepest - to) / (Steepest - bend);
        }

        /// <summary>An update of the game could rest its camera anywhere. The line needs room at both sides of it.</summary>
        private static float Rests(float pitch) => float.IsFinite(pitch) ? Mathf.Clamp(pitch, -60, 60) : Orbit.UsualPitch;

        private void Look(in EyeSight now, Vector3 eyes, bool cut, float passed)
        {
            Way way = WayOf(now), before = _way;
            bool isNew = cut || way != before;
            _way = way;
            float yaw = now.Yaw, pitch = now.HasCamera ? Down(now.Pitch, _restingPitch) : RestingPitch;
            switch (way)
            {
                case Way.Body:
                    yaw = _facing;
                    break;
                case Way.Camera:
                    yaw = _facing + Beside(Rotation.Between(_facing, now.Yaw));
                    break;
                case Way.Crosshair:
                    // What was softened was for something that was aimed before.
                    LookAt(now, eyes, isNew ? 1 : After(passed, DistanceSoftness), out yaw, out pitch);
                    break;
                case Way.Aim:
                    pitch = Mathf.Clamp(now.Pitch, -Steepest, Steepest);
                    break;
            }
            if (cut)
                _left = 0;
            else if (isNew)
            {
                // It goes on from exactly where they looked, and what is between the two goes away.
                _yawLeft = Rotation.Between(yaw, _yaw);
                _pitchLeft = _pitch - pitch;
                _left = _length = way == Way.Crosshair || way == Way.Aim || before == Way.Crosshair || before == Way.Aim ? AimSeconds : KnockoutSeconds;
            }
            else
                _left = Mathf.Max(_left - passed, 0);
            float rest = _left > 0 ? Smooth(_left / _length) : 0;
            _yaw = Rotation.Between(0, yaw + _yawLeft * rest);
            _pitch = pitch + _pitchLeft * rest;
        }

        private static Way WayOf(in EyeSight now)
        {
            if (!now.HasCamera)
                return Way.Body;
            if (!now.IsRecorded)
                return now.AimsItem ? Way.Aim : Way.CameraAlone;
            // A body that tumbles about says nothing. A camera that was rebuilt already goes by the body.
            return now.AimsItem ? Way.Crosshair : now.IsKnockedOut ? Way.CameraAlone : Way.Camera;
        }

        /// <summary>
        /// To the spot that the crosshair of their camera was on. How far away that is changes at once when the crosshair goes over
        /// an edge, so it is softened: as one by the distance from the eyes, which is 0 for what is far away.
        /// </summary>
        private void LookAt(in EyeSight now, Vector3 eyes, float share, out float yaw, out float pitch)
        {
            Vector3 way = Rotation.FromAngles(now.Yaw, now.Pitch) * Vector3.forward;
            // Beside the eyes, on the way from the camera to the spot. The camera can go to and fro behind them.
            Vector3 beside = now.CameraAt + way * Mathf.Max(Vector3.Dot(eyes - now.CameraAt, way), 0);
            float nearest = Nearest * now.Size, ahead = _ahead(beside + way * nearest, way);
            // Written so that a number that is none is far away.
            float nearness = ahead >= 0 ? 1 / (nearest + ahead) : 0;
            _nearness += (nearness - _nearness) * share;
            Vector3 to = way + (beside - eyes) * _nearness;
            yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Sqrt(to.x * to.x + to.z * to.z)) * Mathf.Rad2Deg, -Steepest, Steepest);
        }
    }
}
