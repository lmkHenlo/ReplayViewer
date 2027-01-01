using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// "dev.sh check": whether the game still has everything that the plugin uses, and as it was. To be run after every update of
    /// the game. It looks at
    /// - each member that <see cref="GameAccess.Needs"/> names, and everything that the plugin's DLL refers to in any library, with its types;
    /// - each private field that is read with a type of its own;
    /// - what a name alone doesn't tell: the parameters of the methods that are patched or called by their name, and the numbers in
    ///   the game's enums, which are compiled into the plugin. They are compared with what "check save" wrote down the last time that somebody
    ///   looked at all of it;
    /// - two rules of the plugin's own that keep an update from ending the game: what is compiled at the start names no type that can go, and
    ///   what runs inside the game's methods names no member that isn't checked at the start.
    /// </summary>
    internal sealed class GameCheck : IDisposable
    {
        private static readonly string KnownPath = Path.Combine("tools", "Dev", "game-known.txt");

        /// <summary>The game's own code, and that of the libraries that come with it and change with it.</summary>
        private static readonly string[] Game = { "GameAssembly", "SharedAssembly" };
        private static readonly string[] Libraries = { "GameAssembly", "SharedAssembly", "Mirror", "AraTrail", "FMODUnity" };

        /// <summary>Types that may always be named: without the first nothing is recorded, as what is checked for matches names it, and the other is the network library's most basic one.</summary>
        private static readonly string[] Basic = { "PlayerInfo", "Mirror.NetworkIdentity" };

        private readonly List<string> _problems = new List<string>();
        private readonly DefaultAssemblyResolver _resolver = new DefaultAssemblyResolver();
        private readonly List<ModuleDefinition> _modules = new List<ModuleDefinition>();
        private readonly ModuleDefinition _plugin;

        private GameCheck(string managedDir, string coreDir, string pluginDll)
        {
            foreach (string own in _resolver.GetSearchDirectories())
                _resolver.RemoveSearchDirectory(own);
            _resolver.AddSearchDirectory(managedDir);
            if (coreDir != null)
                _resolver.AddSearchDirectory(coreDir);
            var read = new ReaderParameters { AssemblyResolver = _resolver };
            _plugin = ModuleDefinition.ReadModule(pluginDll, read);
            // The game's own first: nearly everything is there.
            string[] first = { "GameAssembly.dll", "SharedAssembly.dll", "Mirror.dll" };
            foreach (string path in first.Select(f => Path.Combine(managedDir, f)).Concat(Directory.GetFiles(managedDir, "*.dll").Where(p => !first.Contains(Path.GetFileName(p)))))
                _modules.Add(ModuleDefinition.ReadModule(path, read));
        }

        public void Dispose()
        {
            _plugin.Dispose();
            foreach (ModuleDefinition module in _modules)
                module.Dispose();
            _resolver.Dispose();
        }

        /// <param name="coreDir">BepInEx's. Without it what is used of BepInEx and Harmony isn't looked at.</param>
        /// <param name="save">Writes down what there is now, for the next update.</param>
        internal static int Run(string managedDir, string coreDir, string pluginDll, bool save)
        {
            if (!File.Exists(pluginDll))
            {
                Console.WriteLine($"No built plugin at {pluginDll}. Run build.sh first.");
                return 1;
            }
            using var check = new GameCheck(managedDir, coreDir, pluginDll);
            List<string> now = check.LookAtNeeds();
            int used = check.LookAtReferences(coreDir != null), fields = check.LookAtFieldAccess();
            check.LookAtInheritance();
            check.LookAtSounds();
            int atStart = check.LookAtTheStart(), patches = check.LookAtPatches();
            now.AddRange(check.Enums());
            if (save)
                File.WriteAllLines(KnownPath, now);
            else
                check.Compare(now);
            foreach (string problem in check._problems)
                Console.WriteLine("MISSING: " + problem);
            Console.WriteLine($"{GameAccess.Needs.Length} declared, {used} used and {fields} read by name checked, {now.Count} compared with the last version, {atStart} classes that are compiled at the start, "
                              + $"{patches} methods that run in the game's: {check._problems.Count} missing");
            if (save)
                Console.WriteLine($"Written to {KnownPath}.");
            return check._problems.Count == 0 ? 0 : 1;
        }

        private TypeDefinition FindType(string name)
        {
            name = name.Replace('+', '/');
            foreach (ModuleDefinition module in _modules)
                if (module.GetType(name) is TypeDefinition found)
                    return found;
            return null;
        }

        private static IEnumerable<TypeDefinition> WithBases(TypeDefinition type)
        {
            for (TypeDefinition t = type; t != null; t = Resolved(t.BaseType))
                yield return t;
        }

        private static TypeDefinition Resolved(TypeReference type)
        {
            try
            {
                return type?.Resolve();
            }
            catch (AssemblyResolutionException)
            {
                return null;
            }
        }

        private static bool IsFrom(TypeReference type, string[] libraries) => libraries.Contains((type?.Scope?.Name ?? "").Replace(".dll", ""));

        // What GameAccess names

        /// <returns>What each of them is like, for the comparison.</returns>
        private List<string> LookAtNeeds()
        {
            var all = new SortedSet<string>(StringComparer.Ordinal);
            foreach (GameAccess.Need need in GameAccess.Needs)
            {
                string like = FindType(need.Type) is TypeDefinition type ? LikeOf(type, need) : null;
                if (like == null)
                    _problems.Add($"{need} ({need.Kind}, for {need.Feature})");
                else if (need.Kind != GameAccess.Kind.Type)
                    all.Add($"{need.Kind} {need} {Sum(like)}");
            }
            return all.ToList();
        }

        /// <summary>The types and the names that the plugin counts on. Null when the type, or one it derives from, has no such member.</summary>
        private static string LikeOf(TypeDefinition type, GameAccess.Need need)
        {
            if (need.Kind == GameAccess.Kind.Type)
                return type.FullName;
            foreach (TypeDefinition t in WithBases(type))
                switch (need.Kind)
                {
                    case GameAccess.Kind.Method:
                        // Of several with one name the plugin takes the first, or says which it means.
                        MethodDefinition[] methods = t.Methods.Where(m => m.Name == need.Member).ToArray();
                        if (methods.Length > 0)
                            return string.Join(";", methods.Select(m => m.ReturnType.FullName + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName + " " + p.Name)) + ")" + m.IsStatic));
                        break;
                    case GameAccess.Kind.Property:
                        if (t.Properties.FirstOrDefault(p => p.Name == need.Member) is PropertyDefinition property)
                            return property.PropertyType.FullName;
                        break;
                    default:
                        if (t.Fields.FirstOrDefault(f => f.Name == need.Member) is FieldDefinition field)
                            return field.IsStatic == (need.Kind == GameAccess.Kind.StaticField) ? field.FieldType.FullName : null;
                        break;
                }
            return null;
        }

        // What the DLL refers to

        private int LookAtReferences(bool hasCore)
        {
            int looked = 0;
            bool IsLeftOut(TypeReference type) => !hasCore && (type?.Scope?.Name ?? "") is string scope && (scope.StartsWith("BepInEx") || scope.StartsWith("0Harmony"));
            foreach (TypeReference type in _plugin.GetTypeReferences())
            {
                if (IsLeftOut(type))
                    continue;
                looked++;
                if (Resolved(type) == null)
                    _problems.Add($"{type.FullName} ({UsersOf(type)})");
            }
            foreach (MemberReference member in _plugin.GetMemberReferences())
            {
                if (IsLeftOut(member.DeclaringType) || Resolved(member.DeclaringType) == null && !(member.DeclaringType is ArrayType))
                    continue;
                looked++;
                string wrong = WrongWith(member);
                if (wrong != null)
                    _problems.Add($"{member.FullName}{wrong} ({UsersOf(member)})");
            }
            return looked;
        }

        /// <summary>Null when it is there as the plugin knows it, and empty when it isn't at all.</summary>
        private static string WrongWith(MemberReference member)
        {
            try
            {
                if (member is MethodReference method)
                {
                    if (member.DeclaringType is ArrayType)
                        return null;
                    MethodDefinition now = method.Resolve();
                    return now == null ? "" : now.ReturnType.FullName != method.ReturnType.FullName && !method.ReturnType.ContainsGenericParameter ? " gives " + now.ReturnType.FullName + " now"
                        : now.IsStatic == method.HasThis ? " is static now, or isn't any more" : null;
                }
                if (member is FieldReference field)
                {
                    FieldDefinition now = field.Resolve();
                    return now == null ? "" : now.FieldType.FullName != field.FieldType.FullName && !field.FieldType.ContainsGenericParameter ? " is a " + now.FieldType.FullName + " now" : null;
                }
                return null;
            }
            catch (AssemblyResolutionException)
            {
                return "";
            }
        }

        private string UsersOf(MemberReference member)
        {
            string[] users = Bodies().Where(one => one.Instruction.Operand is MemberReference used && (used.FullName == member.FullName || used.DeclaringType?.FullName == member.FullName))
                .Select(one => one.Method.DeclaringType.Name + "." + one.Method.Name).Distinct().Take(3).ToArray();
            return users.Length == 0 ? "named in a field or a signature" : "used by " + string.Join(", ", users);
        }

        private IEnumerable<(MethodDefinition Method, Instruction Instruction)> Bodies() =>
            from type in _plugin.GetTypes() from method in type.Methods where method.HasBody from instruction in method.Body.Instructions select (method, instruction);

        /// <summary>AccessTools.FieldRefAccess&lt;T, F&gt;("name"): a field of another type would be read as if it were the one that was asked for.</summary>
        private int LookAtFieldAccess()
        {
            int looked = 0;
            foreach ((MethodDefinition method, Instruction call) in Bodies())
            {
                if (!(call.Operand is GenericInstanceMethod access) || access.DeclaringType.FullName != "HarmonyLib.AccessTools" || !access.Name.EndsWith("FieldRefAccess") || !(call.Previous?.Operand is string name))
                    continue;
                looked++;
                TypeReference asked = access.GenericArguments[access.GenericArguments.Count - 1];
                FieldDefinition field = WithBases(Resolved(access.GenericArguments[0])).SelectMany(t => t.Fields).FirstOrDefault(f => f.Name == name);
                if (field == null)
                    _problems.Add($"{access.GenericArguments[0].FullName}.{name} (read by {method.DeclaringType.Name})");
                else if (!Fits(field.FieldType, asked))
                    _problems.Add($"{access.GenericArguments[0].FullName}.{name} is a {field.FieldType.FullName} now, and {method.DeclaringType.Name} reads a {asked.FullName}");
            }
            return looked;
        }

        private static bool Fits(TypeReference field, TypeReference asked) =>
            field.FullName == asked.FullName || !field.IsValueType && !asked.IsValueType && WithBases(Resolved(field)).Any(t => t.FullName == asked.FullName);

        /// <summary>What the plugin's own types have to have, or replace, of the game's and the engine's.</summary>
        private void LookAtInheritance()
        {
            foreach (TypeDefinition type in _plugin.GetTypes())
            {
                MethodDefinition[] own = WithBases(type).SelectMany(t => t.Methods).ToArray();
                foreach (InterfaceImplementation one in type.Interfaces)
                    if (Resolved(one.InterfaceType) is TypeDefinition must && must.Module != _plugin)
                        foreach (MethodDefinition method in must.Methods.Where(m => m.IsAbstract && !own.Any(o => o.Name == m.Name || o.Name.EndsWith("." + m.Name))))
                            _problems.Add($"{type.FullName} has no {method.FullName}");
                foreach (MethodDefinition method in type.Methods.Where(m => m.IsVirtual && !m.IsNewSlot && m.Name != "Finalize" && m.Overrides.Count == 0))
                    if (!WithBases(type).Skip(1).SelectMany(t => t.Methods).Any(m => m.IsVirtual && m.Name == method.Name && m.Parameters.Count == method.Parameters.Count))
                        _problems.Add($"what {method.FullName} replaces");
            }
        }

        // What a name doesn't tell

        /// <summary>
        /// Each enum of the game's with its names and numbers. More at its end do no harm, so how many there were is saved with it.
        /// </summary>
        private IEnumerable<string> Enums() =>
            _plugin.GetTypeReferences().Where(t => IsFrom(t, Game)).Select(Resolved).Where(t => t?.IsEnum == true).OrderBy(t => t.FullName, StringComparer.Ordinal)
                .Select(t => $"Enum {t.FullName.Replace('/', '+')} {ValuesOf(t).Length} {Sum(string.Join(",", ValuesOf(t)))}");

        private static string[] ValuesOf(TypeDefinition type) => type.Fields.Where(f => f.HasConstant).OrderBy(f => Convert.ToInt64(f.Constant)).ThenBy(f => f.Name, StringComparer.Ordinal).Select(f => f.Name + "=" + f.Constant).ToArray();

        private void Compare(List<string> now)
        {
            if (!File.Exists(KnownPath))
            {
                _problems.Add($"{KnownPath}, so nothing can be compared with the last version");
                return;
            }
            string KeyOf(string line) => string.Join(" ", line.Split(' ').Take(2));
            var known = File.ReadAllLines(KnownPath).ToDictionary(KeyOf);
            foreach (string line in now)
            {
                string key = KeyOf(line);
                if (!known.TryGetValue(key, out string was))
                    _problems.Add($"{key} in {KnownPath}: it is new to the plugin. Look at it, then run \"check save\"");
                else if (was != line && !HasOnlyMore(was))
                    _problems.Add($"{key} isn't as it was: {(line.StartsWith("Enum") ? "its names or numbers" : line.StartsWith("Method") ? "its parameters or what it gives" : "its type")} changed. Look at what uses it, then run \"check save\"");
            }
        }

        private bool HasOnlyMore(string was)
        {
            string[] parts = was.Split(' ');
            return parts[0] == "Enum" && FindType(parts[1]) is TypeDefinition type && int.Parse(parts[2]) is int count && ValuesOf(type).Length > count && Sum(string.Join(",", ValuesOf(type).Take(count))) == parts[3];
        }

        /// <summary>Enough to see that something is another one. What it says stays with the game.</summary>
        private static string Sum(string text)
        {
            uint sum = 2166136261;
            foreach (char c in text)
                sum = unchecked((sum ^ c) * 16777619);
            return sum.ToString("x8");
        }

        // The plugin's own rules

        /// <summary>
        /// The recorder has the methods of some classes compiled when the game starts. The runtime ends the whole game when the signature of one
        /// of them, or a field, names a type that isn't there. Those that need a feature to work are left out without it, and may name
        /// what that feature needs.
        /// </summary>
        private int LookAtTheStart()
        {
            int looked = Compiled("Recorder", ".cctor", GameAccess.Matches) + Compiled("SoundCapture", "UsedLater", GameAccess.Sounds);
            foreach ((string listener, string feature) in new[] { ("FromFeed", GameAccess.Feed), ("FromQuickChat", GameAccess.QuickChats), ("FromOverhead", GameAccess.Overhead) })
                looked += LookAtCompiled(_plugin.GetType("ReplayViewer.EventLog/" + listener), feature);
            int listed = NamedIn(_plugin.GetType("ReplayViewer.EventLog").NestedTypes.Single(t => t.Name.StartsWith("<Listeners>")).Methods.Single(m => m.Name == "MoveNext")).Count();
            if (listed != 3)
                _problems.Add($"nothing: EventLog.Listeners gives {listed} classes, and this check knows of 3");
            return looked;

            int Compiled(string type, string method, string feature) =>
                NamedIn(_plugin.GetType("ReplayViewer." + type).Methods.Single(m => m.Name == method)).Sum(one => LookAtCompiled(one, feature));
        }

        private static IEnumerable<TypeDefinition> NamedIn(MethodDefinition method) =>
            method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldtoken && i.Operand is TypeReference).Select(i => ((TypeReference)i.Operand).Resolve());

        private int LookAtCompiled(TypeDefinition type, string feature)
        {
            var needed = new HashSet<string>(GameAccess.Needs.Where(need => need.Feature == feature).Select(need => need.Type.Replace('+', '/')).Concat(Basic));
            foreach (FieldDefinition field in type.Fields)
                Look(field.FieldType, field.Name);
            foreach (MethodDefinition method in type.Methods)
                foreach (TypeReference named in method.Parameters.Select(p => p.ParameterType).Append(method.ReturnType))
                    Look(named, method.Name);
            return 1;

            void Look(TypeReference named, string where)
            {
                foreach (TypeReference one in Parts(named))
                    if (IsFrom(one, Libraries) && !needed.Contains(one.FullName) && !needed.Contains(one.DeclaringType?.FullName ?? ""))
                        _problems.Add($"nothing: {one.FullName} is there, but {type.Name}.{where} is compiled at the start and mustn't name it, unless {feature} needs it");
            }
        }

        private static IEnumerable<TypeReference> Parts(TypeReference type)
        {
            if (type is GenericInstanceType generic)
                return generic.GenericArguments.SelectMany(Parts).Append(generic.ElementType);
            return type is TypeSpecification made ? Parts(made.ElementType) : type is GenericParameter ? Enumerable.Empty<TypeReference>() : new[] { type };
        }

        /// <summary>
        /// A patch whose name begins with Before or After runs inside a method of the game's. A try in it doesn't help when it names something
        /// that is gone, as then it can't run at all, and the error goes to the game.
        /// </summary>
        private int LookAtPatches()
        {
            var checkedAtStart = new HashSet<string>(GameAccess.Needs.Select(need => need.ToString()));
            int looked = 0;
            foreach (MethodDefinition method in _plugin.GetTypes().SelectMany(t => t.Methods).Where(m => m.IsStatic && m.HasBody && (m.Name.StartsWith("Before") || m.Name.StartsWith("After"))))
            {
                looked++;
                foreach (MemberReference member in method.Body.Instructions.Select(i => i.Operand).OfType<MemberReference>().Where(m => !(m is TypeReference) && IsFrom(m.DeclaringType, Game)))
                {
                    string name = member.Name.StartsWith("get_") ? member.Name.Substring(4) : member.Name, full = member.DeclaringType.GetElementType().FullName.Replace('/', '+') + "." + name;
                    if (!checkedAtStart.Contains(full))
                        _problems.Add($"nothing: {full} is there, but {method.DeclaringType.Name}.{method.Name} runs in the game's own method and names it, so it has to be in GameAccess.Needs or in a method that is called in a try");
                }
            }
            return looked;
        }

        /// <summary>A replay's sounds go past the game's own. What the player set there is only read.</summary>
        private void LookAtSounds()
        {
            foreach ((MethodDefinition method, Instruction instruction) in Bodies())
                if (instruction.Operand is MethodReference called && IsFrom(called.DeclaringType, Libraries)
                    && (ChangesTheGamesSound(called.DeclaringType.FullName, called.Name) || called.Name == "start" && called.DeclaringType.FullName == "FMOD.Studio.EventInstance" && method.DeclaringType.Name != "Direct"))
                    _problems.Add($"nothing: {called.FullName} is there, but {method.DeclaringType.Name}.{method.Name} mustn't change the game's sound");
        }

        private static bool ChangesTheGamesSound(string type, string member) =>
            (type == "FMOD.Studio.Bus" || type == "FMOD.Studio.VCA") && (member.StartsWith("set") || member == "stopAllEvents" || member == "lockChannelGroup")
            || (type == "FMOD.ChannelGroup" || type == "FMOD.Channel" || type == "FMOD.Studio.EventInstance") && (member == "setVolume" || member == "setMute")
            || type == "FMOD.ChannelGroup" && member == "setPaused"
            || type == "FMODUnity.RuntimeManager" && (member == "PauseAllEvents" || member == "MuteAllEvents")
            || type == "GameSettings/AudioSettings" && member.StartsWith("set_");
    }
}
