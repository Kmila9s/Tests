using System.Reflection;

namespace Interpreter.Tests;

/// <summary>
/// The two assemblies of the engine side and what tells them apart (v3.3.3 N1), one place for the layout detectors
/// (<c>CoreAssemblyTests</c>, <c>IrNeutralityTests</c>, <c>NamespaceLayoutTests</c>): <see cref="Core"/> holds the IR and the
/// engine (<c>Interpreter.Ir.*</c>, <c>Interpreter.Engine.*</c>, repository Core), <see cref="Interpreter"/> the VHDL front-end
/// and synthesis.
/// </summary>
internal static class CoreLayout
{
    /// <summary>The assembly <c>Interpreter.Core</c>: the IR and the engine.</summary>
    public static readonly Assembly Core = typeof(global::Interpreter.Engine.SimulationRunner).Assembly;

    /// <summary>The assembly <c>Interpreter</c>: the VHDL front-end and synthesis.</summary>
    public static readonly Assembly Interpreter = typeof(global::Interpreter.Vhdl.Lowering.VhdlDesignAdapter).Assembly;

    /// <summary>True for a namespace of the IR or the engine (<c>Interpreter.Ir</c>, <c>Interpreter.Engine</c> and below).</summary>
    public static bool IsCore(string? ns) =>
        ns is "Interpreter.Engine" or "Interpreter.Ir" || ns is not null
        && (ns.StartsWith("Interpreter.Engine.", StringComparison.Ordinal) || ns.StartsWith("Interpreter.Ir.", StringComparison.Ordinal));

    /// <summary>The top-level type that declares <paramref name="t"/> (itself when it is not nested).</summary>
    public static Type Outermost(Type t)
    {
        while (t.DeclaringType is not null) t = t.DeclaringType;
        return t;
    }
}
