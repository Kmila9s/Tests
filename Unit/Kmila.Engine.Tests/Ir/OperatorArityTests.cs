using Xunit;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// <see cref="Operator.IsUnary"/> is the one arity rule (v3.2.4 D1). It must classify every
/// operator exactly like the evaluator's former inline test did, or expressions would reduce
/// with the wrong operand count.
/// </summary>
public class OperatorArityTests
{
    // The result arithmetic of an operator compiled in a load with no `use` clause (v3.2.7 C3: given, not read from an ambient load).
    private const global::Parser.Models.Signedness EmptyLoadArith = global::Parser.Models.Signedness.Unsigned;

    private static readonly string[] Names =
    [
        "and", "or", "nand", "nor", "xor", "xnor", "not", "abs", "??",
        "sll", "srl", "sla", "sra", "rol", "ror", "?=", "?/=",
        "+", "-", "*", "/", "**", "mod", "rem",
        "=", "/=", "<", "<=", ">", ">=", "&", "(", ")",
    ];

    // The predicate the evaluator used before D1 (IrExpr.EvaluateRpn, v3.2.3).
    private static bool OldRule(Operator op) =>
        op.OperatorType == global::Parser.Models.Constants.OperatorType.LOGIC_OPERATION &&
        op.Precedence is PrecedencesLogicOperators &&
        (PrecedencesLogicOperators)op.Precedence == PrecedencesLogicOperators.NOT;

    public static TheoryData<string> AllNames() => [.. Names];

    [Theory]
    [MemberData(nameof(AllNames))]
    public void IsUnary_matches_the_former_evaluator_rule(string name)
    {
        var op = new Operator(name, EmptyLoadArith);
        Assert.True(OldRule(op) == op.IsUnary,
            $"operator '{name}' ({op.OperatorType}, precedence {op.Precedence}): old rule says unary={OldRule(op)}, IsUnary={op.IsUnary}");
    }

    [Theory]
    [InlineData("and")]
    [InlineData("or")]
    [InlineData("xor")]
    public void A_reduction_is_unary(string name)
    {
        var op = new Operator(name, EmptyLoadArith).AsReduction();
        Assert.True(op.IsUnary, $"reduction '{name}' must take one operand (precedence {op.Precedence})");
    }

    [Theory]
    [InlineData("not", true)]
    [InlineData("abs", true)]
    [InlineData("??", true)]
    [InlineData("and", false)]
    [InlineData("**", false)]
    [InlineData("-", false)]
    public void Known_operators_have_their_arity(string name, bool unary)
    {
        var op = new Operator(name, EmptyLoadArith);
        Assert.True(unary == op.IsUnary, $"operator '{name}': expected unary={unary}, got {op.IsUnary}");
    }
}
