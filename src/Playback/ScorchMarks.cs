using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The scorch marks that explosions leave. The game's script for them moves them to the ground and lets them fade, which
    /// is recorded. What it does besides, each time one begins, is done here: it gives the mark one of several shapes by
    /// chance (TerrainExplosionDecal).
    /// </summary>
    internal sealed class ScorchMarks
    {
        private const string Script = "TerrainExplosionDecal", Shape = "Base_Map", Offset = "_Erosion_YFactor";

        internal struct Mark
        {
            internal Texture[] Shapes;
            /// <summary>The one it has when the one that is chosen is empty.</summary>
            internal Texture Own;
            internal float Offset;
        }

        /// <summary>By the part it is on.</summary>
        private readonly Dictionary<int, Mark> _marks = new Dictionary<int, Mark>();

        /// <summary>Null for a model without any. To be asked before its scripts are taken off.</summary>
        internal static ScorchMarks Of(RigShape shape)
        {
            ScorchMarks marks = null;
            Type script = GameAccess.TypeOf(Script);
            if (script == null)
                return null;
            for (int i = 0; i < shape.Parts.Length; i++)
                if (!(shape.Parts[i].Decal is null) && shape.Parts[i].Object.TryGetComponent(script, out Component mark))
                    (marks ??= new ScorchMarks())._marks.Add(i, Read(mark));
            return marks;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Mark Read(Component script)
        {
            var mark = (TerrainExplosionDecal)script;
            return new Mark { Shapes = GameAccess.ScorchFields.Shapes(mark), Own = GameAccess.ScorchFields.Own(mark), Offset = GameAccess.ScorchFields.Offset(mark) };
        }

        /// <summary>Gives a decal's own material what one that has just begun has.</summary>
        /// <param name="seed">Says which shape it is, so that it is the same each time.</param>
        internal void Begin(int part, Material material, uint seed)
        {
            if (!_marks.TryGetValue(part, out Mark mark))
                return;
            Texture shape = mark.Shapes == null || mark.Shapes.Length == 0 ? null : mark.Shapes[seed % mark.Shapes.Length];
            if (shape == null)
                shape = mark.Own;
            material.SetTexture(Shape, shape == null ? Texture2D.whiteTexture : shape);
            material.SetFloat(Offset, mark.Offset);
        }
    }
}
