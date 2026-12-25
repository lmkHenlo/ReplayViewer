using Coffee.UIExtensions;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The sparkles over the screen while a camera's flash blinds you. They come with it and fade as it does.</summary>
    internal sealed class FlashSparkles : CopiedPart
    {
        /// <summary>Any will do: with one that stays the same they look the same at the same time.</summary>
        private const uint Seed = 1;
        /// <summary>Several times what a flash takes. A file can claim more, and the sparkles would have to be aged all the way.</summary>
        private const float Longest = 30;

        private readonly HoleTimeline _hole;
        private readonly CanvasGroup _group;
        private readonly ParticleSystem _sparkles;
        private readonly Color _bright, _dark;

        internal FlashSparkles(ScreenKit kit)
        {
            _hole = kit.Hole;
            FlashScreenVfx original = ScreenCanvas.Find<FlashScreenVfx>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _group = ScreenCanvas.Part<CanvasGroup>(copy, "canvasGroup");
            _sparkles = ScreenCanvas.Part<ParticleSystem>(copy, "sparkleParticles");
            _bright = ScreenCanvas.Part<Color>(copy, "brightColor");
            _dark = ScreenCanvas.Part<Color>(copy, "darkColor");
            var drawn = ScreenCanvas.Part<UIParticle>(copy, "uiParticle");
            foreach (ParticleSystem system in Shown.GetComponentsInChildren<ParticleSystem>(true))
            {
                // Unity only takes this while nothing of the system is left.
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.useAutoRandomSeed = false;
                system.randomSeed = Seed;
            }
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
            // It would let them go on by the game's clock.
            drawn.Pause();
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            ScreenTints now = whose.IsExact ? ScreenTints.At(_hole.Screen, time) : default;
            if (!Switch(now.Flash))
                return;
            _group.alpha = now.FlashBright;
            ParticleSystem.MainModule main = _sparkles.main;
            main.startColor = GameSettings.All.General.CameraFlashes ? _bright : _dark;
            _sparkles.Simulate(Mathf.Min(now.FlashSince, Longest), true, true, false);
        }
    }
}
