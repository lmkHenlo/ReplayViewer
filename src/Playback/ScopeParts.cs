using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The parts of a charging railgun that the game draws for everyone else, and those that it draws in their place through the scope
    /// (RailgunChargeUpVfx.SetIsInFirstPersonView). Both kinds play in every match and are recorded, but of other players the
    /// recording says that the second kind isn't drawn. The first kind fills all of the picture when it is seen through the scope.
    /// </summary>
    internal sealed class ScopeParts
    {
        private const string Script = "RailgunChargeUpVfx";

        /// <summary>By where they are in the shape.</summary>
        internal readonly int[] Outside, Inside;

        private ScopeParts(int[] outside, int[] inside)
        {
            Outside = outside;
            Inside = inside;
        }

        /// <summary>Those of what models are copied from, or null when it isn't a charging railgun. To be asked before its scripts are taken off.</summary>
        internal static ScopeParts Of(RigShape shape)
        {
            if (!GameAccess.Works(GameAccess.OthersScope) || !(GameAccess.TypeOf(Script) is Type type) || !shape.Root.TryGetComponent(type, out Component charge))
                return null;
            int[] Find(string field)
            {
                FieldInfo found = GameAccess.Field(Script, field) ?? throw new MissingFieldException(Script, field);
                var wanted = new HashSet<ParticleSystemRenderer>((ParticleSystemRenderer[])found.GetValue(charge));
                var parts = new List<int>();
                for (int i = 0; i < shape.Parts.Length; i++)
                {
                    if (!(shape.Parts[i].Renderer is ParticleSystemRenderer drawn) || !wanted.Contains(drawn))
                        continue;
                    parts.Add(i);
                    // The engine may stop a loop while nobody sees it. Then it would be behind when the view changes during a charge.
                    ParticleSystem.MainModule main = shape.Parts[i].Particles.main;
                    main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                }
                return parts.Count > 0 ? parts.ToArray() : throw new InvalidOperationException($"{Script}.{field} has none of its parts");
            }
            return new ScopeParts(Find("thirdPersonParticles"), Find("firstPersonParticles"));
        }

        /// <summary>Says of the systems which ones count although the recording never has them drawn.</summary>
        internal void Mark(ParticleNode[] systems)
        {
            for (int i = 0; i < systems.Length; i++)
                systems[i].IsInScope = Array.IndexOf(Inside, systems[i].At) >= 0;
        }
    }
}
