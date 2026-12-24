using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Asks the engine what particle systems are like. Nothing about them is changed.</summary>
    internal static class ParticleReader
    {
        /// <summary>
        /// Scripts on an effect that change nothing in how it looks, or that turn it by themselves. The last one makes a
        /// scorch mark, which is an effect of its own.
        /// </summary>
        private static readonly HashSet<string> Harmless = new HashSet<string> { "PoolableParticleSystem", "LookAtCamera", "ForceRotation", "ExplosionDecalSpawner" };

        /// <summary>
        /// The systems of a thing, from the top down. Those count as drawn whose particles have a look: whether they are
        /// drawn at a moment is in the recording.
        /// </summary>
        internal static ParticleNode[] SystemsOf(RigShape shape)
        {
            var systems = new List<ParticleNode>();
            var at = new Dictionary<ParticleSystem, int>();
            // For each part, the system that is on it or the nearest above it.
            var above = new int[shape.Parts.Length];
            for (int i = 0; i < shape.Parts.Length; i++)
            {
                ref RigPart part = ref shape.Parts[i];
                above[i] = part.Up < 0 ? -1 : above[part.Up];
                if (part.Particles is null)
                    continue;
                systems.Add(new ParticleNode
                {
                    At = i, Above = above[i], IsApart = above[i] >= 0 && systems[above[i]].At != part.Up, IsRibbon = part.IsRibbon, Facts = FactsOf(part),
                });
                at.Add(part.Particles, above[i] = systems.Count - 1);
            }
            ParticleNode[] all = systems.ToArray();
            for (int i = 0; i < all.Length; i++)
            {
                ParticleSystem.SubEmittersModule feeds = shape.Parts[all[i].At].Particles.subEmitters;
                for (int one = 0; feeds.enabled && one < feeds.subEmittersCount; one++)
                {
                    ParticleSystem fed = feeds.GetSubEmitterSystem(one);
                    if (fed != null && at.TryGetValue(fed, out int place) && place != i)
                        all[place].Facts.FedBy = i;
                }
            }
            return all;
        }

        /// <summary>
        /// The same for a thing that nothing was recorded of and that is as it was made: what is off or isn't drawn counts for
        /// nothing.
        /// </summary>
        internal static ParticleNode[] SystemsAsMade(RigShape shape)
        {
            ParticleNode[] all = SystemsOf(shape);
            for (int i = 0; i < all.Length; i++)
            {
                ref RigPart its = ref shape.Parts[all[i].At];
                // One that the game hides just now counts as drawn: the first look at an effect decides for all of its kind.
                all[i].Facts.Draws &= its.IsUpToCamera || its.Renderer.enabled;
                // When the thing itself is off, all of it is about to be switched on.
                for (int part = all[i].At; part > 0; part = shape.Parts[part].Up)
                    all[i].IsOff |= !shape.Parts[part].Object.activeSelf;
                all[i].Facts.Draws &= !all[i].IsOff;
            }
            return all;
        }

        internal static EffectTraits TraitsOf(Transform effect)
        {
            RigShape shape = RigShape.Of(effect);
            bool hasMore = false, hasTrail = false, showsMore = false;
            foreach (RigPart part in shape.Parts)
            {
                showsMore |= part.IsSolid;
                hasTrail |= part.IsRibbon || !(part.Trail is null) || !(part.PlainTrail is null);
            }
            foreach (Component one in effect.GetComponentsInChildren<Component>(true))
            {
                if (one is MonoBehaviour script)
                {
                    string name = script.GetType().Name;
                    hasTrail |= name == "TrailVfx";
                    hasMore |= !Harmless.Contains(name);
                }
                else
                    hasMore |= !(one is null || one is Transform || one is ParticleSystem || one is ParticleSystemRenderer);
            }
            return new EffectTraits(Array.ConvertAll(SystemsAsMade(shape), system => system.Facts), hasMore, hasTrail, showsMore);
        }

        private static ParticleFacts FactsOf(in RigPart part)
        {
            ParticleSystem.MainModule main = part.Particles.main;
            ParticleSystem.EmissionModule emission = part.Particles.emission;
            return new ParticleFacts
            {
                Loops = main.loop, Duration = main.duration, Delay = Highest(main.startDelay), Life = Highest(main.startLifetime), FedBy = -1,
                Draws = part.Renderer is ParticleSystemRenderer renderer && renderer.renderMode != ParticleSystemRenderMode.None,
                StaysBehind = main.simulationSpace != ParticleSystemSimulationSpace.Local || emission.enabled && Highest(emission.rateOverDistance) > 0,
            };
        }

        /// <summary>The most it can be. A curve goes up to 1 times its multiplier.</summary>
        internal static float Highest(ParticleSystem.MinMaxCurve value) =>
            value.mode == ParticleSystemCurveMode.Constant || value.mode == ParticleSystemCurveMode.TwoConstants ? value.constantMax : value.curveMultiplier;
    }
}
