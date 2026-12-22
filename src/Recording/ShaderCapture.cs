using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records the shader values of one part that <see cref="RigTables"/> says can change. It only looks at what the part
    /// has now, and never makes it a material of its own.
    /// </summary>
    internal sealed class ShaderCapture
    {
        /// <summary>Kept, as each would be garbage. Made when first needed: not before the engine runs.</summary>
        private static MaterialPropertyBlock _block;

        /// <summary>A bit for each row of the table that is watched.</summary>
        internal readonly uint Rows;
        private readonly RigTables.Row[] _rows;
        private readonly ValueGate[] _gates;
        private readonly bool _readsBlock, _readsMaterial;
        /// <summary>The material that was looked at last, and which rows its shader has.</summary>
        private Material _material;
        private uint _has;

        /// <param name="rows">A bit for each row of the table.</param>
        internal ShaderCapture(uint rows)
        {
            Rows = rows;
            var mine = new List<RigTables.Row>();
            foreach (RigTables.Row row in RigTables.Rows)
                if ((rows & RigTables.Bit(row.Number)) != 0)
                {
                    mine.Add(row);
                    _readsBlock |= row.From == RigTables.Source.Block;
                    _readsMaterial |= row.From == RigTables.Source.Material || row.From == RigTables.Source.DecalMaterial;
                }
            _rows = mine.ToArray();
            _gates = new ValueGate[_rows.Length];
        }

        internal void Sample(in RigPart part, int id, int time, List<ShaderSample> to)
        {
            if (_readsMaterial)
                Look(part.Decal is null ? part.Renderer.sharedMaterial : part.Decal.material);
            bool hasBlock = _readsBlock && part.Renderer.HasPropertyBlock();
            if (hasBlock)
                part.Renderer.GetPropertyBlock(_block ??= new MaterialPropertyBlock());
            for (int i = 0; i < _rows.Length; i++)
            {
                ref readonly RigTables.Row row = ref _rows[i];
                int property = RigTables.PropertyOf(row);
                Vector4 now;
                if (row.From == RigTables.Source.DecalFade)
                    now = new Vector4(part.Decal.fadeFactor, 0, 0, 0);
                else if (row.From == RigTables.Source.Block)
                {
                    if (!hasBlock || !Read(_block, property, row.Form, out now))
                        continue;
                }
                else if ((_has & 1u << i) != 0)
                    now = Read(_material, property, row.Form);
                else
                    continue;
                if (_gates[i].Visit(now))
                    to.Add(new ShaderSample { Id = id, Time = time, Node = part.Node, Property = row.Number, V = now });
            }
        }

        private void Look(Material material)
        {
            if (ReferenceEquals(material, _material))
                return;
            _material = material;
            _has = 0;
            if (material == null)
                return;
            for (int i = 0; i < _rows.Length; i++)
                if ((_rows[i].From == RigTables.Source.Material || _rows[i].From == RigTables.Source.DecalMaterial) && material.HasProperty(RigTables.PropertyOf(_rows[i])))
                    _has |= 1u << i;
        }

        private static Vector4 Read(Material from, int property, RigTables.Form form)
        {
            switch (form)
            {
                case RigTables.Form.Whole: return new Vector4(from.GetInteger(property), 0, 0, 0);
                case RigTables.Form.Colour: return from.GetColor(property);
                case RigTables.Form.Vector: return from.GetVector(property);
                default: return new Vector4(from.GetFloat(property), 0, 0, 0);
            }
        }

        /// <summary>False when the block doesn't have it: the part looks as its material says.</summary>
        private static bool Read(MaterialPropertyBlock from, int property, RigTables.Form form, out Vector4 value)
        {
            value = default;
            switch (form)
            {
                case RigTables.Form.Whole:
                    if (!from.HasInteger(property))
                        return false;
                    value.x = from.GetInteger(property);
                    return true;
                case RigTables.Form.Colour:
                    if (!from.HasColor(property))
                        return false;
                    value = from.GetColor(property);
                    return true;
                case RigTables.Form.Vector:
                    if (!from.HasVector(property))
                        return false;
                    value = from.GetVector(property);
                    return true;
                default:
                    if (!from.HasFloat(property))
                        return false;
                    value.x = from.GetFloat(property);
                    return true;
            }
        }
    }
}
