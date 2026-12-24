using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Interpreter.Synthesis;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Semantics;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.3 N4: the width of an operator's result and the integer arithmetic constants fold with are the language's
/// (<see cref="IIrOperatorRules"/>, given by the load's <see cref="IrRuntime.Operators"/>), no longer fixed in the IR.
/// VHDL's are numeric_std's widths and VHDL's integer arithmetic, as synthesis and the lowering applied them before.
/// </summary>
public class OperatorRulesTests
{
    private static readonly IIrOperatorRules Vhdl = VhdlOperatorRules.Instance;

    private const IrTypeKind V = IrTypeKind.LogicVector, I = IrTypeKind.Integer, B = IrTypeKind.Logic;

    public static TheoryData<IrOp, int, IrTypeKind, int, IrTypeKind, int, string> Widths => new()
    {
        { IrOp.Eq, 8, V, 8, V, 1, "a comparison is one boolean" },
        { IrOp.Lt, 8, V, 0, V, 1, "a comparison is one boolean, operand width unknown" },
        { IrOp.MatchEq, 4, V, 4, V, 1, "a matching comparison is one std_ulogic" },
        { IrOp.Concat, 3, V, 5, V, 8, "a concatenation is as wide as its parts together" },
        { IrOp.Concat, 3, V, 0, V, 0, "a concatenation with a side of unknown width is unknown" },
        { IrOp.Mul, 4, V, 6, V, 10, "numeric_std '*' is the sum of the widths" },
        { IrOp.Mul, 4, V, 32, I, 8, "an integer operand of '*' counts as the vector's length" },
        { IrOp.Div, 8, V, 3, V, 8, "numeric_std '/' is the left width" },
        { IrOp.Mod, 8, V, 3, V, 3, "numeric_std 'mod' is the right width" },
        { IrOp.Rem, 32, I, 3, V, 3, "an integer left operand of 'rem' takes the vector's length" },
        { IrOp.Mul, 32, I, 32, I, 32, "two integers are the wider operand" },
        { IrOp.Add, 4, V, 6, V, 6, "'+' is the wider operand" },
        { IrOp.And, 1, B, 1, B, 1, "a logical operator is the wider operand" },
    };

    [Theory]
    [MemberData(nameof(Widths))]
    public void VHDL_result_widths_are_numeric_std_s(IrOp op, int lw, IrTypeKind lt, int rw, IrTypeKind rt, int expected, string why)
    {
        int actual = Vhdl.ResultWidth(op, lw, lt, rw, rt);
        Assert.True(actual == expected, $"{op} over {lw} bits ({lt}) and {rw} bits ({rt}): expected width {expected}, got {actual} ({why})");
    }

    public static TheoryData<IrOp, long, long, long?, string> Folds => new()
    {
        { IrOp.Add, 7, -9, -2, "integer '+'" },
        { IrOp.Div, -7, 2, -3, "'/' truncates toward zero" },
        { IrOp.Mod, -7, 3, 2, "'mod' takes the divisor's sign" },
        { IrOp.Rem, -7, 3, -1, "'rem' takes the dividend's sign" },
        { IrOp.Mod, 5, 0, null, "a zero divisor is not folded (the run-time error stays the simulator's)" },
        { IrOp.Div, 5, 0, null, "a zero divisor is not folded" },
        { IrOp.Pow, 2, 10, 1024, "'**'" },
        { IrOp.Pow, 2, 63, null, "an exponent beyond 62 is not folded" },
        { IrOp.Pow, 2, -1, null, "a negative exponent is not folded" },
        { IrOp.And, 1, 1, null, "a logical operator is not integer arithmetic" },
        { IrOp.Eq, 3, 3, null, "a comparison is not integer arithmetic" },
    };

    [Theory]
    [MemberData(nameof(Folds))]
    public void VHDL_folds_integers_by_VHDL_s_arithmetic(IrOp op, long left, long right, long? expected, string why)
    {
        long? actual = Vhdl.FoldInteger(op, left, right);
        Assert.True(actual == expected,
            $"{left} {op} {right}: expected {(expected?.ToString() ?? "not folded")}, got {(actual?.ToString() ?? "not folded")} ({why})");
    }

    [Fact]
    public void A_VHDL_load_gives_VHDL_s_operator_rules()
    {
        IrRuntime load = new DesignContext();
        Assert.True(ReferenceEquals(load.Operators, VhdlOperatorRules.Instance),
            $"a VHDL load's operator rules are {load.Operators.GetType().FullName}, expected {typeof(VhdlOperatorRules).FullName}");
    }

    [Fact]
    public void A_synthesis_context_without_operator_rules_says_who_sets_them()
    {
        var ctx = new SynthesisContext("unit", IrNames.CaseInsensitive);
        var e = Assert.Throws<InvalidOperationException>(() => ctx.Operators);
        Assert.True(e.Message.Contains("\"unit\"", StringComparison.Ordinal) && e.Message.Contains("Synthesizer", StringComparison.Ordinal),
            $"the error names neither the unit nor who sets the rules: {e.Message}");
    }
}
