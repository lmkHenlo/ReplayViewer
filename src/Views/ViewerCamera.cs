using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The camera of a hole that is shown: what you saw, another player's view rebuilt, first person, third person, their ball, or free.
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
        /// <summary>At somebody's eyes the camera draws what is as near as this, in metres: their hands and what is in them.</summary>
        private const float NearEyes = .05f;
        /// <summary>How high above the ground a player's chest is, in metres.</summary>
        private const float Chest = 1;
        private const string NoAim = "It can't be told where a player looked. Their view goes by where they face.";
        private const string NoEyes = "First person can't be shown in this hole. Third person is shown instead.";
        private const string NoScope = "Other players' railgun scopes can't be shown in this hole.";
        private const string Simpler = "Other views use a simpler camera, as the game's own can't be used.";

        internal readonly Watchables People;
        internal readonly ViewChoice Choice;
        /// <summary>A change of view is there at once, without gliding.</summary>
        internal bool Cuts;

        private readonly HoleTimeline _hole;
        private readonly Camera _camera;
        private readonly Transform _at;
        private readonly Vector3 _cup;
        private readonly Viewer _viewer;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReport _report;
        private readonly CameraGlide _glide = new CameraGlide();
        /// <summary>Whose eyes the camera is at or near to, as it was in the last frame.</summary>
        internal readonly NearEyes Near = new NearEyes();
        private readonly Zoom _zoom = new Zoom();
        private readonly FreeFly _fly;
        private readonly float _usualFov, _restingPitch = Orbit.UsualPitch;
        /// <summary>What the view would show without the zoom.</summary>
        private float _ownFov;
        /// <summary>What the setting for the free camera said in the last frame.</summary>
        private float _widest;
        /// <summary>Where all the others looked.</summary>
        private readonly RebuiltAims _aims;
        /// <summary>Null once it has failed.</summary>
        private EyeCamera _eyes;
        /// <summary>The other player through whose scope the view was when the camera last stood still, or 0.</summary>
        private int _scopeLeft;
        /// <summary>You looked through a scope then, which the game shows in first person itself.</summary>
        private bool _hasScope;
        /// <summary>When others did. Null when this version of the game doesn't say what they see there, or once that has failed.</summary>
        private RebuiltScopes _scopes;
        /// <summary>The scope that the one who is watched, by their number, looks through then. Null when they don't.</summary>
        private ScopeStay _scope;
        private int _scopeOf;
        /// <summary>What is shown was worked out for somebody's eyes, and not for a camera behind them.</summary>
        private bool _isAtEyes;
        /// <summary>How near the camera drew before it was at somebody's eyes. Null while it isn't.</summary>
        private float? _nearBefore;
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
        /// <summary>The id of who is to be watched once it is known which time that is at, or 0.</summary>
        private int _next;
        /// <summary>The view that the hole before ended with. Null once this one has begun, and in the first.</summary>
        private ViewKind? _kindBefore;
        /// <summary>The time at which the one whom the free camera stays on was last seen, as of the last frame.</summary>
        private int _facedAt;
        /// <summary>It doesn't swing to them, as the replay jumped to where they are.</summary>
        private bool _facesAtOnce;

        /// <param name="before">The one of the hole before, whose view goes on here. Null for the first.</param>
        /// <param name="chestOf">Gives the chest of a player's double, or null when they have none now.</param>
        internal ViewerCamera(HoleTimeline hole, Camera camera, Vector3 cup, int time, LastView before, WatchReport report, Func<int, Transform> chestOf)
        {
            _hole = hole;
            _camera = camera;
            _at = camera.transform;
            _cup = cup;
            _time = time;
            _report = report;
            _viewer = new Viewer(hole);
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
            _eyes = new EyeCamera(hole, People, _restingPitch, chestOf, report);
            if (GameAccess.Works(GameAccess.OthersScope))
                new GuardedStep(GameAccess.OthersScope, () => _scopes = new RebuiltScopes(hole, GameRules.Scope())).Run();
        }

        private static float FovSetting() => GameSettings.All.Graphics.FieldOfView;

        private void GoOnFrom(LastView before)
        {
            _yaw = before.Yaw;
            _pitch = before.Pitch;
            int now = before.IsMe ? Watchables.Me : People.Find(before.Name);
            ViewKind kind = before.Kind;
            _kindBefore = kind;
            // Nobody asked for you in third person.
            if (now == Watchables.Me && !before.IsMe && kind != ViewKind.Free)
                kind = ViewKind.Player;
            Choice.Begin(kind, now);
            if (kind != ViewKind.Free)
                return;
            _zoom.Keep(_shown.Fov);
            // Not on you when it was on somebody who isn't in this hole.
            IsFacing = before.IsFacing && before.IsMe == (now == Watchables.Me) && CanFace();
        }

        /// <summary>What the next hole has to know of this one.</summary>
        internal LastView Last => new LastView
        {
            Kind = Choice.Kind, Name = People.All[Choice.Watched].Name, IsMe = Choice.Watched == Watchables.Me, Yaw = _yaw, Pitch = _pitch,
            IsFacing = IsFacing,
        };

        /// <summary>It shows what the player who recorded the replay saw. While the camera is on its way there, it doesn't yet.</summary>
        internal bool IsOwn => IsRecorded && !_glide.IsOn;

        /// <summary>The camera is the recorded one. In first person that is so while you looked through a scope, whose crosshair and zoom belong to it.</summary>
        private bool IsRecorded => Choice.IsOwn || Choice.Kind == ViewKind.FirstPerson && Choice.Watched == Watchables.Me && _hasScope;

        /// <summary>First person of another player who looks through their railgun's scope then. As in your own, the camera is where the game has it, and not at their eyes.</summary>
        private bool HasTheirScope => _scope != null && Choice.Kind == ViewKind.FirstPerson && Choice.Watched == _scopeOf;

        /// <summary>The camera belongs at the eyes of the one who is watched.</summary>
        private bool HasEyes => Choice.Kind == ViewKind.FirstPerson && _eyes != null && !IsRecorded && !HasTheirScope;

        /// <summary>The other player through whose scope the view is, or 0. Nothing of them shows in it. While the camera is on its way there, they are still seen from outside.</summary>
        internal int ScopeOf => HasTheirScope && !_glide.IsOn && _aims.TryGet(Choice.Watched, out _) ? Of : 0;

        /// <summary>The other players into whose scope the camera glides, or out of whose, or 0.</summary>
        internal int ScopeTo => HasTheirScope && _glide.IsOn ? Of : 0;
        internal int ScopeLeft => _glide.IsOn ? _scopeLeft : 0;

        /// <summary>The player through whose eyes the view is, or 0. While the camera is on its way there, they are still seen from outside.</summary>
        internal int EyesOf => HasEyes && !_glide.IsOn && (Choice.Watched == Watchables.Me || _aims.TryGet(Choice.Watched, out _)) ? Of : 0;

        /// <summary>Whose display goes with this view.</summary>
        /// <remarks>While it isn't known where somebody looked, the camera isn't there yet either, even after a cut.</remarks>
        internal WhoseScreen Screen(Viewer viewer, RebuiltScreens others, int time) =>
            new WhoseScreen(viewer, others, People.All[Choice.Watched], Choice.Watched == Watchables.Me, Choice.Kind, _glide.IsOn || _waits, time, HasTheirScope);

        /// <summary>The player whom the view is of, or 0.</summary>
        internal int Of => Choice.Kind == ViewKind.Free ? 0 : People.All[Choice.Watched].Id;

        /// <summary>The mouse can turn this view.</summary>
        internal bool IsTurned => Choice.Kind != ViewKind.Player && Choice.Kind != ViewKind.FirstPerson && !IsFacing;

        /// <summary>The free camera stays on the player who was watched last, wherever it flies.</summary>
        internal bool IsFacing { get; private set; }

        /// <summary>For the free camera. Let go of them, it goes on looking where it does.</summary>
        /// <returns>False when they are never on the hole. Then nothing has changed.</returns>
        internal bool ToggleFacing()
        {
            if (!IsFacing && !CanFace())
                return false;
            IsFacing = !IsFacing;
            _facesAtOnce = false;
            _fly.FaceAnew();
            return true;
        }

        /// <summary>The one who was watched last shows at some time in this hole.</summary>
        private bool CanFace() => People.All[Choice.Watched].Track is EntityTrack who && LastSeen.Of(who, _time, out _facedAt);

        /// <summary>Who isn't there is faced where they were last.</summary>
        private void Face(float realSeconds)
        {
            EntityTrack who = People.All[Choice.Watched].Track;
            if (!LastSeen.Of(who, _time, out int seen) || !_hole.PlaceOf(who, seen, out Vector3 place, out _))
                return;
            // They are put somewhere else, such as back on the course.
            if (who.Pose.IsBroken(_facedAt, seen))
                _fly.FaceAnew();
            _facedAt = seen;
            _fly.Face(place + Vector3.up * (Chest * Followed.SizeOf(who, seen)), realSeconds, _facesAtOnce);
            _facesAtOnce = false;
        }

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

        internal bool FirstPerson() => Change(Choice.FirstPerson);

        internal bool Ball() => Change(Choice.Ball);

        internal bool Watch(int player) => Change(() => Choice.Watch(player));

        internal bool Cycle(int direction) => Change(() => Choice.Cycle(direction));

        internal void LetGo() => Show(ViewKind.Free);

        /// <summary>
        /// The same view of somebody else from the next <see cref="Follow"/> on, at the time that is shown then. Who doesn't show on
        /// the hole at that time isn't watched, and whatever view is asked for until then counts instead.
        /// </summary>
        /// <param name="player">Their id. 0 changes nothing.</param>
        internal void WatchNext(int player) => _next = player;

        /// <summary>Apart from where it is called, as that is in every frame and this leaves something behind.</summary>
        private void WatchNow(int id, ViewKind kind)
        {
            int player = People.All.FindIndex(one => one.Id == id);
            if (player >= 0)
                Change(() => Choice.Watch(player, kind));
        }

        /// <returns>False when that can't be shown now. Then nothing has changed.</returns>
        private bool Change(Func<bool> choose)
        {
            _next = 0;
            ViewKind kind = Choice.Kind;
            int watched = Choice.Watched;
            if (!choose())
                return false;
            if (Choice.Kind == kind && Choice.Watched == watched)
                return true;
            IsFacing = false;
            if (Choice.Kind == ViewKind.Free)
            {
                FlyFromHere();
                return true;
            }
            // It begins as the camera is turned now. From then on it keeps the way it is turned to, also around another player.
            if (kind == ViewKind.Player || kind == ViewKind.FirstPerson || kind == ViewKind.Free)
                TurnAsShown();
            _zoom.Reset();
            _afresh = true;
            Glide();
            return true;
        }

        /// <summary>The cameras of third person and the ball look the same way as what is shown.</summary>
        private void TurnAsShown()
        {
            Rotation.Angles(_shown.R, out _yaw, out _pitch);
            // Eyes that look about level are those of a player whose own camera rests.
            if (_isAtEyes)
                _pitch = EyeLook.Behind(_pitch, _restingPitch);
        }

        private void Glide()
        {
            _glide.Begin(_shown, Cuts ? 0 : Settings.GlideSeconds.Value);
            Near.Leave();
        }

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
            _next = 0;
            IsFacing = false;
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
            if (IsFacing)
                return;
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

        /// <summary>Your own view is as you saw it, so it can't be zoomed, and nor can anybody's scope.</summary>
        internal void ZoomBy(float notches)
        {
            if (!IsRecorded && !HasTheirScope)
                _zoom.Scroll(notches * Settings.ZoomStep.Value, _shown.Fov, Widest);
        }

        /// <summary>The zoom key goes down.</summary>
        internal void TapZoom(double now)
        {
            if (!IsRecorded && !HasTheirScope)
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
            bool isCut = _kindBefore != null || Math.Abs((long)time - _time) > Jump;
            _time = time;
            if (_next > 0)
                WatchNow(_next, _kindBefore ?? Choice.Kind);
            _next = 0;
            _kindBefore = null;
            if (isCut)
            {
                _glide.Stop();
                _afresh = _facesAtOnce = true;
            }
            _hasScope = Recorded(out CameraPose recorded) && recorded.FirstPerson && !_viewer.Watches(time);
            if (Choice.Refresh())
                FlyFromHere();
            FindScope();
        }

        /// <summary>Whether the one who is watched, if that isn't you, looks through a scope then.</summary>
        private void FindScope()
        {
            _scope = null;
            _scopeOf = Choice.Watched;
            if (_scopes == null || Choice.Kind != ViewKind.FirstPerson || _scopeOf == Watchables.Me || !(People.All[_scopeOf].Track is EntityTrack who))
                return;
            // When it can't be told where they look, there is nothing to look at.
            if (_aims.TryGet(_scopeOf, out AimTrack aim) && aim == null)
                return;
            try
            {
                _scope = _scopes.At(who, _time);
            }
            catch (Exception e)
            {
                LoseScopes(e);
            }
        }

        /// <summary>First person of others goes on without them in this hole.</summary>
        private void LoseScopes(Exception e)
        {
            _scopes = null;
            _scope = null;
            Plugin.Log.LogError($"Failed: {GameAccess.OthersScope} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _report?.Off($"{GameAccess.OthersScope} ({MessageTally.Causes(e)})");
            Notices.SayOnce(NoScope, NoScope);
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
            DrawNear(EyesOf != 0);
            if (Choice.Kind == ViewKind.Free)
            {
                _fly.Move(flying, realSeconds, Settings.FreeCameraSoftness.Value);
                if (IsFacing)
                    Face(realSeconds);
            }
            // Without anything to follow it stays where it is.
            bool isFound = Find(speed, realSeconds, out CameraPose view);
            if (isFound)
                _shown = _glide.Toward(view);
            FindNear(isFound && _isAtEyes, view.P);
            if (!_glide.IsOn)
                _scopeLeft = ScopeOf;
            _at.SetPositionAndRotation(_shown.P, _shown.R);
            _camera.fieldOfView = _shown.Fov;
            if (!_toldProblem && _aims.Problem is Exception problem)
                TellOf(problem);
            _report?.Views.Pass(Choice.Kind, Choice.IsOwn, realSeconds);
        }

        /// <summary>For the check report, once all is as this frame shows it.</summary>
        internal void Check(float realSeconds)
        {
            // Somebody who never shows in the hole has no eyes to be at.
            if (EyesOf != 0 && _isAtEyes)
                _eyes.Check(_at, realSeconds);
            else if (ScopeOf != 0)
                _report?.Eyes.Scope(_scope, realSeconds);
        }

        /// <summary>How near the camera is to the eyes that it goes to and to those that it leaves. In the other views that counts for nothing.</summary>
        /// <param name="hasEyes">Those that it goes to were worked out for this frame, and are at <paramref name="eyes"/>.</param>
        private void FindNear(bool hasEyes, Vector3 eyes)
        {
            int at = EyesOf;
            // While it waits it is still where it was, though a cut has no way there.
            if (at != 0)
                Near.Arrive(at, hasEyes ? _eyes.Off : Vector3.zero);
            else if (!_glide.IsOn && !_waits || _eyes == null)
                Near.Forget();
            else
            {
                try
                {
                    bool leaves = _eyes.Find(Near.Left.Player, _time, out Vector3 left, out float size);
                    Near.Pass(_shown.P, hasEyes ? Of : 0, eyes, hasEyes ? _eyes.Size : 1, hasEyes ? _eyes.Off : Vector3.zero, leaves ? left : (Vector3?)null, size);
                }
                catch (Exception e)
                {
                    LoseEyes(e);
                    Near.Forget();
                }
            }
        }

        /// <summary>How near the camera draws is as it was in every view but this one.</summary>
        private void DrawNear(bool isAtEyes)
        {
            if (isAtEyes == (_nearBefore != null))
                return;
            // It can be gone with its scene.
            if (_camera == null)
                return;
            float near = _nearBefore ?? _camera.nearClipPlane;
            _nearBefore = isAtEyes ? near : (float?)null;
            _camera.nearClipPlane = isAtEyes ? Mathf.Min(near, NearEyes) : near;
            _report?.Eyes.NearPlane(near);
        }

        private bool Find(float speed, float realSeconds, out CameraPose view)
        {
            if (IsRecorded)
            {
                // Whatever comes after it is a cut, as it was in the match.
                _afresh = true;
                _isAtEyes = false;
                return Recorded(out view);
            }
            if (Choice.Kind == ViewKind.Free)
            {
                view = _fly.Pose(_zoom.Of(_ownFov = _usualFov));
                _isAtEyes = false;
                return true;
            }
            view = default;
            if (HasTheirScope && FindThroughScope(out view, out bool isKnown))
                return isKnown;
            if (HasEyes && FindEyes(out view, out bool isThere))
                return isThere;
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
            _isAtEyes = false;
            _ownFov = view.Fov;
            view.Fov = _zoom.Of(_ownFov);
            return true;
        }

        /// <summary>The view through the scope of another player.</summary>
        /// <param name="isKnown">False when the camera stays where it is for now.</param>
        /// <returns>False when there is none after all. Then it is through their eyes.</returns>
        private bool FindThroughScope(out CameraPose view, out bool isKnown)
        {
            view = default;
            isKnown = false;
            EntityTrack who = People.All[Choice.Watched].Track;
            try
            {
                if (!_aims.TryGet(Choice.Watched, out AimTrack aim) || !_hole.PlaceOf(who, _time, out Vector3 place, out _))
                {
                    _waits = true;
                    return true;
                }
                // That can have failed since the scope was looked for.
                if (aim == null)
                {
                    _scope = null;
                    return false;
                }
                view = _scopes.View(who, _scope, aim, place, _time);
                // Whatever comes after it is a cut, as it is after your own.
                _afresh = true;
                _isAtEyes = false;
                return isKnown = true;
            }
            catch (Exception e)
            {
                LoseScopes(e);
                return false;
            }
        }

        /// <summary>The view through the eyes of the one who is watched.</summary>
        /// <param name="isThere">False when the camera stays where it is for now.</param>
        /// <returns>False when that has failed. Then there is no first person any more, and the camera is behind them.</returns>
        private bool FindEyes(out CameraPose view, out bool isThere)
        {
            view = default;
            isThere = false;
            try
            {
                if (!Followed.Find(_hole, People.All[Choice.Watched], false, _time, out Followed now))
                    return true;
                AimTrack aim = null;
                if (Choice.Watched != Watchables.Me)
                {
                    if (!_aims.TryGet(Choice.Watched, out aim))
                    {
                        _waits = true;
                        return true;
                    }
                    if (aim == null)
                        Notices.SayOnce(NoAim, NoAim);
                }
                view = _eyes.Move(Choice.Watched, now.Seen, aim, _afresh || Followed.IsCut(_followed, now));
                view.Fov = _zoom.Of(_ownFov = _usualFov);
                _followed = now;
                _afresh = false;
                return _isAtEyes = isThere = true;
            }
            catch (Exception e)
            {
                LoseEyes(e);
                return false;
            }
        }

        /// <summary>There is no first person any more in this hole.</summary>
        private void LoseEyes(Exception e)
        {
            Plugin.Log.LogError($"Failed: first person ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _report?.Off($"first person ({MessageTally.Causes(e)})");
            Notices.SayOnce(NoEyes, NoEyes);
            TurnAsShown();
            _eyes = null;
            _isAtEyes = false;
            _afresh = true;
            DrawNear(false);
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
            DrawNear(false);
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
        /// <summary>The free camera stayed on them.</summary>
        internal bool IsFacing;
    }
}
