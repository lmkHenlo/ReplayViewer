using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// Developer checks for Replay Viewer.
    ///   test [Area]          run the unit tests (no game needed), or only the areas whose names start with Area
    ///   check &lt;Managed dir&gt;  confirm the game still has every member the plugin depends on
    /// </summary>
    internal static class Program
    {
        private const string Usage = "Use: test [Area] | check <Managed dir>";

        private static int Main(string[] args)
        {
            string task = args.Length > 0 ? args[0].ToLowerInvariant() : "test";
            switch (task)
            {
                case "test":
                    return Tests.Run(args.Length > 1 ? args[1] : "");
                case "check":
                    if (args.Length < 2)
                    {
                        Console.Error.WriteLine("check needs the game's Managed folder.");
                        return 2;
                    }
                    return Check(args[1], Path.Combine("bin", "ReplayViewer.dll"));
                default:
                    Console.Error.WriteLine("Unknown task. " + Usage);
                    return 2;
            }
        }

        /// <summary>
        /// The checks GameAccess.Init makes at startup, done on the game's DLLs on disk; then every game member the
        /// built plugin refers to is resolved too, signature included. No built plugin is a failure.
        /// </summary>
        private static int Check(string managedDir, string pluginDll)
        {
            if (!File.Exists(pluginDll))
            {
                Console.WriteLine($"No built plugin at {pluginDll}. Run build.sh first.");
                return 1;
            }
            using var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            var problems = new List<string>();

            // The game's own assemblies first: that is where nearly every need is.
            string[] first = { "GameAssembly.dll", "SharedAssembly.dll", "Mirror.dll" };
            var modules = first.Select(f => Path.Combine(managedDir, f))
                               .Concat(Directory.GetFiles(managedDir, "*.dll").Where(p => !first.Contains(Path.GetFileName(p))))
                               .Select(p => ModuleDefinition.ReadModule(p, new ReaderParameters { AssemblyResolver = resolver }));
            var read = new List<ModuleDefinition>();
            IEnumerator<ModuleDefinition> unread = modules.GetEnumerator();

            TypeDefinition FindType(string name)
            {
                name = name.Replace('+', '/');
                foreach (ModuleDefinition module in read)
                    if (module.GetType(name) is TypeDefinition known)
                        return known;
                while (unread.MoveNext())
                {
                    read.Add(unread.Current);
                    if (unread.Current.GetType(name) is TypeDefinition found)
                        return found;
                }
                return null;
            }

            foreach (GameAccess.Need need in GameAccess.Needs)
            {
                TypeDefinition type = FindType(need.Type);
                if (type == null || !Has(type, need))
                    problems.Add($"{need} ({need.Kind}, for {need.Feature})");
            }

            int used = CheckPluginRefs(managedDir, pluginDll, problems);

            foreach (ModuleDefinition module in read)
                module.Dispose();
            foreach (string p in problems)
                Console.WriteLine("MISSING: " + p);
            Console.WriteLine($"{GameAccess.Needs.Length} declared and {used} used by the plugin checked, {problems.Count} missing");
            return problems.Count == 0 ? 0 : 1;
        }

        /// <summary>Whether the type or one it derives from has the member.</summary>
        private static bool Has(TypeDefinition type, GameAccess.Need need)
        {
            if (need.Kind == GameAccess.Kind.Type)
                return true;
            for (TypeDefinition t = type; t != null; t = t.BaseType?.Resolve())
            {
                switch (need.Kind)
                {
                    case GameAccess.Kind.Method:
                        if (t.Methods.Any(m => m.Name == need.Member)) return true;
                        break;
                    case GameAccess.Kind.Property:
                        if (t.Properties.Any(p => p.Name == need.Member)) return true;
                        break;
                    default:
                        FieldDefinition field = t.Fields.FirstOrDefault(f => f.Name == need.Member);
                        if (field != null) return field.IsStatic == (need.Kind == GameAccess.Kind.StaticField);
                        break;
                }
            }
            return false;
        }

        /// <summary>Resolves every game member the plugin's IL refers to; adds the ones the game no longer has.</summary>
        private static int CheckPluginRefs(string managedDir, string pluginDll, List<string> problems)
        {
            using var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(pluginDll)));
            using AssemblyDefinition plugin = AssemblyDefinition.ReadAssembly(pluginDll, new ReaderParameters { AssemblyResolver = resolver });
            var seen = new HashSet<string>();
            foreach (TypeDefinition t in plugin.MainModule.GetTypes())
            foreach (MethodDefinition m in t.Methods)
            {
                if (!m.HasBody)
                    continue;
                foreach (Instruction ins in m.Body.Instructions)
                {
                    if (!(ins.Operand is MemberReference r))
                        continue;
                    TypeReference owner = r as TypeReference ?? r.DeclaringType;
                    string scope = owner?.Scope?.Name ?? "";
                    if (!(scope.StartsWith("GameAssembly") || scope.StartsWith("Mirror") || scope.StartsWith("SharedAssembly")))
                        continue;
                    if (!seen.Add(r.FullName))
                        continue;
                    bool found;
                    try { found = r is TypeReference tr ? tr.Resolve() != null : r is MethodReference mr ? mr.Resolve() != null : r is FieldReference fr && fr.Resolve() != null; }
                    catch (AssemblyResolutionException) { found = false; }
                    if (!found)
                        problems.Add($"{r.FullName} (used by {t.Name}.{m.Name})");
                }
            }
            return seen.Count;
        }
    }
}
