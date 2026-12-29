using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The camera of a hole that is shown: what you saw, another player's view rebuilt, third person, their ball, or free.
    /// What it does by itself, such as gliding and flying, takes real time, however the replay plays.
    /// </summary>
    internal sealed class ViewerCamera
    {
        /// <summary>The clock doesn't run as far as this in one frame, in ticks, so it was set to another time.</summary>
        private const int Jump = Ticks.PerSecond / 2;
        /// <summary>Where the camera goes to see the hole: that far from it, and that far above it, in metres.</summary>
        private const float FromHole = 8, AboveHole = 3.5f;
        /// <summary>What the free camera sees, in degrees from top to bottom, when the game's own setting can't be read.</summary>
        private const float UsualFov = 60;
        private const string NoAim = "It can't be told where a player looked. Their view goes by where they face.";
        private const string Simpler = "Other views use a simpler camera, as the game's own can't be used.";

        internal readonly Watchables People;
        internal readonly ViewChoice Choice;
        /// <summary>A change of view is there at once, without gliding.</summary>
        internal bool Cuts;

        private readonly HoleTimeline _hole;
        private readonly Camera _camera;
        private readonly Transform _at;
        private readonly Vector3 _cup;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReport _report;
        private readonly CameraGlide _glide = new CameraGlide();
        private readonly Zoom _zoom = new Zoom();
        private readonly FreeFly _fly;
        private readonly float _usualFov, _restingPitch = Orbit.UsualPitch;
        /// <summary>What the view would show without the zoom.</summary>
        private float _ownFov;
        /// <summary>What the setting for the free camera said in the last frame.</summary>
        private float _widest;
        /// <summary>Where all the others looked.</summary>
        private readonly RebuiltAims _aims;
        /// <summary>That isn't known yet for the one who is to be watched. Until it is, the camera stays where it is.</summary>
        private bool _waits;
        private bool _toldProblem;
        /// <summary>Null until something is followed.</summary>
        private Orbit _orbit;
        /// <summary>How the cameras of third person and the ball are turned, in degrees.</summary>
        private float _yaw, _pitch;
        private Followed _followed;
        /// <summary>What follows has to be there at once: it was somewhere else, or some other time.</summary>
        private bool _afresh = true;
        private CameraPose _shown;
        private int _time;

        /// <param name="before">The one of the hole before, whose view goes on here. Null for the first.</param>
        internal ViewerCamera(HoleTimeline hole, Camera camera, Vector3 cup, int time, LastView before, WatchReport report)
        {
            _hole = hole;
            _camera = camera;
            _at = camera.transform;
            _cup = cup;
            _time = time;
            _report = report;
            People = new Watchables(hole);
            Choice = new ViewChoice(People.All.Count, Watchables.Me, i => IsHere(People.All[i]), i => HasLeft(People.All[i]), i => People.All[i].HasBall);
            float fov = UsualFov;
            if (GameAccess.Works(GameAccess.MouseFeel))
                new GuardedStep("reading the game's field of view", () => fov = FovSetting()).Run();
            float pitch = _restingPitch;
            // When it fails, making the game's camera says so.
            if (GameAccess.Works(GameAccess.Orbiting))
                new GuardedStep("reading how far down the camera looks", () => pitch = GameOrbit.ReadRestingPitch()).Try();
            if (float.IsFinite(pitch))
                _restingPitch = pitch;
            _ownFov = _usualFov = Mathf.Clamp(fov, Zoom.Least, Zoom.Most);
            if (!Recorded(out _shown))
                _shown = new CameraPose { P = _at.position, R = _at.rotation, Fov = fov };
            _fly = new FreeFly(cup);
            _fly.Start(_shown);
            if (before != null)
                GoOnFrom(before);
            _aims = new RebuiltAims(hole, People, _restingPitch);
            _aims.Begin();
        }

        private static float FovSetting() => GameSettings.All.Graphics.FieldOfView;

        private void GoOnFrom(LastView before)
        {
            _yaw = before.Yaw;
            _pitch = before.Pitch;
            int now = before.IsMe ? Watchables.Me : People.Find(before.Name);
            ViewKind kind = before.Kind;
            // Nobody asked for you in third person.
            if (now == Watchables.Me && !before.IsMe && kind != ViewKind.Free)
                kind = ViewKind.Player;
            Choice.Begin(kind, now);
            if (kind == ViewKind.Free)
                _zoom.Keep(_shown.Fov);
        }

        /// <summary>What the next hole has to know of this one.</summary>
        internal LastView Last => new LastView
        {
            Kind = Choice.Kind, Name = People.All[Choice.Watched].Name, IsMe = Choice.Watched == Watchables.Me, Yaw = _yaw, Pitch = _pitch,
        };

        /// <summary>It shows what the player who recorded the replay saw. While the camera is on its way there, it doesn't yet.</summary>
        internal bool IsOwn => Choice.IsOwn && !_glide.IsOn;

        /// <summary>Whose display goes with this view.</summary>
        /// <remarks>While it isn't known where somebody looked, the camera isn't there yet either, even after a cut.</remarks>
        internal WhoseScreen Screen(Viewer viewer, RebuiltScreens others, int time) =>
            new WhoseScreen(viewer, others, People.All[Choice.Watched], Choice.Watched == Watchables.Me, Choice.Kind, _glide.IsOn || _waits, time);

        /// <summary>The player whom the view is of, or 0.</summary>
        internal int Of => Choice.Kind == ViewKind.Free ? 0 : People.All[Choice.Watched].Id;

        /// <summary>The mouse can turn this view.</summary>
        internal bool IsTurned => Choice.Kind != ViewKind.Player;

        /// <summary>Somebody other than the one who is watched shows on the hole now.</summary>
        internal bool AreOthersHere()
        {
            for (int i = 0; i < People.All.Count; i++)
                if (i != Choice.Watched && IsHere(People.All[i]))
                    return true;
            return false;
        }

        private bool IsHere(Watchable one) => one.Track != null && LastSeen.Shows(one.Track, _time);

        /// <summary>Somebody who is still to come hasn't left: the camera waits where they will be.</summary>
        private bool HasLeft(Watchable one)
        {
            if (one.Track == null)
                return true;
            int at = one.Track.Presence.Find(_time);
            return at >= 0 && !one.Track.Presence.Values[at];
        }

        internal bool Show(ViewKind kind) => Change(() => Choice.Show(kind));

        internal bool ThirdPerson() => Change(Choice.ThirdPerson);

        internal bool Ball() => Change(Choice.Ball);

        internal bool Watch(int player) => Change(() => Choice.Watch(player));

        internal bool Cycle(int direction) => Change(() => Choice.Cycle(direction));

        internal void LetGo() => Show(ViewKind.Free);

        /// <returns>False when that can't be shown now. Then nothing has changed.</returns>
        private bool Change(Func<bool> choose)
        {
            ViewKind kind = Choice.Kind;
            int watched = Choice.Watched;
            if (!choose())
                return false;
            if (Choice.Kind == kind && Choice.Watched == watched)
                return true;
            if (Choice.Kind == ViewKind.Free)
            {
                FlyFromHere();
                return true;
            }
            // It begins as the camera is turned now. From then on it keeps the way it is turned to, also around another player.
            if (kind == ViewKind.Player || kind == ViewKind.Free)
                Rotation.Angles(_shown.R, out _yaw, out _pitch);
            _zoom.Reset();
            _afresh = true;
            Glide();
            return true;
        }

        private void Glide() => _glide.Begin(_shown, Cuts ? 0 : Settings.GlideSeconds.Value);

        /// <summary>The free camera begins exactly where the view was.</summary>
        private void FlyFromHere()
        {
            _glide.Stop();
            _fly.Start(_shown);
            _zoom.Keep(_shown.Fov);
        }

        /// <summary>To a place where the camera flies freely.</summary>
        internal void FlyTo(in CameraPose place)
        {
            Choice.LetGo();
            _fly.Start(place);
            _zoom.Keep(place.Fov);
            Glide();
        }

        /// <summary>Near the hole, on the side where the camera is, and looking at it.</summary>
        internal void FlyToHole()
        {
            Vector3 side = _shown.P - _cup;
            side.y = 0;
            side = side.sqrMagnitude < .01f ? Vector3.back : side.normalized;
            float away = Mathf.Sqrt(FromHole * FromHole - AboveHole * AboveHole);
            FlyTo(new CameraPose
            {
                P = _cup + side * away + Vector3.up * AboveHole, Fov = _usualFov,
                R = Rotation.FromAngles(Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg, Mathf.Atan2(AboveHole, away) * Mathf.Rad2Deg),
            });
        }

        /// <summary>Where the camera is, to be saved.</summary>
        internal CameraPose Place => _shown;

        /// <param name="degrees">To the right and down.</param>
        internal void Turn(Vector2 degrees)
        {
            // Closer up, the same turn moves the picture further.
            degrees *= Mathf.Min(1, _shown.Fov / _usualFov);
            if (Choice.Kind == ViewKind.Free)
                _fly.Turn(degrees.x, degrees.y);
            else if (IsTurned && float.IsFinite(degrees.x) && float.IsFinite(degrees.y))
            {
                _yaw = Rotation.Between(0, _yaw + degrees.x);
                _pitch = Mathf.Clamp(_pitch + degrees.y, -FreeFly.Steepest, FreeFly.Steepest);
            }
        }

        /// <summary>How far the wheel zooms out at most. Never less than the view has by itself, which can be set in the game to anything.</summary>
        private float Widest => Choice.Kind == ViewKind.Free ? Mathf.Max(Settings.WidestFreeCamera.Value, _usualFov) : Mathf.Max(Zoom.Widest, _ownFov);

        /// <summary>Your own view is as you saw it, so it can't be zoomed.</summary>
        internal void ZoomBy(float notches)
        {
            if (!Choice.IsOwn)
                _zoom.Scroll(notches * Settings.ZoomStep.Value, _shown.Fov, Widest);
        }

        /// <summary>The zoom key goes down.</summary>
        internal void TapZoom(double now)
        {
            if (!Choice.IsOwn)
                _zoom.Tap(now, _ownFov);
        }

        /// <summary>To be called at the start of every frame, before anybody can choose another view.</summary>
        internal void Pass(float realSeconds)
        {
            if (!_waits)
                _glide.Pass(realSeconds);
        }

        /// <summary>To be called once it is known which time a frame shows, before anyone is put where they were then.</summary>
        internal void Follow(int time)
        {
            if (Math.Abs((long)time - _time) > Jump)
            {
                _glide.Stop();
                _afresh = true;
            }
            _time = time;
            if (Choice.Refresh())
                FlyFromHere();
        }

        /// <summary>To be called at the end of every frame.</summary>
        /// <param name="flying">For the free camera, in metres a second: to the right, up and ahead.</param>
        /// <param name="speed">How fast the replay plays.</param>
        internal void Move(Vector3 flying, float speed, float realSeconds)
        {
            _waits = false;
            float widest = Settings.WidestFreeCamera.Value;
            // Only when it is set to less: a view that was wider when the camera was let go of stays as it is.
            if (widest < _widest && Choice.Kind == ViewKind.Free)
                _zoom.Limit(Widest);
            _widest = widest;
            _zoom.Pass(realSeconds, Settings.ZoomSmoothness.Value);
            if (Choice.Kind == ViewKind.Free)
                _fly.Move(flying, realSeconds, Settings.FreeCameraSoftness.Value);
            // Without anything to follow it stays where it is.
            if (Find(speed, realSeconds, out CameraPose view))
                _shown = _glide.Toward(view);
            _at.SetPositionAndRotation(_shown.P, _shown.R);
            _camera.fieldOfView = _shown.Fov;
            if (!_toldProblem && _aims.Problem is Exception problem)
                TellOf(problem);
            _report?.Views.Pass(Choice.Kind, Choice.IsOwn, realSeconds);
        }

        private bool Find(float speed, float realSeconds, out CameraPose view)
        {
            if (Choice.IsOwn)
                return Recorded(out view);
            if (Choice.Kind == ViewKind.Free)
            {
                view = _fly.Pose(_zoom.Of(_ownFov = _usualFov));
                return true;
            }
            view = default;
            if (!Followed.Find(_hole, People.All[Choice.Watched], Choice.Kind == ViewKind.Ball, _time, out Followed now))
                return false;
            bool aims = Choice.Kind == ViewKind.Player;
            float yaw = _yaw, pitch = _pitch;
            if (aims && !Aim(now, out yaw, out pitch))
            {
                _waits = true;
                return false;
            }
            bool cut = _afresh || Followed.IsCut(_followed, now);
            _followed = now;
            _afresh = false;
            _orbit ??= MakeOrbit();
            int rounds = Math.Max((int)Math.Ceiling(speed), 1);
            try
            {
                view = _orbit.Move(now, yaw, pitch, aims, cut, rounds, realSeconds);
            }
            catch (Exception e) when (!(_orbit is PlainOrbit))
            {
                _orbit = Plain(e);
                view = _orbit.Move(now, yaw, pitch, aims, cut, rounds, realSeconds);
            }
            _ownFov = view.Fov;
            view.Fov = _zoom.Of(_ownFov);
            return true;
        }

        /// <summary>Your view as it was recorded. With nothing recorded, the camera stays where it is.</summary>
        private bool Recorded(out CameraPose view)
        {
            _hole.Camera.At(_time, out view);
            // The file can say anything.
            view.Fov = Mathf.Clamp(view.Fov, Zoom.Least, Zoom.Most);
            return _hole.Camera.Count > 0;
        }

        /// <summary>Where the player who is watched looked. False while that isn't known yet.</summary>
        private bool Aim(in Followed now, out float yaw, out float pitch)
        {
            yaw = pitch = 0;
            if (!_aims.TryGet(Choice.Watched, out AimTrack aim))
                return false;
            if (aim != null)
            {
                aim.At(now.Seen, out yaw, out pitch);
                return true;
            }
            Notices.SayOnce(NoAim, NoAim);
            Rotation.Angles(now.R, out yaw, out _);
            pitch = _restingPitch;
            return true;
        }

        private void TellOf(Exception problem)
        {
            _toldProblem = true;
            Plugin.Log.LogError($"Failed: rebuilding a player's camera ({MessageTally.Causes(problem)}).\n{problem.StackTrace}");
            _report?.Off($"rebuilding a player's camera ({MessageTally.Causes(problem)})");
        }

        private Orbit MakeOrbit()
        {
            if (!GameAccess.Works(GameAccess.Orbiting))
                return Plain(null);
            try
            {
                return MakeGameOrbit();
            }
            catch (Exception e)
            {
                return Plain(e);
            }
        }

        /// <summary>A method of its own, as an update could take its types away.</summary>
        private static Orbit MakeGameOrbit() => new GameOrbit();

        /// <param name="why">Null when the log has said why, at the start.</param>
        private Orbit Plain(Exception why)
        {
            if (why != null)
            {
                Plugin.Log.LogError($"Failed: {GameAccess.Orbiting} ({MessageTally.Causes(why)}).\n{why.StackTrace}");
                _report?.Off($"{GameAccess.Orbiting} ({MessageTally.Causes(why)})");
            }
            Notices.SayOnce(Simpler, Simpler);
            return new PlainOrbit();
        }

        /// <summary>To be called while the hole's scene is still there.</summary>
        internal void End()
        {
            _aims.Stop();
            if (_aims.Count > 0)
                _report?.Aims(_aims.Count, _aims.Milliseconds);
            _orbit?.LetGo();
        }
    }

    /// <summary>Whose view a hole ended with, and how it was turned. The hole itself can go.</summary>
    internal sealed class LastView
    {
        internal ViewKind Kind;
        internal string Name;
        internal bool IsMe;
        /// <summary>In degrees, of third person and the ball.</summary>
        internal float Yaw, Pitch;
    }
}
