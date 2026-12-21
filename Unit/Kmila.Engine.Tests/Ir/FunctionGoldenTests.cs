using Interpreter.Ir;
using Interpreter.Ir.Values;
using Parser.Models;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;
using static Parser.Models.Constants;
using Interpreter.Vhdl.Lowering;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 C8: every standard function over packed arguments (<see cref="StandardFunctions.Apply"/>)
/// gives the result recorded in <c>Fixtures/EvaluatorGolden/functions.tsv.gz</c> — written while
/// <c>EvaluateFunction</c> + <c>Result</c> over objects gave the identical result (the C5
/// equivalence, 53 292 calls) — for arguments of every form a call holds. Each failure names the
/// call and both results.
/// </summary>
public class FunctionGoldenTests
{
    private static Random Seeded = new(3255);   // reset by the test: its rows do not depend on test order

    private static readonly string[] Unary =
        ["to_integer", "conv_integer", "clog2", "floor", "ceil", "round", "sqrt", "to_x01", "to_x01z", "to_ux01",
         "to_stdulogic", "to_stdlogicvector", "to_stdulogicvector", "to_bit", "to_bitvector", "to_01", "is_x",
         "unsigned", "signed", "std_logic_vector", "to_unsigned", "no_such_function"];

    private static readonly string[] Binary =
        ["resize", "shift_left", "shift_right", "rotate_left", "rotate_right", "to_unsigned", "to_signed", "conv_unsigned",
         "conv_signed", "unsigned", "signed", "conv_std_logic_vector", "std_logic_vector", "shl", "shr", "ext", "sxt", "std_match"];

    private static string Bits(int width, string alphabet) =>
        new([.. Enumerable.Range(0, width).Select(_ => alphabet[Seeded.Next(alphabet.Length)])]);

    private static Variable V(string name, object value, DATATYPES type, int size = 0, string? mark = null) =>
        new(name, value, type, size) { TypeMark = mark };

    /// <summary>Arguments of every form, a fresh set per call (random values, seeded).</summary>
    private static List<object> Arguments()
    {
        var list = new List<object>();
        foreach (char c in "01UXZ-HL") list.Add(V("s", c.ToString(), DATATYPES.STD_LOGIC));
        foreach (int w in new[] { 1, 4, 8, 33, 70 })
            foreach (var mark in new string?[] { null, "unsigned", "signed", "std_logic_vector" })
            {
                list.Add(V($"v{w}", Bits(w, "01"), DATATYPES.STD_LOGIC_VECTOR, w, mark));
                list.Add(V($"m{w}", Bits(w, "01UXZ"), DATATYPES.STD_LOGIC_VECTOR, w, mark));
            }
        list.Add(V("lit", "\"0101\"", DATATYPES.STD_LOGIC_VECTOR));
        foreach (object n in new object[] { 0, 3, -7, 255, 9, int.MaxValue, 5L, -40L, "12", "-3", 2.5, "1.5" })
            list.Add(V("i", n, DATATYPES.INTEGER));
        list.Add(V("nat", 4, DATATYPES.NATURAL));
        list.Add(V("t", 1_500_000L, DATATYPES.INTEGER, mark: PhysicalTime.TypeMark));
        list.Add(V("b", true, DATATYPES.BOOLEAN));
        list.Add(V("bs", "False", DATATYPES.BOOLEAN));
        list.Add(V("st", "IDLE", DATATYPES.INTEGER));
        list.Add(V("str", "\"ab\"", DATATYPES.STRING));
        foreach (object lit in new object[] { 0, 3, 8, -2, 40, "5", "-1", "0110", "\"1X0\"", "2.75", "abc" })
            list.Add(lit);
        list.Add(QualifiedAggregate());
        return list;
    }

    // An `(others => '0')` argument as VHDL writes it (G151, v3.2.7 C6; rule 33): a bare `(others => '0')` has no index
    // range in an argument (GHDL rejects it), so the valid form is qualified, `unsigned'(3 downto 0 => '0')` — taken
    // here as the compiler gives it, not as text (the text `(others=>'0')` was the parser's internal marker, gone in C6).
    private static Variable QualifiedAggregate()
    {
        const string text = "unsigned'(3 downto 0 => '0')";
        var expr = ExpressionCompiler.Compile(text, EngineFixture.Scope());
        return expr.Postfix is [Aggregate aggregate]
            ? aggregate.Evaluate(Ctx)
            : throw new Xunit.Sdk.XunitException($"{text} must compile to one aggregate operand; it compiled to [{string.Join(", ", expr.Postfix.Select(p => p.GetType().Name))}]");
    }

    // The evaluation the functions run in: outside any run, permissive (v3.2.7 C3a: passed explicitly).
    private static EvalContext Ctx => EngineFixture.Evaluation();

    private static StandardFunctions.Arg Packed(object arg) => arg switch
    {
        Variable v => new(IrValues.Of(v.Value, OperandForm.Of(Ctx, v).Kind, v.EnumLiterals), OperandForm.Of(Ctx, v), v, null, true),
        int i => StandardFunctions.IntLiteral(i),
        string s => StandardFunctions.TextLiteral(s),
        _ => throw new ArgumentException($"no packed form for {arg.GetType().Name}"),
    };

    private static string Show(object a) => a is Variable v
        ? $"{v.Name}:{v.Type}[{v.Size}]{(v.TypeMark is { } m ? "/" + m : "")}='{v.Value}'({v.Value?.GetType().Name})"
        : $"{a.GetType().Name} {a}";

    private static List<(string, string)> Rows = [];

    private static void Check(string name, object[] args)
    {
        string call = $"{name}({string.Join(", ", args.Select(Show))})";
        object? boxed = null; OperandForm? form = null; string? error = null;
        try
        {
            var value = StandardFunctions.Apply(Ctx, name, args.Select(Packed).ToArray(), out var f);
            (boxed, form) = (Operator.Box(value, f), f);
        }
        catch (Exception e) { error = $"{e.GetType().Name}: {e.Message}"; }
        Rows.Add((call, error ?? $"{form!.Type}[{form.Size}]{form.TypeMark}='{boxed}'({boxed?.GetType().Name})"));
    }

    // True when the argument read as a count (an integer, or a vector read unsigned) is at most 64.
    private static bool SmallCount(object b) => b switch
    {
        int n => n <= 64,
        string s => !long.TryParse(s, out long l) || l <= 64,
        Variable { Value: int n } => n <= 64,
        Variable { Value: long } => false,
        Variable { Type: DATATYPES.STD_LOGIC_VECTOR } v => v.Size is > 0 and <= 6 || v.Size == 0,
        Variable { Type: DATATYPES.STD_LOGIC } => true,
        Variable v => !long.TryParse(v.Value?.ToString(), out long l2) || l2 <= 64,
        _ => true,
    };

    [Fact]
    public void Every_standard_function_gives_its_golden_result()
    {
        Seeded = new(3255);
        Rows = [];
        foreach (string name in Unary)
            foreach (var a in Arguments())
            {
                Check(name, [a]);
            }
        foreach (string name in Binary)
        {
            var args = Arguments();
            foreach (var a in args)
                foreach (var b in args)
                {
                    // A width or count beyond 64 is not a call anyone writes (and builds huge vectors).
                    if (!SmallCount(b)) continue;
                    // Keep the run bounded: integer-like second arguments always, vector ones one in four. The qualified
                    // aggregate takes the place of the literal it replaced (always, without a draw), so the seeded
                    // sequence — and every other row — stays as it was.
                    if (b is Variable { Type: DATATYPES.STD_LOGIC_VECTOR } v && !ReferenceEquals(v, args[^1]) && Seeded.Next(4) != 0) continue;
                    Check(name, [a, b]);
                    }
        }
        EvaluatorGolden.Verify("functions.tsv.gz", [.. Rows]);
    }
}
