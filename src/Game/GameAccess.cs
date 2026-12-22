using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ReplayViewer
{
    /// <summary>
    /// The one place private game members are looked up. Everything the mod depends on is listed in
    /// <see cref="Needs"/> and checked at startup; a missing member turns off only the feature that needs it.
    /// "dev.sh check" makes the same checks on the game's DLLs.
    /// </summary>
    internal static class GameAccess
    {
        internal enum Kind { Type, Method, Property, Field, StaticField }

        internal readonly struct Need
        {
            /// <summary>Full type name; a nested type as "Outer+Inner".</summary>
            internal readonly string Type;
            /// <summary>Null for <see cref="Kind.Type"/>.</summary>
            internal readonly string Member;
            internal readonly Kind Kind;
            internal readonly string Feature;

            internal Need(string type, string member, Kind kind, string feature)
            {
                Type = type;
                Member = member;
                Kind = kind;
                Feature = feature;
            }

            public override string ToString() => Member == null ? Type : Type + "." + Member;
        }

        private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static |
                                              BindingFlags.Public | BindingFlags.NonPublic;

        internal static readonly Need[] Needs =
        {
            new Need("CourseManager", "MatchState", Kind.Property, "recording matches"),
        };

        private static readonly HashSet<string> _brokenFeatures = new HashSet<string>();
        private static readonly Dictionary<(string, string), FieldInfo> _fields = new Dictionary<(string, string), FieldInfo>();
        private static readonly Dictionary<(string, string), MethodInfo> _methods = new Dictionary<(string, string), MethodInfo>();

        internal static void Init() => Init(Needs);

        internal static void Init(Need[] needs)
        {
            _brokenFeatures.Clear();
            foreach (Need need in needs)
            {
                if (Exists(need))
                    continue;
                _brokenFeatures.Add(need.Feature);
                Plugin.Log?.LogWarning($"Not found in this version of the game: {need}. Turned off: {need.Feature}.");
            }
        }

        internal static bool Works(string feature) => !_brokenFeatures.Contains(feature);

        /// <summary>The field of the type or one it derives from, or null.</summary>
        internal static FieldInfo Field(string type, string name)
        {
            if (!_fields.TryGetValue((type, name), out FieldInfo field))
                _fields[(type, name)] = field = Find(type, t => t.GetField(name, Declared));
            return field;
        }

        /// <summary>The method of the type or one it derives from (the first one when overloaded), or null.</summary>
        internal static MethodInfo Method(string type, string name)
        {
            if (!_methods.TryGetValue((type, name), out MethodInfo method))
                _methods[(type, name)] = method = Find(type, t => Array.Find(t.GetMethods(Declared), m => m.Name == name));
            return method;
        }

        private static bool Exists(Need need)
        {
            switch (need.Kind)
            {
                case Kind.Type:
                    return Find(need.Type, t => t) != null;
                case Kind.Method:
                    return Method(need.Type, need.Member) != null;
                case Kind.Property:
                    return Find(need.Type, t => Array.Find(t.GetProperties(Declared), p => p.Name == need.Member)) != null;
                default:
                    FieldInfo field = Field(need.Type, need.Member);
                    return field != null && field.IsStatic == (need.Kind == Kind.StaticField);
            }
        }

        /// <summary>Asks the type, then each type it derives from, until one answers. Null when none does.</summary>
        private static T Find<T>(string type, Func<Type, T> get) where T : class
        {
            try
            {
                for (Type t = AccessTools.TypeByName(type); t != null; t = t.BaseType)
                {
                    T found = get(t);
                    if (found != null)
                        return found;
                }
            }
            catch (Exception)
            {
                // A member whose types are gone can't be read: the same as a missing one.
            }
            return null;
        }
    }
}
