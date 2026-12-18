using Interpreter.Ir;
using Interpreter.Ir.Values;
using Parser.Models;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;
using static Parser.Models.Constants;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 C8: every operator over packed values
/// (<see cref="Operator.Apply(EvalContext, IrValue, OperandForm, IrValue, OperandForm, out OperandForm)"/>) gives the
/// result recorded in <c>Fixtures/EvaluatorGolden/operators-*.tsv.gz</c> — written while the
/// evaluator over <see cref="Variable"/> still existed and gave the identical result (the A9
/// equivalence, 59 883 binary and 612 unary cases) — for operands of every form the engine
/// produces. Each failure names the operator, both operands, and both results.
/// </summary>
public class OperatorGoldenTests
{
    // The result arithmetic of an operator compiled in a load with no `use` clause (v3.2.7 C3: given, not read from an ambient load).
    private const global::Parser.Models.Signedness EmptyLoadArith = global::Parser.Models.Signedness.Unsigned;

    private static Random Seeded = new(3251);   // reset by each test: its rows do not depend on test order

    private static readonly string[] Binary =
        ["and", "or", "xor", "nand", "nor", "xnor", "=", "/=", "<", "<=", ">", ">=", "+", "-", "*", "/", "mod", "rem", "**", "&",
         "sll", "srl", "sla", "sra", "rol", "ror", "?=", "?/="];

    private static string Bits(int width, string alphabet) =>
        new([.. Enumerable.Range(0, width).Select(_ => alphabet[Seeded.Next(alphabet.Length)])]);

    private static Variable V(string name, object value, DATATYPES type, int size = 0, string? mark = null, bool stub = false)
    {
        var v = new Variable(name, value, type, size) { TypeMark = mark, IsStub = stub };
        return v;
    }

    /// <summary>Operands of every form, a fresh set per call (values are random but seeded).</summary>
    private static List<Variable> Operands()
    {
        var list = new List<Variable>();
        foreach (char c in StdLogic.Values) list.Add(V("s", c.ToString(), DATATYPES.STD_LOGIC));
        list.Add(V("q", "'1'", DATATYPES.STD_LOGIC));
        list.Add(V("bt", "1", DATATYPES.BIT));
        foreach (int w in new[] { 1, 4, 8, 33, 70 })
            foreach (var mark in new string?[] { null, "unsigned", "signed" })
            {
                list.Add(V($"v{w}", Bits(w, "01"), DATATYPES.STD_LOGIC_VECTOR, w, mark));
                list.Add(V($"m{w}", Bits(w, StdLogic.Values), DATATYPES.STD_LOGIC_VECTOR, w, mark));
            }
        list.Add(V("lit", "\"0101\"", DATATYPES.STD_LOGIC_VECTOR));
        list.Add(V("z4", "0101", DATATYPES.STD_LOGIC_VECTOR, 0));
        foreach (object n in new object[] { 0, 3, -7, 255, int.MaxValue, 5L, -40L, "12", "-3", "0" })
            list.Add(V("i", n, DATATYPES.INTEGER));
        list.Add(V("nat", 2, DATATYPES.NATURAL));
        list.Add(V("real", 2.5, DATATYPES.NATURAL));
        list.Add(V("realtext", "1.5", DATATYPES.NATURAL));
        list.Add(V("t", 1_500_000L, DATATYPES.INTEGER, mark: PhysicalTime.TypeMark));
        list.Add(V("t2", 20_000_000L, DATATYPES.INTEGER, mark: PhysicalTime.TypeMark));
        list.Add(V("st", "IDLE", DATATYPES.INTEGER));
        list.Add(V("st2", "RUN", DATATYPES.INTEGER));
        list.Add(V("b", true, DATATYPES.BOOLEAN));
        list.Add(V("b2", false, DATATYPES.BOOLEAN));
        list.Add(V("bs", "false", DATATYPES.BOOLEAN));
        list.Add(V("bT", "True", DATATYPES.BOOLEAN));
        list.Add(V("str", "\"ab\"", DATATYPES.STRING));
        list.Add(V("ch", "'c'", DATATYPES.CHARACTER));
        list.Add(V("stub", "00000000", DATATYPES.STD_LOGIC_VECTOR, 8, stub: true));
        list.Add(V("unk", "x", DATATYPES.UNKNOWN));
        return list;
    }

    private static string Show(Variable v) => $"{v.Name}:{v.Type}[{v.Size}]{(v.TypeMark is { } m ? "/" + m : "")}='{v.Value}'({v.Value?.GetType().Name})";

    // The evaluation the operators run in: outside any run, permissive (v3.2.7 C3a: passed explicitly).
    private static EvalContext Ctx => EngineFixture.Evaluation();

    private static IrValue Value(Variable v) => IrValues.Of(v.Value, OperandForm.Of(Ctx, v).Kind, v.EnumLiterals);

    // The rows of the running test (xUnit runs one class's tests one at a time).
    private static List<(string, string)> Rows = [];

    private static void Check(string what, Func<(IrValue, OperandForm)> now)
    {
        string? error = null;
        IrValue value = default;
        OperandForm? form = null;
        try { (value, form) = now(); }
        catch (Exception e) { error = $"{e.GetType().Name}: {e.Message}"; }
        object? boxed = error is null ? Operator.Box(value, form) : null;
        Rows.Add((what, error ?? $"{form!.Type}[{form.Size}]{form.TypeMark}='{boxed}'({boxed?.GetType().Name})"));
    }

    [Fact]
    public void Every_binary_operator_gives_its_golden_result()
    {
        Seeded = new(3251);
        Rows = [];
        foreach (string symbol in Binary)
        {
            var operands = Operands();
            foreach (var l in operands)
                foreach (var r in operands)
                {
                    // Keep the run bounded: same-type pairs always, mixed pairs one in four.
                    if (Seeded.Next(4) != 0 && l.Type != r.Type) continue;
                    // A power needs a small exponent (a 70-bit one is astronomic in either evaluator).
                    if (symbol == "**" && !(r.Type is DATATYPES.INTEGER or DATATYPES.NATURAL && r.Value is int e && e is >= 0 and <= 8)) continue;
                    var op = new Operator(symbol, EmptyLoadArith);
                    var lf = OperandForm.Of(Ctx, l);
                    var rf = OperandForm.Of(Ctx, r);
                    Check($"{Show(l)} {symbol} {Show(r)}", () =>
                    {
                        var v = op.Apply(Ctx, Value(l), lf, Value(r), rf, out var form);
                        return (v, form);
                    });
                }
        }
        EvaluatorGolden.Verify("operators-binary.tsv.gz", [.. Rows]);
    }

    [Fact]
    public void Every_unary_operator_gives_its_golden_result()
    {
        Seeded = new(3251);
        Rows = [];
        var unary = new Func<Operator>[]
        {
            () => new Operator("not", EmptyLoadArith), () => new Operator("abs", EmptyLoadArith), () => new Operator("??", EmptyLoadArith),
            () => new Operator("and", EmptyLoadArith).AsReduction(), () => new Operator("or", EmptyLoadArith).AsReduction(), () => new Operator("xor", EmptyLoadArith).AsReduction(),
            () => new Operator("nand", EmptyLoadArith).AsReduction(), () => new Operator("nor", EmptyLoadArith).AsReduction(), () => new Operator("xnor", EmptyLoadArith).AsReduction(),
        };
        foreach (var make in unary)
            foreach (var v in Operands())
            {
                var op = make();
                var vf = OperandForm.Of(Ctx, v);
                Check($"{op.OperatorName}{(op.IsReduction ? "(reduce)" : "")} {Show(v)}", () =>
                {
                    var r = op.Apply(Ctx, Value(v), vf, out var form);
                    return (r, form);
                });
            }
        EvaluatorGolden.Verify("operators-unary.tsv.gz", [.. Rows]);
    }
}
