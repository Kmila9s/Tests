using System.Reflection;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.3 N1: the IR and the engine are the assembly <c>Interpreter.Core</c> (repository Core), and it references no
/// front-end — no parser, library compiler, VHDL analyzer or app assembly, only the .NET runtime. A front-end references
/// Core, never the other way round, so a second language (SystemVerilog, v3.3.4) builds and runs IR without the VHDL one.
/// </summary>
public class CoreAssemblyTests
{
    private static readonly Assembly Core = typeof(global::Interpreter.Engine.SimulationRunner).Assembly;

    // What the .NET runtime ships: the only assemblies Core may reference.
    private static bool IsRuntime(string name) =>
        name.StartsWith("System", StringComparison.Ordinal) || name is "netstandard" or "mscorlib"
        || name.StartsWith("Microsoft.Win32.", StringComparison.Ordinal);

    [Fact]
    public void The_IR_and_the_engine_are_the_core_assembly()
    {
        string? name = Core.GetName().Name;
        Assert.True(name == "Interpreter.Core",
            $"Interpreter.Engine.SimulationRunner is in the assembly '{name}', expected 'Interpreter.Core' (repository Core, v3.3.3 N1): " +
            "the IR and the engine moved out of Interpreter; build against Core/Interpreter.Core.csproj");
    }

    [Fact]
    public void The_core_assembly_references_only_the_runtime()
    {
        var references = Core.GetReferencedAssemblies().Select(a => a.Name ?? "?").Order(StringComparer.Ordinal).ToList();
        var foreign = references.Where(r => !IsRuntime(r)).ToList();
        Assert.True(foreign.Count == 0,
            $"{Core.GetName().Name} references {string.Join(", ", foreign)}: the language-neutral core names no front-end (move the code " +
            "that needs it to the front-end, or give the core a contract the front-end implements). All its references: " +
            string.Join(", ", references));
    }
}
