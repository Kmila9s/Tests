using System.Reflection;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.0 A: the Interpreter's types live in folder = namespace — the VHDL analyzer under <c>Interpreter.Vhdl.*</c>, the
/// language-neutral engine under <c>Interpreter.Engine.*</c>, the IR under <c>Interpreter.Ir.*</c> and synthesis under
/// <c>Interpreter.Synthesis.*</c> — and the engine's dependencies on VHDL types (in its signatures: fields, properties,
/// parameters, return types) only go down: each one left is listed here and goes in v3.3.1 (IR without parser objects).
/// </summary>
public class NamespaceLayoutTests
{
    // v3.3.3 N1: the IR and the engine are the assembly Interpreter.Core (repository Core); the VHDL front-end and synthesis
    // stay in Interpreter.
    private static readonly Assembly Engine = typeof(global::Interpreter.Engine.SimulationRunner).Assembly;
    private static readonly Assembly Interpreter = typeof(global::Interpreter.Vhdl.Lowering.VhdlDesignAdapter).Assembly;

    private static readonly HashSet<string> Namespaces =
    [
        "Interpreter",
        "Interpreter.Engine", "Interpreter.Engine.Execution", "Interpreter.Engine.Models",
        "Interpreter.Ir", "Interpreter.Ir.Expressions", "Interpreter.Ir.Statements", "Interpreter.Ir.Values",
        "Interpreter.Vhdl.Analysis", "Interpreter.Vhdl.Lowering", "Interpreter.Vhdl.Models", "Interpreter.Vhdl.Readers",
        "Interpreter.Vhdl.Semantics",
        "Interpreter.Synthesis", "Interpreter.Synthesis.Layout",
    ];

    /// <summary>The engine's signature dependencies on VHDL types today ("EngineType → VhdlType"), to remove in v3.3.1.</summary>
    private static readonly HashSet<string> AllowedVhdlDependencies =
    [
    ];

    private static IEnumerable<Type> TopLevelTypes() => TopLevelTypes(Engine).Concat(TopLevelTypes(Interpreter));

    private static IEnumerable<Type> TopLevelTypes(Assembly assembly) =>
        assembly.GetTypes().Where(t => !t.IsNested && !t.Name.Contains('<') && t.Namespace is not null
                                     && !t.Namespace.StartsWith("System", StringComparison.Ordinal)
                                     && !t.Namespace.StartsWith("Microsoft", StringComparison.Ordinal));

    [Fact]
    public void Every_type_lives_in_one_of_the_namespaces_of_the_layout()
    {
        var stray = TopLevelTypes().Where(t => !Namespaces.Contains(t.Namespace!))
            .Select(t => $"{t.Namespace}.{t.Name}").Order(StringComparer.Ordinal).ToList();
        Assert.True(stray.Count == 0,
            "these Interpreter types are outside the folder = namespace layout of v3.3.0 (Vhdl.*, Engine.*, Ir.*, Synthesis.*): " +
            "move each one to the folder of its side, or add the namespace here if it is a new part of the layout\n  " + string.Join("\n  ", stray));
    }

    private static bool IsCore(string ns) =>
        ns is "Interpreter.Engine" or "Interpreter.Ir" || ns.StartsWith("Interpreter.Engine.", StringComparison.Ordinal)
        || ns.StartsWith("Interpreter.Ir.", StringComparison.Ordinal);

    /// <summary>
    /// v3.3.3 N1: one implementation of the IR and the engine. Interpreter.Core holds only <c>Interpreter.Ir.*</c> and
    /// <c>Interpreter.Engine.*</c>; Interpreter holds none of them (a type there would be a second copy, or one that belongs
    /// in Core).
    /// </summary>
    [Fact]
    public void The_IR_and_the_engine_live_only_in_the_core_assembly()
    {
        var outsideCore = TopLevelTypes(Engine).Where(t => !IsCore(t.Namespace!)).Select(t => $"{t.Namespace}.{t.Name}").Order(StringComparer.Ordinal).ToList();
        var leftBehind = TopLevelTypes(Interpreter).Where(t => IsCore(t.Namespace!)).Select(t => $"{t.Namespace}.{t.Name}").Order(StringComparer.Ordinal).ToList();
        Assert.True(outsideCore.Count == 0 && leftBehind.Count == 0,
            (outsideCore.Count > 0 ? $"{Engine.GetName().Name} holds types outside Interpreter.Ir.*/Interpreter.Engine.* (a front-end's code " +
                                     "goes to its own assembly):\n  " + string.Join("\n  ", outsideCore) + "\n" : "") +
            (leftBehind.Count > 0 ? $"{Interpreter.GetName().Name} holds IR or engine types (they live in {Engine.GetName().Name}, repository Core):\n  " +
                                    string.Join("\n  ", leftBehind) : ""));
    }

    [Fact]
    public void The_engine_depends_on_vhdl_types_only_where_listed()
    {
        var actual = new SortedSet<string>(StringComparer.Ordinal);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var type in Engine.GetTypes().Where(t => t.Namespace?.StartsWith("Interpreter.Engine", StringComparison.Ordinal) == true))
        {
            string owner = Outermost(type).Name;
            var used = type.GetFields(all).Select(f => f.FieldType)
                .Concat(type.GetProperties(all).Select(p => p.PropertyType))
                .Concat(type.GetMethods(all).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)))
                .Concat(type.GetConstructors(all).SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .SelectMany(Unwrap);
            foreach (var u in used.Where(IsVhdl)) actual.Add($"{owner} → {Outermost(u).Name}");
        }
        var added = actual.Except(AllowedVhdlDependencies).ToList();
        var gone = AllowedVhdlDependencies.Except(actual).Order(StringComparer.Ordinal).ToList();
        Assert.True(added.Count == 0 && gone.Count == 0,
            (added.Count > 0 ? "the engine (Interpreter.Engine.*) gained dependencies on VHDL types in its signatures; keep the engine neutral " +
                               "(take an IR type, or move the code to Interpreter.Vhdl.*):\n  " + string.Join("\n  ", added) + "\n" : "") +
            (gone.Count > 0 ? "these listed dependencies are gone: remove them from AllowedVhdlDependencies so the list only goes down:\n  " +
                              string.Join("\n  ", gone) : ""));
    }

    /// <summary>
    /// Lines of Engine and Ir that name the VHDL side in source (<c>using Interpreter.Vhdl…</c>, <c>Parser.…</c>), per file
    /// (v3.3.2 G4). The IL scans see signatures and calls, not constants the compiler folds in (<c>PhysicalTime.FsPerNs</c>);
    /// this one sees those too. The list only goes down; since v3.3.3 N1 it is empty (Engine and Ir are the repository Core).
    /// </summary>
    private static readonly Dictionary<string, int> AllowedVhdlSourceLines = new(StringComparer.Ordinal)
    {
    };

    private static readonly System.Text.RegularExpressions.Regex VhdlInSource =
        new(@"\bInterpreter\.Vhdl\b|\bParser\.\w|^\s*using\s+Parser\b", System.Text.RegularExpressions.RegexOptions.Compiled);

    [Fact]
    public void Engine_and_ir_sources_name_the_vhdl_side_only_where_listed()
    {
        string root = CoreRoot();
        var grown = new List<string>();
        foreach (var dir in new[] { "Engine", "Ir" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            {
                string rel = "Core/" + Path.GetRelativePath(root, file).Replace('\\', '/');
                if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
                int count = File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Count(l => VhdlInSource.IsMatch(l));
                int allowed = AllowedVhdlSourceLines.GetValueOrDefault(rel);
                if (count > allowed)
                    grown.Add($"{rel}: {count} lines naming Interpreter.Vhdl/Parser (allowed {allowed}): use the neutral type (IrTime, IrNames, IrValue…) or move the code to Interpreter.Vhdl.*");
            }
        Assert.True(grown.Count == 0, "Engine/Ir sources name the VHDL side where the list does not allow it (v3.3.2 G4):\n" + string.Join('\n', grown));
    }

    /// <summary>The Core repository (the folder with <c>Engine</c> and <c>Ir</c>, v3.3.3 N1), walking up from the test binaries.</summary>
    private static string CoreRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "Core", "Engine")) && Directory.Exists(Path.Combine(dir.FullName, "Core", "Ir")))
                return Path.Combine(dir.FullName, "Core");
        throw new DirectoryNotFoundException(
            $"no folder above {AppContext.BaseDirectory} holds Core/Engine and Core/Ir: the test reads the sources of the IR and the engine (repository Core) and needs the checkout side by side");
    }

    private static bool IsVhdl(Type t) =>
        t.Namespace is { } ns && (ns.StartsWith("Interpreter.Vhdl", StringComparison.Ordinal) || ns == "Parser.Models");

    private static Type Outermost(Type t)
    {
        while (t.DeclaringType is not null) t = t.DeclaringType;
        return t;
    }

    private static IEnumerable<Type> Unwrap(Type t)
    {
        if (t.HasElementType) return Unwrap(t.GetElementType()!);
        if (t.IsGenericType) return t.GetGenericArguments().SelectMany(Unwrap).Append(t.GetGenericTypeDefinition());
        return [t];
    }
}
