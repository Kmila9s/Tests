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
        "Interpreter.Engine.DeltaCycleEngine → Interpreter.Vhdl.Models.PhysicalTime",
        "Interpreter.Engine.Execution.CallFrame → Interpreter.Vhdl.Models.Activation",
        "Interpreter.Engine.Execution.Executor → Interpreter.Vhdl.Models.Activation",
        "Interpreter.Engine.Execution.Executor → Interpreter.Vhdl.Models.FunctionDefinition",
        "Interpreter.Engine.Execution.Executor → Interpreter.Vhdl.Models.SubprogramBody",
        "Interpreter.Engine.Execution.Executor → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Engine.Execution.Executor → Parser.Models.ParserException",
        "Interpreter.Engine.InitialValueSeeder → Interpreter.Vhdl.Analysis.DesignContext",
        "Interpreter.Engine.InitialValueSeeder → Interpreter.Vhdl.Models.TextioFiles",
        "Interpreter.Engine.InitialValueSeeder → Parser.Models.Constants",
        "Interpreter.Engine.InitialValueSeeder → Parser.Models.RecordLayout",
        "Interpreter.Engine.InitialValueSeeder → Parser.Models.Variable",
        "Interpreter.Engine.Models.InternalRunException → Parser.Models.IRelocatable`1",
        "Interpreter.Engine.Models.InternalRunException → Parser.Models.ISourcePosition",
        "Interpreter.Engine.Models.RunMessage → Interpreter.Vhdl.Analysis.ElaborationLineMap",
        "Interpreter.Engine.Models.RunMessage → Interpreter.Vhdl.Models.PhysicalTime",
        "Interpreter.Engine.Models.RunMessage → Parser.Models.ParserException",
        "Interpreter.Engine.Models.SimulationRuntimeException → Parser.Models.IRelocatable`1",
        "Interpreter.Engine.Models.SimulationRuntimeException → Parser.Models.ISourcePosition",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Analysis.AnalysisScope",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.FunctionDefinition",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.ParameterDefinition",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.ParameterMode",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.SubprogramBody",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Models.ValuePath",
        "Interpreter.Engine.ProcessDrivers → Interpreter.Vhdl.Readers.ProcedureCallStatement",
        "Interpreter.Engine.ProcessDrivers → Parser.Models.Variable",
        "Interpreter.Engine.SignalAttributeHandler → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Engine.SignalAttributeHandler → Interpreter.Vhdl.Semantics.Operator",
        "Interpreter.Engine.SignalAttributeHandler → Parser.Models.Variable",
        "Interpreter.Engine.SignalHistory → Interpreter.Vhdl.Models.FieldCodec",
        "Interpreter.Engine.SignalHistory → Parser.Models.FieldKind",
        "Interpreter.Engine.SignalHistory → Parser.Models.FieldSlot",
        "Interpreter.Engine.SignalHistory → Parser.Models.RecordLayout",
        "Interpreter.Engine.SimulationContext → Interpreter.Vhdl.Models.TextioFiles",
        "Interpreter.Engine.SimulationContext → Parser.Models.Variable",
        "Interpreter.Engine.SimulationRunner → Interpreter.Vhdl.Analysis.ElaborationLineMap",
        "Interpreter.Ir.DesignCells → Parser.Models.Variable",
        "Interpreter.Ir.IrBind → Interpreter.Vhdl.Lowering.VhdlTypes",
        "Interpreter.Ir.IrBind → Interpreter.Vhdl.Readers.ForLoopStructure",
        "Interpreter.Ir.IrBind → Parser.Models.Variable",
        "Interpreter.Ir.IrDesign → Interpreter.Vhdl.Analysis.DesignContext",
        "Interpreter.Ir.IrDesign → Interpreter.Vhdl.Analysis.ElaborationLineMap",
        "Interpreter.Ir.IrDesign → Parser.Services.ParseProfile",
        "Interpreter.Ir.IrDesign → Parser.Services.ParserContext",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Analysis.DesignContext",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Analysis.ExpressionCompiler",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Analysis.PackageRegistry",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Lowering.VhdlExpressionLowering",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Models.DeferredFunction",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Models.IDeferredOperand",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Models.Truth",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Readers.ShuntingYard",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Semantics.Operator",
        "Interpreter.Ir.IrExpr → Interpreter.Vhdl.Semantics.ResultObject",
        "Interpreter.Ir.IrExpr → Parser.Models.Constants",
        "Interpreter.Ir.IrExpr → Parser.Models.Signedness",
        "Interpreter.Ir.IrExpr → Parser.Models.Variable",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Analysis.AnalysisScope",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Analysis.ComponentInstance",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Analysis.ExpressionCompiler",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.IrInstance → Interpreter.Vhdl.Models.ValuePath",
        "Interpreter.Ir.IrInstance → Parser.Models.ParserException",
        "Interpreter.Ir.IrInstance → Parser.Models.Variable",
        "Interpreter.Ir.IrInstance → Parser.Models.VhdlText",
        "Interpreter.Ir.IrPath → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.Aggregate",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.DeferredAttribute",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.DeferredFunction",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.DeferredIndex",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.DeferredUserFunction",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.DynamicIndex",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.FieldRead",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.ImplicitSignal",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.IndexValue",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.NowOperand",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.ObjectAliases",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.TypeAttribute",
        "Interpreter.Ir.IrReads → Interpreter.Vhdl.Models.ValuePath",
        "Interpreter.Ir.IrReads → Parser.Models.Variable",
        "Interpreter.Ir.IrScope → Parser.Models.Variable",
        "Interpreter.Ir.IrSignal → Parser.Models.RecordLayout",
        "Interpreter.Ir.IrTarget → Interpreter.Vhdl.Analysis.AnalysisScope",
        "Interpreter.Ir.IrTarget → Interpreter.Vhdl.Models.AggregateTarget",
        "Interpreter.Ir.IrTarget → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.IrValues → Interpreter.Vhdl.Lowering.VhdlTypes",
        "Interpreter.Ir.IrValues → Parser.Models.Variable",
        "Interpreter.Ir.SignalStore → Interpreter.Vhdl.Lowering.VhdlTypes",
        "Interpreter.Ir.SignalStore → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.SignalStore → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.SignalStore → Interpreter.Vhdl.Semantics.Operator",
        "Interpreter.Ir.SignalStore → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.AssertStatement",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.EndSimulationStatement",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.ISimpleStatement",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.NullStatement",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.ReportStatement",
        "Interpreter.Ir.Statements.IrAction → Interpreter.Vhdl.Readers.TextioCall",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Models.AssignmentTarget",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Models.CompiledChoice",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Readers.ConditionalAssignment",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Readers.ConditionalBranch",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Readers.IAssignment",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Readers.SelectedAssignment",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Readers.SelectionChoice",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.Statements.IrAssign → Interpreter.Vhdl.Semantics.Operation",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Lowering.VhdlTypes",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Lowering.VhdlWaitRules",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Lowering.WaitSite",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Models.Activation",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Models.FunctionDefinition",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Models.ParameterDefinition",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Models.ParameterMode",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Models.SubprogramBody",
        "Interpreter.Ir.Statements.IrCall → Interpreter.Vhdl.Readers.ProcedureCallStatement",
        "Interpreter.Ir.Statements.IrCall → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Models.CaseChoice",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Models.CompiledChoice",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Readers.CaseStructure",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Readers.CaseWhenBranch",
        "Interpreter.Ir.Statements.IrCase → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.Statements.IrCase → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrLoop → Interpreter.Vhdl.Lowering.VhdlExpressionTree",
        "Interpreter.Ir.Statements.IrLoop → Interpreter.Vhdl.Readers.ForLoopStructure",
        "Interpreter.Ir.Statements.IrLoop → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrReturn → Interpreter.Vhdl.Models.DeferredUserFunction",
        "Interpreter.Ir.Statements.IrReturn → Interpreter.Vhdl.Semantics.Operator",
        "Interpreter.Ir.Statements.IrReturn → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Models.Activation",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Models.PhysicalTime",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Models.SubprogramBody",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Models.TimeExpr",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Readers.SensitivityPart",
        "Interpreter.Ir.Statements.IrWait → Interpreter.Vhdl.Readers.WaitForStatement",
        "Interpreter.Ir.Statements.IrWait → Parser.Models.Variable",
        "Interpreter.Ir.Statements.IrWrite → Interpreter.Vhdl.Models.Waveform",
        "Interpreter.Ir.Statements.IrWrite → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.Statements.IrWrite → Interpreter.Vhdl.Semantics.Operation",
        "Interpreter.Ir.Statements.IrWrite → Parser.Models.Constants",
        "Interpreter.Ir.Statements.IrWrite → Parser.Models.Variable",
        "Interpreter.Ir.StoreCell → Interpreter.Vhdl.Semantics.OperandForm",
        "Interpreter.Ir.StoreCell → Interpreter.Vhdl.Semantics.Operator",
        "Interpreter.Ir.Values.EvalContext → Interpreter.Vhdl.Analysis.DesignContext",
        "Interpreter.Ir.Values.EvalContext → Interpreter.Vhdl.Models.Activation",
        "Interpreter.Ir.Values.EvalContext → Interpreter.Vhdl.Models.SubprogramBody",
        "Interpreter.Ir.Values.EvalContext → Parser.Models.Variable",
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
