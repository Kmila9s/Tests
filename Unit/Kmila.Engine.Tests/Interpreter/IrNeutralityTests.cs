using System.Reflection;
using System.Reflection.Emit;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.1: the IR (<c>Interpreter.Ir.*</c>) and the engine (<c>Interpreter.Engine.*</c>) name no type of the VHDL
/// front-end (<c>Interpreter.Vhdl.*</c>) or of the parser (<c>Parser.*</c>) — not in their signatures, base types, locals or
/// the bodies of their methods (every type, method and field token of their IL, closures and state machines included).
/// Each dependency left is listed here and the list only goes down; when it is empty, a second front-end can build and run
/// IR without the VHDL one.
/// </summary>
public class IrNeutralityTests
{
    private static readonly Assembly Interpreter = typeof(global::Interpreter.Engine.SimulationRunner).Assembly;

    /// <summary>"Owner → front-end type" pairs left (owner: the top-level IR or engine type, front-end type: the top-level one it names).</summary>
    private static readonly SortedSet<string> Allowed = new(StringComparer.Ordinal)
    {
        // The platform's error contract (a position, a relocatable failure, the parse error): it lives in Parser, the lowest
        // assembly, which cannot see the engine; every error of Kmila shares it. It moves to the language-neutral core
        // assembly of v3.3.3 (the SystemVerilog front-end's project).
        "Interpreter.Engine.Execution.Executor → Parser.Models.ParserException",
        "Interpreter.Engine.Models.InternalRunException → Parser.Models.IRelocatable`1",
        "Interpreter.Engine.Models.InternalRunException → Parser.Models.ISourcePosition",
        "Interpreter.Engine.Models.RunMessage → Parser.Models.ParserException",
        "Interpreter.Engine.Models.SimulationRuntimeException → Parser.Models.IRelocatable`1",
        "Interpreter.Engine.Models.SimulationRuntimeException → Parser.Models.ISourcePosition",
        // IrSignal.Layout: kept for the UI (PortsPanel, the waveform's record columns) until it reads DeclaredType.RecordLeaves
        // (queue P17/P19); nothing in the IR or the engine reads it.
        "Interpreter.Ir.IrSignal → Parser.Models.RecordLayout",
    };

    [Fact]
    public void The_IR_and_the_engine_name_front_end_types_only_where_listed()
    {
        var actual = new SortedSet<string>(StringComparer.Ordinal);
        var unresolved = new List<string>();
        foreach (var type in Interpreter.GetTypes().Where(t => IsNeutral(Outermost(t))))
            foreach (var used in Referenced(type, unresolved).Where(IsFrontEnd))
                actual.Add($"{Name(Outermost(type))} → {Name(Outermost(used))}");
        Assert.True(unresolved.Count == 0, "tokens of the IL the scan could not resolve (it must see every reference):\n  " + string.Join("\n  ", unresolved));
        var added = actual.Except(Allowed).ToList();
        var gone = Allowed.Except(actual).ToList();
        Assert.True(added.Count == 0 && gone.Count == 0,
            (added.Count > 0 ? $"the IR or the engine gained {added.Count} dependencies on front-end types; keep them neutral (take an IR type or a contract " +
                               "the front-end implements, or move the code to Interpreter.Vhdl.*):\n  " + string.Join("\n  ", added) + "\n" : "") +
            (gone.Count > 0 ? $"{gone.Count} listed dependencies are gone: remove them from Allowed so the list only goes down:\n  " + string.Join("\n  ", gone) : ""));
    }

    /// <summary>
    /// Synthesis (v3.3.2 G3) reads the IR, but still names front-end types where listed (pair "Synthesis type → front-end type");
    /// the list only goes down. Each entry is a VHDL rule synthesis applies that moves behind the front-end's contract.
    /// </summary>
    private static readonly SortedSet<string> SynthesisAllowed = new(StringComparer.Ordinal)
    {
        // Record targets read the VHDL record layout (IrSignal.Layout) until the IR's RecordLeaves carry the field's class (M14, F).
        "Interpreter.Synthesis.BodySynthesizer → Interpreter.Vhdl.Models.VectorIndexing",
        "Interpreter.Synthesis.BodySynthesizer → Parser.Models.FieldSlot",
        "Interpreter.Synthesis.BodySynthesizer → Parser.Models.RecordLayout",
        // Literal text, std_logic states and the numeric_std/integer result widths of VHDL operators (v3.3.3 N4: IIrWidthRules).
        "Interpreter.Synthesis.ExprSynthesizer → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Synthesis.ExprSynthesizer → Interpreter.Vhdl.Models.HdlLiteral",
        "Interpreter.Synthesis.ExprSynthesizer → Interpreter.Vhdl.Models.IntegerArithmetic",
        "Interpreter.Synthesis.ExprSynthesizer → Interpreter.Vhdl.Models.StdLogic",
        "Interpreter.Synthesis.ExprSynthesizer → Interpreter.Vhdl.Semantics.NumericStd",
    };

    [Fact]
    public void Synthesis_names_front_end_types_only_where_listed()
    {
        var actual = new SortedSet<string>(StringComparer.Ordinal);
        var unresolved = new List<string>();
        foreach (var type in Interpreter.GetTypes().Where(t => Outermost(t).Namespace is { } ns
                     && (ns == "Interpreter.Synthesis" || ns.StartsWith("Interpreter.Synthesis.", StringComparison.Ordinal))))
            foreach (var used in Referenced(type, unresolved).Where(IsFrontEnd))
                actual.Add($"{Name(Outermost(type))} → {Name(Outermost(used))}");
        Assert.True(unresolved.Count == 0, "tokens of the IL the scan could not resolve (it must see every reference):\n  " + string.Join("\n  ", unresolved));
        var added = actual.Except(SynthesisAllowed).ToList();
        var gone = SynthesisAllowed.Except(actual).ToList();
        Assert.True(added.Count == 0 && gone.Count == 0,
            (added.Count > 0 ? $"synthesis gained {added.Count} dependencies on front-end types; read the IR or a contract of the runtime " +
                               "(IrRuntime, IrDesign.Names…):\n  " + string.Join("\n  ", added) + "\n" : "") +
            (gone.Count > 0 ? $"{gone.Count} listed dependencies are gone: remove them from SynthesisAllowed so the list only goes down:\n  " + string.Join("\n  ", gone) : ""));
    }

    private static bool IsNeutral(Type t) => t.Namespace is { } ns
        && (ns == "Interpreter.Ir" || ns.StartsWith("Interpreter.Ir.", StringComparison.Ordinal)
            || ns == "Interpreter.Engine" || ns.StartsWith("Interpreter.Engine.", StringComparison.Ordinal));

    private static bool IsFrontEnd(Type t) => Outermost(t).Namespace is { } ns
        && (ns.StartsWith("Interpreter.Vhdl", StringComparison.Ordinal) || ns == "Parser" || ns.StartsWith("Parser.", StringComparison.Ordinal));

    // A type's name without its generic arguments (IRelocatable`1, not IRelocatable`1[[…]]).
    private static string Name(Type t) => (t.IsGenericType ? t.GetGenericTypeDefinition() : t).FullName ?? t.Name;

    private static Type Outermost(Type t)
    {
        while (t.DeclaringType is not null) t = t.DeclaringType;
        return t;
    }

    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    // Every type a type names: base type, interfaces, members' signatures, method locals and IL tokens.
    private static IEnumerable<Type> Referenced(Type type, List<string> unresolved)
    {
        var found = new List<Type>();
        if (type.BaseType is { } b) found.Add(b);
        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(All).Select(f => f.FieldType));
        found.AddRange(type.GetProperties(All).Select(p => p.PropertyType));
        foreach (var m in type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)))
        {
            found.AddRange(m.GetParameters().Select(p => p.ParameterType));
            if (m is MethodInfo mi) found.Add(mi.ReturnType);
            if (m.GetMethodBody() is not { } body) continue;
            found.AddRange(body.LocalVariables.Select(l => l.LocalType));
            found.AddRange(Tokens(m, body.GetILAsByteArray() ?? [], unresolved));
        }
        return found.SelectMany(Unwrap);
    }

    private static IEnumerable<Type> Unwrap(Type t)
    {
        if (t.HasElementType) { foreach (var e in Unwrap(t.GetElementType()!)) yield return e; yield break; }
        if (t.IsGenericParameter) yield break;
        yield return t;
        if (t.IsGenericType) foreach (var a in t.GetGenericArguments().SelectMany(Unwrap)) yield return a;
    }

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => o.Value);

    // The types the type, method and field tokens of an IL body name.
    private static IEnumerable<Type> Tokens(MethodBase method, byte[] il, List<string> unresolved)
    {
        var typeArgs = method.DeclaringType is { IsGenericType: true } dt ? dt.GetGenericArguments() : null;
        var methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            short value = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
            i += il[i] == 0xFE ? 2 : 1;
            if (!OpCodesByValue.TryGetValue(value, out var op))
            {
                unresolved.Add($"{method.DeclaringType?.FullName}.{method.Name}: opcode 0x{value:X} at {i}");
                yield break;
            }
            switch (op.OperandType)
            {
                case OperandType.InlineType or OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok:
                    int token = BitConverter.ToInt32(il, i);
                    MemberInfo? member = null;
                    try { member = method.Module.ResolveMember(token, typeArgs, methodArgs); }
                    catch (Exception e) when (e is ArgumentException or BadImageFormatException or TypeLoadException)
                    { unresolved.Add($"{method.DeclaringType?.FullName}.{method.Name}: token 0x{token:X8} ({e.GetType().Name}: {e.Message})"); }
                    if (member is Type t) yield return t;
                    else if (member is FieldInfo f) { yield return f.DeclaringType!; yield return f.FieldType; }
                    else if (member is MethodBase mb)
                    {
                        yield return mb.DeclaringType!;
                        foreach (var p in mb.GetParameters()) yield return p.ParameterType;
                        if (mb is MethodInfo r) { yield return r.ReturnType; if (r.IsGenericMethod) foreach (var a in r.GetGenericArguments()) yield return a; }
                    }
                    i += 4;
                    break;
                case OperandType.InlineSwitch:
                    i += 4 + 4 * BitConverter.ToInt32(il, i);
                    break;
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar: i += 1; break;
                case OperandType.InlineVar: i += 2; break;
                case OperandType.InlineI8 or OperandType.InlineR: i += 8; break;
                default: i += 4; break;   // InlineBrTarget, InlineI, InlineSig, InlineString, ShortInlineR
            }
        }
    }
}
