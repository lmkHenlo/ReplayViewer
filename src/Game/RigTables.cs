using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The shader values that the game's scripts change on what is recorded as a rig. All else about a thing can be seen
    /// without knowing its scripts. Left out on purpose: what depends on how far away your camera is, and random patterns.
    /// </summary>
    internal static class RigTables
    {
        /// <summary>Where a value is found.</summary>
        internal enum Source : byte { DecalFade, DecalMaterial, Material, Block }

        internal enum Form : byte { Number, Whole, Colour, Vector }

        /// <summary>One value. The numbers are in the files: never change or reuse one.</summary>
        internal readonly struct Row
        {
            internal readonly byte Number;
            /// <summary>The shader's name for it. Null for a decal's fade, which isn't the shader's.</summary>
            internal readonly string Property;
            internal readonly Form Form;
            internal readonly Source From;

            internal Row(byte number, string property, Form form, Source from)
            {
                Number = number;
                Property = property;
                Form = form;
                From = from;
            }
        }

        /// <summary>In the order of their numbers, from 1.</summary>
        internal static readonly Row[] Rows =
        {
            new Row(1, null, Form.Number, Source.DecalFade),
            new Row(2, "_EmissiveColor", Form.Colour, Source.Material),
            new Row(3, "_Fill", Form.Number, Source.Material),
            new Row(4, "_DitherAlpha", Form.Number, Source.Material),
            new Row(5, "_BurningEnable", Form.Whole, Source.Block),
            new Row(6, "_BurningIntensity", Form.Number, Source.Block),
            new Row(7, "_BurningFlashIntensity", Form.Number, Source.Block),
            new Row(8, "_Erosion_Base", Form.Number, Source.Block),
            new Row(9, "_Triplanar_Offset", Form.Vector, Source.Block),
            new Row(10, "_LavaBubbleAlpha", Form.Number, Source.Block),
            new Row(11, "_Tint", Form.Colour, Source.Block),
            new Row(12, "_GrayscaleEnable", Form.Whole, Source.Material),
            new Row(13, "_GrayscaleIntensity", Form.Number, Source.Material),
            new Row(14, "_Height_Erosion", Form.Vector, Source.Material),
            new Row(15, "_Tint", Form.Colour, Source.DecalMaterial),
            new Row(16, "_Erosion_XFactor", Form.Number, Source.DecalMaterial),
        };

        /// <summary>
        /// Which script changes which values, on what is drawn at or below it. Everywhere: it changes renderers elsewhere in
        /// the thing, so every mesh that has values of its own counts.
        /// </summary>
        private static readonly (string Script, bool Everywhere, byte[] Rows)[] Scripts =
        {
            ("MineVfx", false, new byte[] { 2 }),
            ("ItemSpawnerFillingVisuals", false, new byte[] { 3 }),
            ("TrafficVehicle", false, new byte[] { 4 }),
            ("GolfCartVfx", true, new byte[] { 5, 6, 7 }),
            ("MetalGeyserVfx", false, new byte[] { 5, 6, 7 }),
            ("WallVfx", true, new byte[] { 8, 9 }),
            ("LevelHazardHeightController", false, new byte[] { 10 }),
            ("RailgunEquipmentVfx", false, new byte[] { 11 }),
            ("ThrownUsedItemMaterialHandler", false, new byte[] { 12, 13 }),
            ("RespawnVfx", false, new byte[] { 14 }),
            ("TerrainExplosionDecal", false, new byte[] { 15, 16 }),
        };

        private static readonly Dictionary<Type, (uint Rows, uint Everywhere)> _byType = new Dictionary<Type, (uint, uint)>();
        private static int[] _properties;

        /// <summary>
        /// The rows a script stands for, a bit for each: those for what is at or below it, and those for all meshes of the
        /// thing. A script the game no longer has costs its rows only.
        /// </summary>
        internal static void RowsOf(Type type, out uint rows, out uint everywhere)
        {
            if (!_byType.TryGetValue(type, out (uint Rows, uint Everywhere) known))
            {
                foreach ((string script, bool all, byte[] numbers) in Scripts)
                {
                    if (GameAccess.TypeOf(script)?.IsAssignableFrom(type) != true)
                        continue;
                    foreach (byte number in numbers)
                        if (all)
                            known.Everywhere |= Bit(number);
                        else
                            known.Rows |= Bit(number);
                }
                _byType.Add(type, known);
            }
            rows = known.Rows;
            everywhere = known.Everywhere;
        }

        internal static uint Bit(int number) => 1u << number;

        /// <summary>The engine's number for a row's property. Not before the engine runs.</summary>
        internal static int PropertyOf(in Row row)
        {
            if (_properties == null)
            {
                var all = new int[Rows.Length];
                for (int i = 0; i < all.Length; i++)
                    all[i] = Rows[i].Property == null ? 0 : Shader.PropertyToID(Rows[i].Property);
                _properties = all;
            }
            return _properties[row.Number - 1];
        }
    }
}
