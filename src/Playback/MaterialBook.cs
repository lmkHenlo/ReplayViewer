using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ReplayViewer
{
    /// <summary>
    /// Every material that is loaded, by its name: a recording has only the names. Made once for a hole, behind the loading
    /// screen. The materials are the game's own, so nothing about them may be changed.
    /// </summary>
    internal sealed class MaterialBook
    {
        /// <summary>What was found out about a shader's colour, by the shader's number and the row of the table.</summary>
        private static readonly Dictionary<(int Shader, int Row), bool> _bright = new Dictionary<(int, int), bool>();

        private readonly Dictionary<string, Material> _byName = new Dictionary<string, Material>();
        /// <summary>The materials for a part, by the text that is recorded, for those that were all found.</summary>
        private readonly Dictionary<string, Material[]> _sets = new Dictionary<string, Material[]>(FileText.Keys);
        /// <summary>A name is a new text each time the engine is asked for it.</summary>
        private readonly Dictionary<Material, string> _names = new Dictionary<Material, string>();
        private readonly HashSet<string> _missing = new HashSet<string>(FileText.Keys);
        private readonly List<string> _joined = new List<string>();
        private readonly Gaps _gaps;

        internal MaterialBook(Gaps gaps)
        {
            _gaps = gaps;
            foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
            {
                string own = material.name, name = MaterialNames.Plain(own);
                _names[material] = name;
                // The original rather than a copy, which something else can own and destroy.
                if (own == name || !_byName.ContainsKey(name))
                    _byName[name] = material;
            }
        }

        /// <summary>How many names were asked for that nothing has.</summary>
        internal int NotFound => _missing.Count;

        /// <summary>Null when there is none.</summary>
        internal Material Find(string name) => _byName.TryGetValue(name, out Material found) && found != null ? found : null;

        /// <summary>The materials with these names, as they are recorded. One that isn't found is as in the ones given.</summary>
        internal Material[] Find(string names, Material[] others)
        {
            if (_sets.TryGetValue(names, out Material[] set))
                return set;
            string[] each = names.Split(MaterialNames.Between);
            set = new Material[each.Length];
            bool complete = true;
            for (int i = 0; i < set.Length; i++)
            {
                set[i] = Find(each[i]);
                // Without a name there was no material.
                if (set[i] != null || each[i] == "")
                    continue;
                complete = false;
                set[i] = i < others.Length ? others[i] : null;
                if (_missing.Add(each[i]))
                    _gaps.Add($"This version of the game has no material \"{each[i]}\", so something looks different.");
            }
            if (complete)
                _sets.Add(names, set);
            return set;
        }

        /// <summary>What a recording would call these.</summary>
        internal string NamesOf(Material[] materials)
        {
            _joined.Clear();
            foreach (Material material in materials)
            {
                string name = "";
                if (material != null && !_names.TryGetValue(material, out name))
                    _names.Add(material, name = MaterialNames.Plain(material.name));
                _joined.Add(name);
            }
            return MaterialNames.Join(_joined);
        }

        /// <summary>
        /// Whether a material takes a colour as it is, because it can be brighter than white. A property block doesn't know
        /// that and would convert it.
        /// </summary>
        internal static bool IsBright(Material material, in RigTables.Row row)
        {
            Shader shader = material == null ? null : material.shader;
            if (shader == null)
                return false;
            (int, int) colour = (shader.GetInstanceID(), row.Number);
            if (_bright.TryGetValue(colour, out bool bright))
                return bright;
            int property = shader.FindPropertyIndex(row.Property);
            bright = property >= 0 && (shader.GetPropertyFlags(property) & ShaderPropertyFlags.HDR) != 0;
            _bright.Add(colour, bright);
            return bright;
        }
    }
}
