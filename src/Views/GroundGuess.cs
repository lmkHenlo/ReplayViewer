using System;
using System.Collections.Generic;
using Brimstone.BallDistanceJobs;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Has the game's own calculation say what lies ahead of a swing, as PlayerGolfer.UpdateHoleDistanceEstimationForOwnBall does
    /// for the player at the computer. What it writes to is ours, and the ground is that of the hole's scene.
    /// </summary>
    internal sealed class GroundGuess : IGroundGuess
    {
        /// <summary>As many powers as the game tries, from none to full.</summary>
        private const int Powers = 301;
        /// <summary>Not more often than players are saved, in seconds of real time.</summary>
        private const float Pause = 1 / 30f;
        /// <summary>After so many seconds it is waited for after all.</summary>
        private const float Longest = .25f;
        /// <summary>Lava rises and ice breaks without anybody turning, so it is looked at again after so long.</summary>
        private const int Ages = Ticks.PerSecond / 4;
        /// <summary>A piece of ice is the recorded thing that is so near, in metres.</summary>
        private const float Same = 1;

        private readonly HoleTimeline _hole;
        private readonly Vector3 _cup;
        private readonly float _strength, _lavaTop;
        /// <summary>The sea around the hole, which can be lava that rises: what it is, how high it is in the scene, and the recorded thing that moves it, if one does.</summary>
        private readonly OutOfBoundsHazard _sea;
        private readonly float _seaHeight;
        private readonly EntityTrack _seaThing;
        private readonly SwingHittableSettings _swings;
        private readonly Rigidbody _body;
        private readonly float _radius, _spin;
        /// <summary>The ice that can break, and the recorded thing that each piece is. Null for one that isn't known.</summary>
        private readonly BoundsManager.LevelHazardInstance[] _ice;
        private readonly EntityTrack[] _iceThings;
        private readonly bool[] _isBroken;
        /// <summary>Some of it is, so what isn't had broken before the recording began.</summary>
        private readonly bool _isIceKnown;

        private NativeArray<float> _speeds;
        private NativeArray<PlayerGolfer.SwingDistanceEstimation> _distances;
        private NativeReference<float> _reaches;
        private NativeList<PlayerGolfer.TerrainLayerNormalizedSwingPower> _found;
        private NativeList<BoundsManager.LevelHazardInstance> _whole;
        private NativeArray<float> _angles;
        private NativeArray<int> _windings;

        private JobHandle _job;
        /// <summary>It is being worked out, it was, and somebody still aims who it was begun for.</summary>
        private bool _works, _isKnown, _isWanted;
        private SwingPlace _asked;
        private int _askedFor;
        private float _askedAt;
        private readonly Ground _ground = new Ground();

        /// <summary>With the game's own numbers.</summary>
        internal static GroundAhead Ahead(HoleTimeline hole, Vector3 cup, GroundReport report)
        {
            GolfSettings golf = GameManager.GolfSettings;
            ItemSettings items = GameManager.ItemSettings;
            var guess = new GroundGuess(hole, cup, golf.BallPrefab);
            var reach = new SwingReach
            {
                Center = golf.SwingHitBoxLocalCenter, Size = golf.SwingHitBoxSize, GiantCenter = items.JumboBurgerSwingHitBoxLocalCenter, GiantSize = items.JumboBurgerSwingHitBoxSize,
                BallRadius = guess._radius,
            };
            return new GroundAhead(hole, cup, reach, guess, report);
        }

        private GroundGuess(HoleTimeline hole, Vector3 cup, GameObject ball)
        {
            _hole = hole;
            _cup = cup;
            _strength = 1;
            foreach ((string name, float value) in hole.Info.Rules)
                if (name == nameof(MatchSetupRules.Rule.SwingPower))
                    _strength = value;
            _swings = ball.GetComponentInChildren<Hittable>(true).SwingSettings;
            _body = ball.GetComponentInChildren<Rigidbody>(true);
            _radius = ball.GetComponentInChildren<SphereCollider>(true).radius;
            // The game sets this on each ball when it starts.
            _spin = Mathf.Max(_body.maxAngularVelocity, _swings.SwingHitSpinSpeed, _swings.RocketDriverSwingHitSpinSpeed, _swings.JumboBurgerGiantSwingHitSpinSpeed, _swings.ProjectilePostHitSpinSpeed);

            // Both are objects of a match, which are off in the scene. So the game's own lists don't have them.
            _lavaTop = float.MinValue;
            foreach (LevelHazardHeightController lava in Object.FindObjectsByType<LevelHazardHeightController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _lavaTop = Mathf.Max(_lavaTop, lava.TargetHeight, lava.transform.position.y);
            Dictionary<GameObject, EntityTrack> things = ThingsOf(hole);
            MainOutOfBoundsHazard[] seas = Object.FindObjectsByType<MainOutOfBoundsHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            // As the game has it without one.
            _sea = seas.Length == 0 ? OutOfBoundsHazard.Water : ScreenCanvas.Part<OutOfBoundsHazard>(seas[0], "type");
            if (seas.Length > 0)
            {
                _seaHeight = seas[0].transform.position.y;
                if (ThingOf(things, seas[0].transform, out Transform moved) is EntityTrack sea)
                {
                    _seaThing = sea;
                    _seaHeight -= moved.position.y;
                }
            }
            LevelHazard[] ice = Object.FindObjectsByType<LevelHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _ice = new BoundsManager.LevelHazardInstance[ice.Length];
            _iceThings = new EntityTrack[ice.Length];
            _isBroken = new bool[ice.Length];
            for (int i = 0; i < ice.Length; i++)
            {
                _ice[i] = new BoundsManager.LevelHazardInstance(ice[i]);
                _iceThings[i] = ThingOf(things, ice[i].transform, out _) ?? ThingAt(hole, ice[i].transform.position);
                _isIceKnown |= _iceThings[i] != null;
            }
        }

        /// <summary>The level's own objects, each with the recorded thing that it is.</summary>
        private static Dictionary<GameObject, EntityTrack> ThingsOf(HoleTimeline hole)
        {
            var recorded = new List<EntityTrack>();
            var byKey = new Dictionary<string, EntityTrack>(FileText.Keys);
            foreach (EntityTrack thing in hole.Entities)
                if (thing.Kind == EntityKind.Level && thing.HasPlace && byKey.TryAdd(thing.Key, thing))
                    recorded.Add(thing);
            var things = new Dictionary<GameObject, EntityTrack>();
            foreach (KeyValuePair<string, GameObject> one in LevelMatch.Find(recorded, new ThingCounts()))
                things[one.Value] = byKey[one.Key];
            return things;
        }

        /// <summary>The recorded thing that a part is or belongs to. Null for none.</summary>
        private static EntityTrack ThingOf(Dictionary<GameObject, EntityTrack> things, Transform part, out Transform whole)
        {
            for (whole = part; whole != null; whole = whole.parent)
                if (things.TryGetValue(whole.gameObject, out EntityTrack thing))
                    return thing;
            return null;
        }

        private float SeaAt(int time) => _seaThing != null && _hole.PlaceOf(_seaThing, time, out Vector3 at, out _) ? at.y + _seaHeight : _seaHeight;

        private static EntityTrack ThingAt(HoleTimeline hole, Vector3 place)
        {
            EntityTrack nearest = null;
            float best = Same * Same;
            foreach (EntityTrack thing in hole.Entities)
            {
                if (thing.Kind != EntityKind.Spawned && thing.Kind != EntityKind.Level || !thing.FromStart || !thing.HasPlace || !hole.PlaceOf(thing, 0, out Vector3 at, out _))
                    continue;
                float away = (at - place).sqrMagnitude;
                if (away >= best)
                    continue;
                best = away;
                nearest = thing;
            }
            return nearest;
        }

        public Ground At(in SwingPlace swing, int time)
        {
            // It goes on beside the game, and a frame doesn't wait for it.
            if (_works && (_job.IsCompleted || Time.realtimeSinceStartup - _askedAt > Longest))
                Finish();
            if (_isKnown && _asked.Player != swing.Player)
                _isKnown = false;
            bool isOld = !_isKnown || _asked.IsOther(swing) || Math.Abs((long)time - _askedFor) >= Ages;
            if (!_works && isOld && (!_isKnown || Time.realtimeSinceStartup - _askedAt >= Pause))
                Begin(swing, time);
            return _isKnown ? _ground : null;
        }

        public void Rest() => _isKnown = _isWanted = false;

        public void LetGo()
        {
            if (_works)
                _job.Complete();
            _works = _isKnown = false;
            if (_speeds.IsCreated)
                _speeds.Dispose();
            if (_distances.IsCreated)
                _distances.Dispose();
            if (_reaches.IsCreated)
                _reaches.Dispose();
            if (_found.IsCreated)
                _found.Dispose();
            if (_whole.IsCreated)
                _whole.Dispose();
            if (_angles.IsCreated)
                _angles.Dispose();
            if (_windings.IsCreated)
                _windings.Dispose();
        }

        /// <summary>What is written to, made for the first swing of a hole.</summary>
        private void Prepare()
        {
            if (_speeds.IsCreated)
                return;
            // The calculation would take the game down with it.
            if (!TerrainManager.SpatiallyHashedJobsTerrains.IsCreated || !TerrainManager.GlobalTerrainLayerIndicesPerLevelTerrainLayer.IsCreated || !TerrainManager.AllTerrainLayerWeights.IsCreated
                || !TerrainManager.AllTerrainHeights.IsCreated || !BoundsManager.SecondaryOutOfBoundsHazardInstances.IsCreated || !BoundsManager.LevelBoundsWorldCurves.IsCreated
                || !BoundsManager.LevelBoundsCurveStartIndices.IsCreated || !GameManager.HazardSettings.globalTerrainLayerIndicesPerLevelHazard.IsCreated
                || !TerrainSettings.JobsBallTerrainCollisionMaterialPerTerrainLayer.IsCreated)
                throw new InvalidOperationException("the hole doesn't say what its ground is");
            _speeds = new NativeArray<float>(Powers, Allocator.Persistent);
            for (int i = 0; i < Powers; i++)
                _speeds[i] = i / (float)(Powers - 1);
            _distances = new NativeArray<PlayerGolfer.SwingDistanceEstimation>(Powers, Allocator.Persistent);
            _reaches = new NativeReference<float>(Allocator.Persistent);
            _found = new NativeList<PlayerGolfer.TerrainLayerNormalizedSwingPower>(Powers, Allocator.Persistent);
            _whole = new NativeList<BoundsManager.LevelHazardInstance>(Mathf.Max(_ice.Length, 1), Allocator.Persistent);
            _angles = new NativeArray<float>(BoundsManager.LevelBoundsWorldCurves.Length * Powers, Allocator.Persistent);
            _windings = new NativeArray<int>(BoundsManager.LevelBoundsCurveStartIndices.Length * Powers, Allocator.Persistent);
            LookAtIce(0, true);
        }

        /// <summary>Broken ice is no ground any more.</summary>
        private void LookAtIce(int time, bool isFirst)
        {
            bool isOther = isFirst;
            for (int i = 0; i < _ice.Length; i++)
            {
                bool isBroken = _iceThings[i] == null ? _isIceKnown : !_iceThings[i].Here(time);
                isOther |= isBroken != _isBroken[i];
                _isBroken[i] = isBroken;
            }
            if (!isOther)
                return;
            _whole.Clear();
            for (int i = 0; i < _ice.Length; i++)
                if (!_isBroken[i])
                    _whole.Add(_ice[i]);
        }

        private void Begin(in SwingPlace swing, int time)
        {
            Prepare();
            LookAtIce(time, false);
            float yaw = swing.Yaw * Mathf.Deg2Rad;
            Vector3 way = _cup - swing.Ball;
            bool isAhead = Mathf.Abs(Mathf.DeltaAngle(swing.Yaw, GroundAhead.YawOf(way))) <= GameManager.UiSettings.SwingPowerBarFlagPreviewMaxYaw;
            float cupAway = isAhead ? Mathf.Sqrt(way.x * way.x + way.z * way.z) : -1;
            bool isPutt = swing.Degrees <= 0;
            SpeedsOf(swing.Kind, isPutt, out float least, out float most);
            var ball = new float2(swing.Ball.x, swing.Ball.z);
            _asked = swing;
            _askedFor = time;
            _askedAt = Time.realtimeSinceStartup;
            // From the first job on, so that whatever fails waits for those that run before their arrays go.
            _job = default;
            _works = _isWanted = true;
            _job = isPutt ? Roll(swing, time, ball, new float2(Mathf.Sin(yaw), Mathf.Cos(yaw)), least, most) : Fly(swing, time, ball, yaw, least, most);
            Judge(isPutt, cupAway);
            JobHandle.ScheduleBatchedJobs();
        }

        private void SpeedsOf(SwingKind kind, bool isPutt, out float least, out float most)
        {
            switch (kind)
            {
                case SwingKind.RocketDriver:
                    least = isPutt ? _swings.MinPowerRocketDriverPuttHitSpeed : _swings.MinPowerRocketDriverSwingHitSpeed;
                    most = isPutt ? _swings.MaxPowerRocketDriverPuttHitSpeed : _swings.MaxPowerRocketDriverSwingHitSpeed;
                    break;
                case SwingKind.Giant:
                    least = isPutt ? _swings.MinPowerJumboBurgerGiantPuttHitSpeed : _swings.MinPowerJumboBurgerGiantSwingHitSpeed;
                    most = isPutt ? _swings.MaxPowerJumboBurgerGiantPuttHitSpeed : _swings.MaxPowerJumboBurgerGiantSwingHitSpeed;
                    break;
                default:
                    least = 0;
                    most = isPutt ? _swings.MaxPowerPuttHitSpeed : _swings.MaxPowerSwingHitSpeed;
                    break;
            }
            least *= _strength;
            most *= _strength;
        }

        private JobHandle Fly(in SwingPlace swing, int time, float2 ball, float yaw, float least, float most)
        {
            GolfBallSettings drag = GameManager.GolfBallSettings;
            return new CalculateFirstGroundHitDistancesJob
            {
                normalizedInitialSpeeds = _speeds,
                spatiallyHashedTerrains = TerrainManager.SpatiallyHashedJobsTerrains,
                globalTerrainLayerIndicesPerLevelTerrainLayer = TerrainManager.GlobalTerrainLayerIndicesPerLevelTerrainLayer,
                allTerrainLayerWeights = TerrainManager.AllTerrainLayerWeights,
                allTerrainHeights = TerrainManager.AllTerrainHeights,
                allTerrainOverrides = TerrainManager.AllTerrainOverrides,
                allTerrainHeightOverrides = TerrainManager.AllTerrainHeightOverrides,
                secondaryOutOfBoundsHazards = BoundsManager.SecondaryOutOfBoundsHazardInstances,
                levelHazards = _whole,
                estimatedDistances = _distances,
                mainOutOfBoundsHazardMaxHeight = _lavaTop,
                mainOutOfBoundsHazardHeight = SeaAt(time),
                mainOutOfBoundsHazardType = _sea,
                terrainSize = TerrainManager.TerrainSize,
                initialWorldPosition2d = ball,
                yawRad = yaw,
                baseInitialSpeed = least,
                fullInitialSpeed = most,
                verticalGravity = Physics.gravity.y,
                pitchRad = swing.Degrees * Mathf.Deg2Rad,
                airDragCoefficient = swing.Kind == SwingKind.RocketDriver ? drag.RocketDriverSwingLinearAirDragFactor
                    : swing.Kind == SwingKind.Giant ? drag.JumboBurgerGiantSwingLinearAirDragFactor : drag.LinearAirDragFactor,
                deltaTime = Time.fixedDeltaTime,
            }.Schedule(Powers, 1);
        }

        private JobHandle Roll(in SwingPlace swing, int time, float2 ball, float2 ahead, float least, float most)
        {
            GolfBallSettings stops = GameManager.GolfBallSettings;
            float spin = swing.Kind == SwingKind.RocketDriver ? _swings.RocketDriverSwingHitSpinSpeed : swing.Kind == SwingKind.Giant ? _swings.JumboBurgerGiantSwingHitSpinSpeed : _swings.SwingHitSpinSpeed;
            return new CalculateGroundRollStopDistancesJob
            {
                normalizedInitialSpeeds = _speeds,
                globalTerrainLayerIndicesPerLevelTerrainLayer = TerrainManager.GlobalTerrainLayerIndicesPerLevelTerrainLayer,
                globalTerrainLayerIndicesPerLevelHazard = GameManager.HazardSettings.globalTerrainLayerIndicesPerLevelHazard,
                ballTerrainPhysicsSettingsPerTerrainLayer = TerrainSettings.JobsBallTerrainCollisionMaterialPerTerrainLayer,
                spatiallyHashedTerrains = TerrainManager.SpatiallyHashedJobsTerrains,
                allTerrainLayerWeights = TerrainManager.AllTerrainLayerWeights,
                allTerrainHeights = TerrainManager.AllTerrainHeights,
                allTerrainOverrides = TerrainManager.AllTerrainOverrides,
                allTerrainHeightOverrides = TerrainManager.AllTerrainHeightOverrides,
                secondaryOutOfBoundsHazards = BoundsManager.SecondaryOutOfBoundsHazardInstances,
                levelHazards = _whole,
                estimatedDistances = _distances,
                mainOutOfBoundsHazardMaxHeight = _lavaTop,
                mainOutOfBoundsHazardHeight = SeaAt(time),
                mainOutOfBoundsHazardType = _sea,
                baseInitialSpeed = least,
                fullInitialSpeed = most,
                horizontalDirection = ahead,
                movementDirectionRightInitialAngularSpeed = -spin,
                initialWorldPosition2d = ball,
                terrainSize = TerrainManager.TerrainSize,
                absoluteVerticalGravity = -Physics.gravity.y,
                ballMass = _body.mass,
                ballRadius = _radius,
                ballMaxAngularSpeed = _spin,
                ballFullStopMinDampingSpeed = stops.FullStopMinDampingSpeed,
                ballFullStopMaxDampingSpeed = stops.FullStopMaxDampingSpeed,
                ballFullStopLinearDamping = stops.FullStopLinearDamping,
                deltaTime = Time.fixedDeltaTime,
            }.Schedule(Powers, 1);
        }

        /// <summary>Which of the places are outside of the course, and what stretches of the meter they make.</summary>
        private void Judge(bool isPutt, float cupAway)
        {
            int curves = BoundsManager.LevelBoundsWorldCurves.Length, rings = BoundsManager.LevelBoundsCurveStartIndices.Length;
            _job = new GetBezierWindingAnglesSwingDistanceEstimationJob
            {
                curves = BoundsManager.LevelBoundsWorldCurves, estimatedDistances = _distances, windingAnglesRad = _angles,
            }.Schedule(curves * Powers, 1, _job);
            _job = new GetWindingNumbersFromAnglesSwingDistanceEstimationJob
            {
                windingAnglesRad = _angles, splineCurveStartIndices = BoundsManager.LevelBoundsCurveStartIndices, windingNumbers = _windings, splineCount = rings, curveCount = curves,
            }.Schedule(rings * Powers, 1, _job);
            _job = new ProcessLevelBoundsUpdateSwingDistanceEstimationResultsJob
            {
                levelBoundsWindingNumbers = _windings, estimatedDistances = _distances, levelBoundsSplineCount = rings,
            }.Schedule(Powers, 1, _job);
            _job = new ProcessDistanceEstimationsJob
            {
                normalizedInitialSpeeds = _speeds, estimatedDistances = _distances, requiredNormalizedSpeed = _reaches, terrainLayerNormalizedSwingPowers = _found, isPutt = isPutt, desiredDistance = cupAway,
            }.Schedule(_job);
        }

        private void Finish()
        {
            _job.Complete();
            _works = false;
            _isKnown = _isWanted;
            _ground.Time = _askedFor;
            _ground.FlagPower = _reaches.Value;
            _ground.Marks.Clear();
            for (int i = 0; i < _found.Length && !_found[i].IsInvalid(); i++)
            {
                PlayerGolfer.TerrainLayerNormalizedSwingPower one = _found[i];
                if (one.layer >= 0 || one.levelHazard >= 0 || one.outOfBoundsHazard >= 0)
                    _ground.Marks.Add(new GroundMark
                    {
                        Layer = (int)one.layer, Hazard = (int)one.levelHazard, OutOfBounds = (int)one.outOfBoundsHazard, IsOutside = one.isOutOfLevelBounds, IsMaybeHazard = one.isPotentialHazard,
                        Start = one.startNormalizedPower, End = one.endNormalizedPower,
                    });
            }
        }
    }
}
