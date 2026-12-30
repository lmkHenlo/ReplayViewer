using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>The crosshair of the item that is aimed, and a railgun's scope, without their sounds.</summary>
    internal sealed class Crosshairs : CopiedPart
    {
        /// <summary>How long the game's animations for a full charge and for a fireball that charges are, in seconds.</summary>
        private const float ReactionLength = 1 / 6f;

        /// <summary>A part that turns, faster when more is charged.</summary>
        private struct Ring
        {
            internal Transform Part;
            /// <summary>Its angle to begin with, and how far it goes in a second. In degrees.</summary>
            internal Vector3 From, Speed;
        }

        private sealed class Crosshair
        {
            internal GameObject Object;
            internal TeamColorImageHandler Colours;
            /// <summary>Known once it was shown.</summary>
            internal PlayedMotion Motion;

            // The railgun's own.
            internal RailgunReticleFillBar[] Bars = Array.Empty<RailgunReticleFillBar>();
            internal Ring[] Rings = Array.Empty<Ring>();
            internal Vector2 RingSpeeds, OuterSizes;
            internal Transform Dial, Outer;
            internal Animator OuterAnimator;

            // The fireball's own.
            internal Transform Pivot;
            internal Vector2 PivotSpeeds;
            internal float RampSeconds;
            internal Animator[] Curves = Array.Empty<Animator>();
        }

        private readonly HoleTimeline _hole;
        /// <summary>By the game's numbers.</summary>
        private readonly Crosshair[] _all = new Crosshair[CrosshairState.Last + 1];
        private Crosshair _now;
        private int _team = -1;

        internal Crosshairs(ScreenKit kit)
        {
            _hole = kit.Hole;
            ReticleManager original = ScreenCanvas.Find<ReticleManager>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            Add(copy, ReticleType.Disallowed, "disallowedReticle");
            Add(copy, ReticleType.DuelingPistol, "duelingPistolReticle");
            Add(copy, ReticleType.ElephantGun, "elephantGunReticle");
            Add(copy, ReticleType.RocketLauncher, "rocketLauncherReticle");
            Add(copy, ReticleType.FreezeBomb, "freezeBombReticle");
            Add(copy, ReticleType.FlashCamera, "flashCameraReticle");
            Add(copy, ReticleType.Thunderstorm, "thunderstormReticle");
            Add(copy, ReticleType.RailgunNonZoom, "railgunNonZoomReticle");
            Add(copy, ReticleType.RailgunZoom, "railgunZoomReticle");
            Add(copy, ReticleType.Fireball, "fireballReticle");
            Add(copy, ReticleType.Switcheroo, "switcherooReticle");
            Add(copy, ReticleType.Wall, "wallReticle");
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
        }

        /// <summary>To be called while the copy still has its scripts, which say what turns and fills in it.</summary>
        private void Add(ReticleManager copy, ReticleType type, string field)
        {
            var found = ScreenCanvas.Part<Object>(copy, field);
            GameObject shown = found is Component script ? script.gameObject : (GameObject)found;
            shown.SetActive(false);
            var made = new Crosshair { Object = shown, Colours = shown.GetComponentInChildren<TeamColorImageHandler>(true) };
            if (found is RailgunReticle railgun)
            {
                made.Bars = ScreenCanvas.Part<RailgunReticleFillBar[]>(railgun, "fillBars");
                made.RingSpeeds = ScreenCanvas.Part<Vector2>(railgun, "ringRotatorMultiplierRange");
                made.Dial = ScreenCanvas.Part<RectTransform>(railgun, "dialPivot");
                made.Outer = ScreenCanvas.Part<Transform>(railgun, "outerReticle");
                made.OuterSizes = ScreenCanvas.Part<Vector2>(railgun, "outerReticleScaleRange");
                made.OuterAnimator = ScreenCanvas.Part<Animator>(railgun, "outerReticleAnimator");
            }
            if (found is FireballReticle fireball)
            {
                made.Pivot = ScreenCanvas.Part<RectTransform>(fireball, "rotationPivot");
                made.PivotSpeeds = ScreenCanvas.Part<Vector2>(fireball, "rotationSpeedRange");
                made.RampSeconds = 1 / Mathf.Max(ScreenCanvas.Part<ValueRamp>(fireball, "valueRamp").rampSpeed, .01f);
                made.Curves = ScreenCanvas.Part<Animator[]>(fireball, "curveAnimators");
            }
            var rings = new List<Ring>();
            foreach (Rotator ring in shown.GetComponentsInChildren<Rotator>(true))
            {
                var speed = ScreenCanvas.Part<Vector3>(ring, "rotationSpeed");
                // One that stands still is turned by an animation.
                if (speed != Vector3.zero)
                    rings.Add(new Ring { Part = ring.transform, From = ring.transform.localEulerAngles, Speed = speed });
            }
            made.Rings = rings.ToArray();
            _all[(int)type] = made;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            ScreenTrack screen = whose.Crosshair;
            CrosshairState now = screen == null ? default : CrosshairState.At(screen, whose.IsExact && IsThroughScope(time), time);
            // It is told apart by the view alone: what is saved of others has no scope.
            if (whose.HasScope && now.Type == CrosshairState.Railgun)
                now.Type = CrosshairState.Scope;
            Crosshair wanted = _all[now.Type];
            if (wanted != _now)
            {
                _now?.Object.SetActive(false);
                wanted?.Object.SetActive(true);
                _now = wanted;
            }
            if (wanted == null)
                return;
            Colour(whose.Team);
            wanted.Motion ??= new PlayedMotion(wanted.Object);
            wanted.Motion.Show(now.Since);
            if (wanted.OuterAnimator != null && now.SinceFull < ReactionLength)
                PlayedMotion.Show(wanted.OuterAnimator, "Pulse", now.SinceFull, ReactionLength);
            if (wanted.Curves.Length > 0 && screen.At(time, ScreenSlots.FireballCharging) > 0)
                foreach (Animator curve in wanted.Curves)
                    PlayedMotion.Show(curve, "Charging", Eased.Since(screen.Slot(ScreenSlots.FireballCharging), time), ReactionLength);
            wanted.Motion.Apply();
            Turn(wanted, now, screen, whose.Player, time);
        }

        private bool IsThroughScope(int time)
        {
            if (_hole.Camera.Count == 0)
                return false;
            _hole.Camera.At(time, out CameraPose view);
            return view.FirstPerson;
        }

        /// <summary>After the animations, which move some of the same parts.</summary>
        private void Turn(Crosshair shown, in CrosshairState now, ScreenTrack screen, EntityTrack player, int time)
        {
            foreach (RailgunReticleFillBar bar in shown.Bars)
                bar.SetProgress(now.Charge);
            float seconds = Eased.Seconds(time - now.From);
            float turned = shown.Bars.Length == 0 ? seconds
                : shown.RingSpeeds.x * seconds + (shown.RingSpeeds.y - shown.RingSpeeds.x) * Eased.AreaOfSquares(screen.Slot(ScreenSlots.RailgunCharge), now.From, time);
            foreach (Ring ring in shown.Rings)
                ring.Part.localRotation = Quaternion.Euler(ring.From + ring.Speed * turned);
            if (shown.Outer != null)
                shown.Outer.localScale = Vector3.one * Mathf.Lerp(shown.OuterSizes.x, shown.OuterSizes.y, now.Charge * now.Charge);
            if (shown.Dial != null && player != null && _hole.PlaceOf(player, time, out _, out Quaternion turn))
            {
                Vector3 ahead = turn * Vector3.forward;
                shown.Dial.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
            }
            if (shown.Pivot != null)
                shown.Pivot.localRotation = Quaternion.Euler(0, 0, shown.PivotSpeeds.x * seconds
                    + (shown.PivotSpeeds.y - shown.PivotSpeeds.x) * Eased.AreaOfRamp(screen.Slot(ScreenSlots.FireballCharging), now.From, time, shown.RampSeconds));
        }

        private void Colour(int team)
        {
            if (team == _team)
                return;
            _team = team;
            foreach (Crosshair one in _all)
                if (one != null && one.Colours != null)
                    one.Colours.SetTeam((Team)team);
        }
    }
}
