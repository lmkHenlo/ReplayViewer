using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The shader values that the game's scripts change on what is recorded as a rig, and what the game tells those scripts.
    /// What else has to be known of them is in <see cref="RigScripts"/>. Left out on purpose: what depends on how far away
    /// your camera is, and random patterns.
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
            new Row(17, "_Energy", Form.Number, Source.Block),
            new Row(18, "_Grayscale", Form.Number, Source.Block),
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
            ("KnockedOutStar", false, new byte[] { 17, 18 }),
        };

        /// <summary>
        /// Something the game tells a script on an effect that nothing else in a recording says, as it only changes how
        /// particles are emitted or coloured. The numbers are in the files: never change or reuse one.
        /// </summary>
        internal readonly struct Call
        {
            internal readonly byte Number;
            /// <summary>The method changes only this script, so what it was told last is all there is to know of it.</summary>
            internal readonly string Script, Method;
            /// <summary>What recording it is called.</summary>
            internal readonly string Recording;
            /// <summary>The highest value there can be. The lowest is 0.</summary>
            internal readonly float Most;
            /// <summary>It is one of the game's numbers for something. The others are measures.</summary>
            internal readonly bool IsChoice;

            internal Call(byte number, string script, string method, string recording, float most, bool isChoice = false)
            {
                Number = number;
                Script = script;
                Method = method;
                Recording = recording;
                Most = most;
                IsChoice = isChoice;
            }
        }

        internal const byte Team = 1, Slash = 2, KnockoutColour = 5, FireballProgress = 13, BurningProgress = 14, LightningLength = 15;

        /// <summary>
        /// No script is told this one: the recording player locked on to the thing, or X is 0 and they don't any more. The mark is
        /// at A from the thing's place, as it is turned, or on the chest of a player when Y is 1.
        /// </summary>
        internal const byte LockedOn = 26;

        /// <summary>
        /// 3, 4, 6 to 12 and 16 to 25 are kept free: they stand for calls that a recording does without, as sizes, parts that
        /// are on or off and shader values say the same.
        /// </summary>
        internal static readonly Call[] Calls =
        {
            new Call(Team, "TeamColorVfxHandler", "SetTeam", GameAccess.Teams, 2, true),
            // How strong the swing was, and whether it was a good shot and an overcharged one.
            new Call(Slash, "SwingSlashVfx", "SetDataInternal", GameAccess.Slashes, 10),
            new Call(KnockoutColour, "KnockOutVfxVisuals", "SetColor", GameAccess.KnockoutColours, 3, true),
            new Call(FireballProgress, "FireballVfx", "SetProgress", GameAccess.Fireballs, 1),
            new Call(BurningProgress, "BurningIdleVfx", "SetProgress", GameAccess.Flames, 1),
            // How far below its cloud it strikes, in metres.
            new Call(LightningLength, "ThunderstormLightningSizeAdjustment", "SetDistanceFromCloud", GameAccess.Lightning, 1000),
        };

        /// <summary>How much of what a script is told has to change to be seen.</summary>
        internal const float Enough = 1f / 256;

        private static int[] _properties;

        /// <summary>
        /// The rows a script stands for, a bit for each: those for what is at or below it, and those for all meshes of the
        /// thing. A script the game no longer has costs its rows only. Asked once for each type, by <see cref="RigScripts"/>.
        /// </summary>
        internal static void RowsOf(Type type, out uint rows, out uint everywhere)
        {
            rows = everywhere = 0;
            foreach ((string script, bool all, byte[] numbers) in Scripts)
            {
                if (GameAccess.TypeOf(script)?.IsAssignableFrom(type) != true)
                    continue;
                foreach (byte number in numbers)
                    if (all)
                        everywhere |= Bit(number);
                    else
                        rows |= Bit(number);
            }
        }

        /// <summary>The number of the call that is made to a script of this type, or 0.</summary>
        internal static byte CallOf(Type type)
        {
            foreach (Call call in Calls)
                if (GameAccess.TypeOf(call.Script)?.IsAssignableFrom(type) == true)
                    return call.Number;
            return 0;
        }

        /// <summary>Where the call with a number is in the list, or -1.</summary>
        internal static int PlaceOf(byte number)
        {
            for (int i = 0; i < Calls.Length; i++)
                if (Calls[i].Number == number)
                    return i;
            return -1;
        }

        /// <summary>What a call can really have said. A file can say anything.</summary>
        internal static Vector3 Clean(byte number, Vector3 told)
        {
            int at = PlaceOf(number);
            if (at < 0)
                return Vector3.zero;
            ref readonly Call call = ref Calls[at];
            if (call.IsChoice)
                return told.x >= 0 && told.x <= call.Most && told.x == (int)told.x ? new Vector3(told.x, 0, 0) : Vector3.zero;
            // Written so that a number that isn't one gives 0.
            float x = told.x > 0 ? Math.Min(told.x, call.Most) : 0;
            return number == Slash ? new Vector3(x, told.y != 0 ? 1 : 0, told.z != 0 ? 1 : 0) : new Vector3(x, 0, 0);
        }

        internal static uint Bit(int number) => 1u << number;

        /// <summary>Whether it is a value of what is drawn by a renderer. The others are those of decals.</summary>
        internal static bool IsRenderers(in Row row) => row.From == Source.Material || row.From == Source.Block;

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
