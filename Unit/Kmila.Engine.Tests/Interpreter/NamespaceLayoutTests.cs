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
    private static readonly Assembly Engine = typeof(global::Interpreter.Engine.SimulationRunner).Assembly;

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
        "CallFrame → Activation",
        "Executor → Activation",
        "InitialValueSeeder → Variable",
        "LogicVector → Signedness",
        "ProcessDrivers → AssignmentTarget",
        "ProcessDrivers → FunctionDefinition",
        "ProcessDrivers → Variable",
        "RunMessage → ElaborationLineMap",
        "SignalAttributeHandler → Variable",
        "SignalHistory → FieldSlot",
        "SignalScheduler → Variable",
        "SimulationContext → TextioFiles",
        "SimulationContext → Variable",
    ];

    private static IEnumerable<Type> TopLevelTypes() =>
        Engine.GetTypes().Where(t => !t.IsNested && !t.Name.Contains('<') && t.Namespace is not null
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
