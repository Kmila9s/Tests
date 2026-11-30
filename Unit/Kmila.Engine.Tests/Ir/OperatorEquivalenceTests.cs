using Interpreter.Ir;
using Interpreter.Ir.Values;
using Interpreter.Models;
using Interpreter.Services;
using Parser.Models;
using static Parser.Models.Constants;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 C (temporary, plan v325CD A9, removed in C8 once its table is a golden file): every
/// operator over packed values (<see cref="Operator.Apply(IrValue, OperandForm, IrValue, OperandForm, out OperandForm)"/>)
/// gives what the evaluator over <see cref="Variable"/> gives — the same value with the same CLR
/// shape, type, type mark and width, or the same exception — for operands of every form the engine
/// produces (logic values, vectors signed/unsigned/plain of 1–70 bits, integers as int, long and
/// text, enumeration literals, times, booleans as bool and as text, reals, strings and stubs).
/// Each failure names the operator, both operands and both results.
/// </summary>
public class OperatorEquivalenceTests
{
    private static readonly Random Seeded = new(3251);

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

    private static (object? Value, Type? Clr, DATATYPES Type, string? Mark, int Size, string? Error) Old(object[] postfix)
    {
        try
        {
            var r = IrExpr.EvaluateRpn(postfix, "test");
            return (r.Value, r.Value?.GetType(), r.Type, r.TypeMark, r.Size, null);
        }
        catch (Exception e) { return (null, null, default, null, 0, $"{e.GetType().Name}: {e.Message}"); }
    }

    private static string Show(Variable v) => $"{v.Name}:{v.Type}[{v.Size}]{(v.TypeMark is { } m ? "/" + m : "")}='{v.Value}'({v.Value?.GetType().Name})";

    private static IrValue Value(Variable v) => IrValues.Of(v.Value, OperandForm.Of(v).Kind, v.EnumLiterals);

    private static void Check(List<string> problems, string what, (object? Value, Type? Clr, DATATYPES Type, string? Mark, int Size, string? Error) old, Func<(IrValue, OperandForm)> now)
    {
        string? error = null;
        IrValue value = default;
        OperandForm? form = null;
        try { (value, form) = now(); }
        catch (Exception e) { error = $"{e.GetType().Name}: {e.Message}"; }
        if (old.Error is not null || error is not null)
        {
            if (old.Error != error) problems.Add($"{what}: old error [{old.Error}], new error [{error}]");
            return;
        }
        object? boxed = Operator.Box(value, form);
        bool same = Equals(boxed, old.Value) && boxed?.GetType() == old.Clr
                    && form!.Type == old.Type && form.TypeMark == old.Mark && form.Size == old.Size;
        // An old value that has no text of its own (a fresh object) reads back as its type name.
        if (!same && old.Value?.GetType() == typeof(object) && value.ToString() == "System.Object" && form!.Type == old.Type) same = true;
        if (!same)
            problems.Add($"{what}: old {old.Type}[{old.Size}]{old.Mark}='{old.Value}'({old.Clr?.Name}), new {form!.Type}[{form.Size}]{form.TypeMark}='{boxed}'({boxed?.GetType().Name})");
    }

    [Fact]
    public void Every_binary_operator_matches_the_evaluator_over_variables()
    {
        var problems = new List<string>();
        int checkedCount = 0;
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
                    var op = new Operator(symbol);
                    var lf = OperandForm.Of(l);
                    var rf = OperandForm.Of(r);
                    var old = Old([l, r, new Operator(symbol)]);
                    Check(problems, $"{Show(l)} {symbol} {Show(r)}", old, () =>
                    {
                        var v = op.Apply(Value(l), lf, Value(r), rf, out var form);
                        return (v, form);
                    });
                    checkedCount++;
                }
        }
        Assert.True(problems.Count == 0, $"{problems.Count} of {checkedCount} binary cases differ (first 25):\n" + string.Join('\n', problems.Take(25)));
    }

    [Fact]
    public void Every_unary_operator_matches_the_evaluator_over_variables()
    {
        var problems = new List<string>();
        var unary = new Func<Operator>[]
        {
            () => new Operator("not"), () => new Operator("abs"), () => new Operator("??"),
            () => new Operator("and").AsReduction(), () => new Operator("or").AsReduction(), () => new Operator("xor").AsReduction(),
            () => new Operator("nand").AsReduction(), () => new Operator("nor").AsReduction(), () => new Operator("xnor").AsReduction(),
        };
        int checkedCount = 0;
        foreach (var make in unary)
            foreach (var v in Operands())
            {
                var op = make();
                var vf = OperandForm.Of(v);
                var old = Old([v, make()]);
                Check(problems, $"{op.OperatorName}{(op.IsReduction ? "(reduce)" : "")} {Show(v)}", old, () =>
                {
                    var r = op.Apply(Value(v), vf, out var form);
                    return (r, form);
                });
                checkedCount++;
            }
        Assert.True(problems.Count == 0, $"{problems.Count} of {checkedCount} unary cases differ (first 25):\n" + string.Join('\n', problems.Take(25)));
    }
}
