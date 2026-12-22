using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// Developer checks for Replay Viewer.
    ///   test [Area]          run the unit tests (no game needed), or only the areas whose names start with Area
    ///   check &lt;Managed dir&gt;  confirm the game still has every member the plugin depends on
    ///   inspect &lt;file&gt;       say what is in a replay
    ///   sample &lt;file&gt;        write a made-up match of 16 players and a minute, to try inspect on
    /// </summary>
    internal static class Program
    {
        private const string Usage = "Use: test [Area] | check <Managed dir> | inspect <file> | sample <file>";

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
                case "inspect":
                case "sample":
                    if (args.Length < 2)
                    {
                        Console.Error.WriteLine(task + " needs a file.");
                        return 2;
                    }
                    if (task == "inspect")
                        return Inspect(args[1], Console.Out) ? 0 : 1;
                    Sample.WriteMatch(args[1], 16, 60);
                    return 0;
                default:
                    Console.Error.WriteLine("Unknown task. " + Usage);
                    return 2;
            }
        }

        /// <summary>Says what is in a replay, damaged or not; false when it couldn't all be read.</summary>
        internal static bool Inspect(string path, TextWriter to)
        {
            try
            {
                using var reader = ReplayReader.Open(path);
                Describe(reader.Info, to);
                bool whole = true;
                List<HoleIndex> holes = reader.ReadIndex(out bool cutOff);
                foreach (HoleIndex hole in holes)
                    whole &= InspectHole(reader, hole, to);
                if (cutOff)
                    to.WriteLine("\nThe file is cut off: it ends in the middle of a block.");
                return whole && !cutOff;
            }
            catch (ReplayFormatException e)
            {
                to.WriteLine(e.Message);
                return false;
            }
        }

        private static void Describe(ReplayInfo info, TextWriter to)
        {
            to.WriteLine($"{info.Course}, {info.Mode}, {Many(info.Holes.Count, "hole")} of {info.CourseHoles}, {Many(info.PlayerCount, "player")}{(info.WasHost ? ", hosted" : "")}");
            to.WriteLine(Text($"Recorded {info.StartedUtc:yyyy-MM-dd HH:mm} UTC, {Clock(info.Seconds)} long, game {info.GameVersion}, mod {info.ModVersion}"));
            foreach ((string name, string value) in new[]
                     { ("Result", info.Result), ("Note", info.Note), ("Partial", info.Partial ? info.PartialReason : ""), ("Pinned", info.Pinned ? "yes" : "") })
                if (value != "")
                    to.WriteLine($"{name}: {value}");
        }

        private static bool InspectHole(ReplayReader reader, HoleIndex index, TextWriter to)
        {
            HoleTimeline hole;
            try
            {
                hole = HoleTimeline.Load(reader, index);
            }
            catch (ReplayFormatException e)
            {
                to.WriteLine($"\nThe hole saved as number {index.Hole}: {e.Message}");
                return false;
            }
            HoleInfo info = hole.Info;
            to.WriteLine($"\nHole {info.Number}: {info.Name} ({info.Course}), par {info.Par}, {Clock(hole.Length / Ticks.PerSecond)} long, {Many(info.Players.Count, "player")}, "
                         + (hole.LostBlocks == 0 ? "no blocks lost" : Many(hole.LostBlocks, "block") + " lost"));
            to.WriteLine($"Wind {info.WindSpeed} of {info.MaxWindSpeed} at {info.WindAngle} degrees, {Many(info.Rules.Count, "rule")}, {Many(hole.Entities.Count, "thing")} in all");

            Shares(reader, index, to);

            to.WriteLine($"\n  {"Id",5}  {"Player",-20} {"First place",-24} {"Last place",-24} {"Poses",7} {"Strokes",7} {"Score",5} {"Result",6}");
            foreach (PlayerRecord player in info.Players)
            {
                EntityTrack entity = hole.Entity(player.Id);
                PoseTrack pose = entity?.Pose;
                string Last(StepKind kind) => entity?.Step(kind, 0) is StepTrack steps ? Text($"{steps.Values[steps.Count - 1].Value}") : "-";
                string Place(int at) => pose == null ? "-" : Text($"{pose.Values[at].P.x:F1}, {pose.Values[at].P.y:F1}, {pose.Values[at].P.z:F1}{(pose.Values[at].Carrier == 0 ? "" : " riding")}");
                string name = player.Name + (player.Me ? " (you)" : "");
                to.WriteLine($"  {player.Id,5}  {name,-20} {Place(0),-24} {Place(pose == null ? 0 : pose.Count - 1),-24} {pose?.Count ?? 0,7} "
                             + $"{Last(StepKind.Strokes),7} {Last(StepKind.Score),5} {Last(StepKind.Result),6}");
            }

            to.WriteLine($"\n  {Many(hole.Events.Count, "event")}");
            string Name(int id) => info.Players.Find(p => p.Id == id)?.Name ?? "#" + id;
            foreach (MatchEvent e in hole.Events)
                to.WriteLine(Text($"  {Clock(e.Time / Ticks.PerSecond),6}  {e.Kind,-15} {(e.Actor == 0 ? "" : Name(e.Actor))}{(e.Target == 0 ? "" : " > " + Name(e.Target))}")
                             + (e.Icon == 0 ? "" : $", icon {e.Icon}") + (e.Number == 0 ? "" : $", number {e.Number}") + (string.IsNullOrEmpty(e.Text) ? "" : $", \"{e.Text}\""));
            return hole.LostBlocks == 0;
        }

        /// <summary>
        /// How many samples of each type a hole has, and the bytes they take when each type is packed on its own. Records
        /// are the players'.
        /// </summary>
        private static void Shares(ReplayReader reader, HoleIndex index, TextWriter to)
        {
            string[] names = { "Entities", "Poses", "Anims", "Numbers", "Steps", "Nodes", "Shaders", "Lines", "Calls", "Camera", "Screen", "Events", "Records", "Openings" };
            var counts = new int[names.Length];
            var sizes = new long[names.Length];
            long stored = 0;
            int corners = 0, jumps = 0;
            var bytes = new ByteWriter();
            var data = new SegmentData();
            foreach (ChunkRef chunk in index.Chunks)
            {
                stored += chunk.Stored;
                if (chunk.Type == ChunkType.HoleEnd)
                    continue;
                try
                {
                    var from = new ByteReader(reader.Read(chunk));
                    HoleInfo info = chunk.Type == ChunkType.HoleStart ? HoleInfo.Read(from) : null;
                    SegmentCodec.Unpack(from, data);
                    if (info != null)
                        data.Players.AddRange(info.Players);
                }
                catch (ReplayFormatException)
                {
                    continue;
                }
                corners += data.Poses.Count(pose => pose.Mark == Mark.Corner);
                jumps += data.Poses.Count(pose => pose.Mark == Mark.Jump);
                for (int i = 0; i < names.Length; i++)
                {
                    SegmentData only = Only(data, i);
                    int count = only.Count + only.Players.Count + (only.Opening == null ? 0 : only.Opening.Count + only.Opening.Players.Count);
                    if (count == 0)
                        continue;
                    bytes.Clear();
                    SegmentCodec.Pack(only, bytes);
                    using var packed = new MemoryStream();
                    using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
                        deflate.Write(bytes.Buffer, 0, bytes.Length);
                    counts[i] += count;
                    sizes[i] += packed.Length;
                }
            }
            double all = Math.Max(sizes.Sum(), 1);
            to.WriteLine(Text($"\n  {"Type",-10} {"Samples",10} {"Share",6} {"Packed",10}     ({stored / 1000.0:N0} KB in {index.Chunks.Count} blocks)"));
            for (int i = 0; i < names.Length; i++)
                to.WriteLine(Text($"  {names[i],-10} {counts[i],10:N0} {100 * sizes[i] / all,5:F1}% {sizes[i] / 1000.0,7:N1} KB")
                             + (i == 1 ? Text($"  ({corners:N0} corner marks, {jumps:N0} jump marks)") : ""));
        }

        /// <summary>A segment with only one of its lists, or only its opening.</summary>
        private static SegmentData Only(SegmentData data, int type)
        {
            var only = new SegmentData { Start = data.Start, End = data.End };
            switch (type)
            {
                case 0: only.Entities.AddRange(data.Entities); break;
                case 1: only.Poses.AddRange(data.Poses); break;
                case 2: only.Anims.AddRange(data.Anims); break;
                case 3: only.Numbers.AddRange(data.Numbers); break;
                case 4: only.Steps.AddRange(data.Steps); break;
                case 5: only.Nodes.AddRange(data.Nodes); break;
                case 6: only.Shaders.AddRange(data.Shaders); break;
                case 7: only.Lines.AddRange(data.Lines); break;
                case 8: only.Calls.AddRange(data.Calls); break;
                case 9: only.Camera.AddRange(data.Camera); break;
                case 10: only.Screen.AddRange(data.Screen); break;
                case 11: only.Events.AddRange(data.Events); break;
                case 12: only.Players.AddRange(data.Players); break;
                default: only.Opening = data.Opening; break;
            }
            return only;
        }

        private static string Text(FormattableString text) => FormattableString.Invariant(text);

        private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        private static string Many(int count, string thing) => count == 1 ? "1 " + thing : $"{count} {thing}s";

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
