using System;
using System.Diagnostics;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// First person in a hole: gives <see cref="EyeLook"/> what it needs of the engine, which is where the heads of the doubles
    /// are and what is in front of a crosshair.
    /// </summary>
    internal sealed class EyeCamera
    {
        /// <summary>What the crosshair is on further away than this, in metres, is as good as nothing.</summary>
        private const float Furthest = 500;

        private readonly HoleTimeline _hole;
        private readonly Watchables _people;
        private readonly Func<int, Transform> _chestOf;
        private readonly Viewer _viewer;
        private readonly EyeLook _look;
        /// <summary>Finds the ground and the walls. Null when this version of the game can't tell which those are.</summary>
        private readonly GuardedStep _find;
        /// <summary>The two are null when reports are off.</summary>
        private readonly EyesReport _report;
        private readonly NearThings _near;
        /// <summary>Who is looked through now.</summary>
        private Watchable _who;
        private EyeSight _now;
        /// <summary>For that: where it begins, which way, and how far away the first thing is.</summary>
        private Vector3 _from, _way;
        private float _found;
        /// <summary>Finds what is between a player and their eyes. Null like the other.</summary>
        private readonly GuardedStep _clear;
        /// <summary>For that: how far away the eyes are, how big around what goes there is, and how much of the way is free.</summary>
        private float _far, _radius, _free;
        /// <summary>Of the last frame, for the report.</summary>
        private CameraPose _before;
        private Vector3 _feetBefore;
        private int _timeBefore;

        /// <param name="chestOf">Gives the chest of a player's double, or null when they have none now.</param>
        internal EyeCamera(HoleTimeline hole, Watchables people, float restingPitch, Func<int, Transform> chestOf, WatchReport report)
        {
            _hole = hole;
            _people = people;
            _chestOf = chestOf;
            _viewer = new Viewer(hole);
            _look = new EyeLook(restingPitch, Ahead, Free);
            if (GameAccess.Works(GameAccess.CrosshairSpots))
                _find = new GuardedStep(GameAccess.CrosshairSpots, FindWall, () => Notices.ShowMissing(GameAccess.CrosshairSpots));
            if (GameAccess.Works(GameAccess.EyeRoom))
                _clear = new GuardedStep(GameAccess.EyeRoom, FindRoom, () => report?.Off($"{GameAccess.EyeRoom} ({_clear.Problem})"));
            if (report == null)
                return;
            _report = report.Eyes;
            _near = new NearThings(_report);
        }

        /// <summary>Where the camera is and looks, but not how much it sees.</summary>
        /// <param name="aim">Where their camera pointed. Null for you, whose camera was recorded, and when it can't be told.</param>
        /// <param name="cut">It was somewhere else before.</param>
        internal CameraPose Move(int player, int seen, AimTrack aim, bool cut)
        {
            _who = _people.All[player];
            _now = SightOf(_who.Track, seen);
            if (player != Watchables.Me)
            {
                if (aim != null)
                {
                    aim.At(seen, out float yaw, out float pitch);
                    _now.Sees(yaw, pitch);
                }
            }
            // While you watched somebody your camera was with them.
            else if (_hole.Camera.Count > 0 && !_viewer.Watches(seen))
            {
                _hole.Camera.At(seen, out CameraPose recorded);
                _now.Sees(recorded);
            }
            CameraPose view = _look.Move(_now, cut, Share);
            Off = view.P - EyeLook.Usually(_now, Share);
            if (_report != null)
                Compare(view, cut);
            return view;
        }

        private static float Share => Settings.FirstPersonHeadMovement.Value / 100f;

        /// <summary>All but the camera.</summary>
        private EyeSight SightOf(EntityTrack player, int seen)
        {
            EyeSight now = EyeSight.Of(_hole, player, seen);
            Transform head = ScreenKit.HeadOn(_chestOf(player.Id));
            if (head != null)
                now.Head = head.position;
            return now;
        }

        /// <summary>How big whoever is looked through is, and how far their eyes are from where they would usually be.</summary>
        internal float Size => _now.Size;
        internal Vector3 Off { get; private set; }

        /// <summary>Where the eyes of a player would usually be now, also when nobody looks through them. False for who is never seen.</summary>
        internal bool Find(int player, int time, out Vector3 eyes, out float size)
        {
            eyes = Vector3.zero;
            size = 1;
            if (!(_hole.Entity(player) is EntityTrack track) || !LastSeen.Of(track, time, out int seen))
                return false;
            EyeSight now = SightOf(track, seen);
            eyes = EyeLook.Usually(now, Share);
            size = now.Size;
            return true;
        }

        private float Ahead(Vector3 from, Vector3 way)
        {
            _found = float.PositiveInfinity;
            _from = from;
            _way = way;
            _find?.Run();
            return Mathf.Min(_found, UprightBodies.Ahead(_hole, _people.All, _who, _now.Time, from, way));
        }

        /// <summary>What the game's camera doesn't go through is what a crosshair stops at. It names types of the game's.</summary>
        private void FindWall()
        {
            if (Physics.Raycast(_from, _way, out RaycastHit hit, Furthest, GameManager.LayerSettings.CameraCollidablesMask, QueryTriggerInteraction.Ignore))
                _found = hit.distance;
        }

        /// <summary>How much of the way to the eyes is free, for something as big around as what the camera draws near to itself.</summary>
        private float Free(Vector3 from, Vector3 to, float radius)
        {
            _free = 1;
            _far = (to - from).magnitude;
            // Written so that a number that is none is no way.
            if (_clear == null || !(_far > 1e-3f))
                return 1;
            _from = from;
            _way = (to - from) / _far;
            _radius = radius;
            _clear.Run();
            return _free;
        }

        /// <summary>The same things that a crosshair stops at. As the game's own camera does, it takes a line where something round would touch them from the start.</summary>
        private void FindRoom()
        {
            LayerMask solid = GameManager.LayerSettings.CameraCollidablesMask;
            if (Physics.CheckSphere(_from, _radius, solid, QueryTriggerInteraction.Ignore))
            {
                if (Physics.Raycast(_from, _way, out RaycastHit ground, EyeLook.Line(_far, _radius), solid, QueryTriggerInteraction.Ignore))
                    _free = EyeLook.Reach(ground.distance, -Vector3.Dot(_way, ground.normal), _radius) / _far;
            }
            else if (Physics.SphereCast(_from, _radius, _way, out RaycastHit hit, _far, solid, QueryTriggerInteraction.Ignore))
                _free = hit.distance / _far;
        }

        private void Compare(in CameraPose view, bool cut)
        {
            float passed = Math.Abs(_now.Time - _timeBefore) / (float)Ticks.PerSecond;
            if (!cut && passed > 0)
                _report.Moved(EyesReport.DoingAt(_who.Track, _now), ((view.P - _now.Place) - (_before.P - _feetBefore)).magnitude / passed, (float)Rotation.Angle(_before.R, view.R) / passed);
            _before = view;
            _feetBefore = _now.Place;
            _timeBefore = _now.Time;
        }

        /// <summary>For the check report, in every frame that shows what the last move said. The camera is there by now, and all that isn't drawn for it is hidden.</summary>
        internal void Check(Transform camera, float realSeconds)
        {
            if (_report == null)
                return;
            EyesDoing doing = EyesReport.DoingAt(_who.Track, _now);
            _report.Pass(doing, (_now.Head?.y - _now.Place.y) / _now.Size, (camera.position.y - _now.Place.y) / _now.Size, realSeconds);
            _report.Seen(Settings.FirstPersonBody.Value, Settings.FirstPersonHeadMovement.Value, EyeTrial.Now.HidesAround, realSeconds);
            _report.OfSize(_now.Size, realSeconds);
            _report.Pulled(doing, _look.Pulled, realSeconds);
            long from = Stopwatch.GetTimestamp();
            _near.Look(camera.position, Time.realtimeSinceStartupAsDouble);
            _report.Looked(Stopwatch.GetTimestamp() - from);
        }
    }
}
