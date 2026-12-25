using System;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The game's own camera around a player, with the game's own settings: how far away it is, how softly it follows, how it
    /// goes aside for aiming, and how walls and the ground keep it out. In a match GameplayCameraManager tells it what this
    /// tells it.
    /// </summary>
    internal sealed class GameOrbit : Orbit
    {
        /// <summary>How long after going aside for aiming the camera still follows as quickly up and down as around, in seconds.</summary>
        private const float FollowsQuickly = .3f;

        private readonly OrbitCameraModule _module;
        /// <summary>What the game's camera follows. Nothing of the doubles, as those can be switched off.</summary>
        private readonly Transform _subject;
        private readonly CapsuleColliderSettings _player;
        private readonly Bounds _cart, _ball;
        private readonly OffsetMove _aside = new OffsetMove();
        private Stance _stance;
        private float _quickFor;

        /// <summary>Throws when something is missing.</summary>
        internal GameOrbit()
        {
            if (!CameraModuleController.TryGetOrbitModule(out _module) || _module == null)
                throw new InvalidOperationException("The hole's camera has no such part.");
            NetworkManager network = NetworkManager.singleton;
            _player = new CapsuleColliderSettings(GameAccess.OrbitFields.Body(network.playerPrefab.GetComponent<PlayerMovement>()));
            _cart = BoundsOf(network, prefab => prefab.TryGetComponent(out GolfCartInfo _), cart => cart.transform.GetLocalCompoundBounds());
            // As the game's GolfBall has it.
            _ball = BoundsOf(network, prefab => prefab.TryGetComponent(out GolfBall _), ball =>
            {
                var shape = ball.GetComponent<SphereCollider>();
                return new Bounds(shape.center, shape.radius * Vector3.one);
            });
            _subject = new GameObject("Replay camera subject").transform;
            _module.SetSubject(_subject);
            _module.SetRoll(0);
        }

        /// <summary>How far down the hole's camera looks when nobody has turned it, in degrees.</summary>
        internal static float ReadRestingPitch()
        {
            CameraModuleController.TryGetOrbitModule(out OrbitCameraModule module);
            return GameAccess.OrbitFields.InitialPitch(module);
        }

        private static Bounds BoundsOf(NetworkManager network, Predicate<GameObject> isIt, Func<GameObject, Bounds> measure)
        {
            GameObject found = network.spawnPrefabs.Find(prefab => prefab != null && isIt(prefab));
            // The game's camera takes a usual size for something without one.
            return found == null ? default : measure(found);
        }

        internal override CameraPose Move(in Followed followed, float yaw, float pitch, bool aims, bool cut, int rounds, float realSeconds)
        {
            // A ball rolls over and over. The game's camera goes by where its subject faces, and would never come to rest.
            _subject.SetPositionAndRotation(followed.P, followed.Kind == FollowedKind.Ball ? Rotation.FromAngles(yaw, 0) : followed.R);
            _module.SetSubjectLocalBounds(BoundsOf(followed));
            _module.SetYaw(yaw);
            _module.SetPitch(pitch);
            MoveAside(followed, aims ? followed.Aims : Stance.None, cut, realSeconds);
            // It works out some of it from where the camera itself looks.
            _module.transform.rotation = Rotation.FromAngles(yaw, pitch);
            if (cut)
                _module.ForceUpdateModule();
            else
                for (int i = 0; i < rounds; i++)
                    _module.UpdateModule();
            return new CameraPose { P = _module.position, R = _module.rotation, Fov = _module.FieldOfView };
        }

        private Bounds BoundsOf(in Followed followed)
        {
            switch (followed.Kind)
            {
                case FollowedKind.Cart:
                    return _cart;
                case FollowedKind.Ball:
                    return _ball;
                default:
                    return _player.Scale(followed.Size).ToLocalBounds();
            }
        }

        /// <summary>As GameplayCameraManager does it for your own player.</summary>
        private void MoveAside(in Followed followed, Stance stance, bool cut, float realSeconds)
        {
            CameraGameplaySettings settings = GameManager.CameraGameplaySettings;
            float grown = Mathf.InverseLerp(1, GameManager.ItemSettings.JumboBurgerGiantFormScale, followed.Size);
            if (stance != _stance)
            {
                _stance = stance;
                _aside.Begin(OffsetFor(stance, settings, grown > .5f), SecondsFor(stance, settings), stance == Stance.None);
                _quickFor = FollowsQuickly;
            }
            if (cut)
            {
                _aside.Step(float.PositiveInfinity);
                _quickFor = 0;
            }
            _aside.Step(realSeconds);
            if (!_aside.IsOn)
                _quickFor -= realSeconds;
            Offset now = _aside.Now;
            _module.SetCameraSpaceTrackingOffset(now.Way);
            _module.SetUseHorizontalTrackingSpeedForVertical(_quickFor > 0);
            float drawn = stance == Stance.Swing ? followed.Charge * settings.MaxSwingChargeDistanceAddition : 0;
            _module.SetDistanceAddition(now.Distance + drawn + grown * GameManager.ItemSettings.JumboBurgerCameraDistanceAddition);
        }

        private static Offset OffsetFor(Stance stance, CameraGameplaySettings settings, bool giant)
        {
            switch (stance)
            {
                case Stance.Swing:
                    Vector3 club = giant ? GameManager.ItemSettings.JumboBurgerSwingHitBoxLocalCenter : GameManager.GolfSettings.SwingHitBoxLocalCenter;
                    return new Offset { Way = new Vector3(club.x, settings.SwingAimVerticalTrackingOffset, 0), Distance = settings.SwingAimDistanceAddition };
                case Stance.FreezeBomb:
                    return new Offset { Way = new Vector3(settings.FreezeBombAimHorizontalTrackingOffset, settings.FreezeBombAimVerticalTrackingOffset, 0), Distance = settings.FreezeBombAimDistanceAddition };
                case Stance.Thunderstorm:
                    return new Offset { Way = new Vector3(0, settings.ThunderstormAimVerticalTrackingOffset, 0), Distance = settings.ThunderstormAimDistanceAddition };
                case Stance.Wall:
                    return new Offset { Way = new Vector3(0, settings.WallAimVerticalTrackingOffset, 0), Distance = settings.WallAimDistanceAddition };
                default:
                    return default;
            }
        }

        private static float SecondsFor(Stance stance, CameraGameplaySettings settings)
        {
            switch (stance)
            {
                case Stance.Swing:
                    return settings.IntoSwingAimTransitionDuration;
                case Stance.FreezeBomb:
                    return settings.IntoFreezeBombAimTransitionDuration;
                case Stance.Thunderstorm:
                    return settings.IntoThunderstormAimTransitionDuration;
                case Stance.Wall:
                    return settings.IntoWallAimTransitionDuration;
                default:
                    return settings.OutOfSwingAimTransitionDuration;
            }
        }

        internal override void LetGo()
        {
            if (_module != null)
                _module.SetSubject(null);
            if (_subject != null)
                Object.Destroy(_subject.gameObject);
        }
    }
}
