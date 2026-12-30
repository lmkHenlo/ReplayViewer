using System;
using System.Collections.Generic;
using FMOD;
using FMOD.Studio;

namespace ReplayViewer
{
    /// <summary>One of the game's sounds, as its sound engine describes it. Asked once, as names make garbage.</summary>
    internal sealed class SoundKind
    {
        /// <summary>Something that changes how a sound sounds, such as how hard an engine runs.</summary>
        internal struct Setting
        {
            internal PARAMETER_ID Id;
            /// <summary>Its number in the file.</summary>
            internal uint Node;
            /// <summary>How much it has to change to be heard.</summary>
            internal float Enough;
        }

        /// <summary>A setting has moved when it did by this part of its whole range.</summary>
        private const float Part = 1 / 200f;
        /// <summary>Added to a sound's own length: what follows it and echoes, in seconds.</summary>
        private const double Rest = 10;
        /// <summary>The game's have two at most.</summary>
        internal const int MostSettings = 8;

        internal readonly string Name;
        internal readonly GUID Number;
        /// <summary>It comes from somewhere, and isn't just there.</summary>
        internal readonly bool HasPlace;
        /// <summary>It isn't recorded.</summary>
        internal readonly bool IsLeftOut;
        /// <summary>See <see cref="SoundRules.IsWater"/>.</summary>
        internal readonly bool IsWater;
        internal readonly Setting[] Settings;
        /// <summary>
        /// For one that ends by itself, when it surely has, in seconds; else 0, as when the engine doesn't know how long it is. A few never tell the engine that they are over, and
        /// would be followed for ever.
        /// </summary>
        internal readonly double Longest;
        /// <summary>How many there were in this hole, and how many of them never told that they were over.</summary>
        internal int Count, Endless;

        internal SoundKind(EventDescription from, GUID number)
        {
            Number = number;
            // Without the bank that holds the names it goes by its number.
            Name = from.getPath(out string path) == RESULT.OK && !string.IsNullOrEmpty(path) ? path : new Guid(number.Data1, (short)number.Data2, (short)(number.Data2 >> 16),
                (byte)number.Data3, (byte)(number.Data3 >> 8), (byte)(number.Data3 >> 16), (byte)(number.Data3 >> 24),
                (byte)number.Data4, (byte)(number.Data4 >> 8), (byte)(number.Data4 >> 16), (byte)(number.Data4 >> 24)).ToString("B");
            IsLeftOut = SoundRules.IsLeftOut(Name);
            IsWater = SoundRules.IsWater(Name);
            HasPlace = from.is3D(out bool is3D) == RESULT.OK && is3D;
            if (from.isOneshot(out bool isOnce) == RESULT.OK && isOnce && from.isSnapshot(out bool isSnapshot) == RESULT.OK && !isSnapshot && from.getLength(out int length) == RESULT.OK && length > 0)
                Longest = length / 1000.0 + Rest;
            Settings = IsLeftOut ? Array.Empty<Setting>() : SettingsOf(from);
        }

        private Setting[] SettingsOf(EventDescription from)
        {
            if (from.getParameterDescriptionCount(out int count) != RESULT.OK || count == 0)
                return Array.Empty<Setting>();
            var all = new List<Setting>();
            for (int i = 0; i < count && all.Count < MostSettings; i++)
            {
                // The engine works out the automatic ones by itself.
                if (from.getParameterDescriptionByIndex(i, out PARAMETER_DESCRIPTION one) != RESULT.OK || (one.flags & (PARAMETER_FLAGS.READONLY | PARAMETER_FLAGS.AUTOMATIC)) != 0)
                    continue;
                string name = one.name;
                if (!string.IsNullOrEmpty(name) && !SoundRules.IsOfCamera(Name, name))
                    all.Add(new Setting { Id = one.id, Node = NodePath.Hash(name), Enough = Math.Abs(one.maximum - one.minimum) * Part });
            }
            return all.ToArray();
        }
    }
}
