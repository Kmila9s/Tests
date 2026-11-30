using Interpreter.Ir;
using Interpreter.Ir.Values;
using Interpreter.Models;
using Interpreter.Services;
using Parser.Models;
using static Parser.Models.Constants;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 C5 (temporary, removed with the old path in C8): every standard function over packed
/// arguments (<see cref="StandardFunctions.Apply"/>) gives what <c>EvaluateFunction</c> +
/// <c>Result</c> give over objects — the same value with the same CLR shape, type, type mark and
/// width, or the same exception — for arguments of every form a call holds (value objects of each
/// type, integer literals and literal text). Each failure names the call and both results.
/// </summary>
public class FunctionEquivalenceTests
{
    private static readonly Random Seeded = new(3255);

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
        foreach (object lit in new object[] { 0, 3, 8, -2, 40, "5", "-1", "0110", "\"1X0\"", "2.75", "abc", "(others=>'0')" })
            list.Add(lit);
        return list;
    }

    private static StandardFunctions.Arg Packed(object arg) => arg switch
    {
        Variable v => new(IrValues.Of(v.Value, OperandForm.Of(v).Kind, v.EnumLiterals), OperandForm.Of(v), v, null, true),
        int i => StandardFunctions.IntLiteral(i),
        string s => StandardFunctions.TextLiteral(s),
        _ => throw new ArgumentException($"no packed form for {arg.GetType().Name}"),
    };

    private static string Show(object a) => a is Variable v
        ? $"{v.Name}:{v.Type}[{v.Size}]{(v.TypeMark is { } m ? "/" + m : "")}='{v.Value}'({v.Value?.GetType().Name})"
        : $"{a.GetType().Name} {a}";

    private static void Check(List<string> problems, string name, object[] args)
    {
        string call = $"{name}({string.Join(", ", args.Select(Show))})";
        object? oldValue = null; Type? oldClr = null; DATATYPES oldType = default; string? oldMark = null; int oldSize = 0; string? oldError = null;
        try
        {
            var r = StandardFunctions.Result(name, StandardFunctions.EvaluateFunction(name, args, []), args);
            (oldValue, oldClr, oldType, oldMark, oldSize) = (r.Value, r.Value?.GetType(), r.Type, r.TypeMark, r.Size);
        }
        catch (Exception e) { oldError = $"{e.GetType().Name}: {e.Message}"; }

        object? boxed = null; OperandForm? form = null; string? newError = null;
        try
        {
            var packed = args.Select(Packed).ToArray();
            var value = StandardFunctions.Apply(name, packed, out var f);
            (boxed, form) = (Operator.Box(value, f), f);
        }
        catch (Exception e) { newError = $"{e.GetType().Name}: {e.Message}"; }

        if (oldError is not null || newError is not null)
        {
            if (oldError != newError) problems.Add($"{call}: old error [{oldError}], new error [{newError}]");
            return;
        }
        bool same = Equals(boxed, oldValue) && boxed?.GetType() == oldClr
                    && form!.Type == oldType && form.TypeMark == oldMark && form.Size == oldSize;
        if (!same)
            problems.Add($"{call}: old {oldType}[{oldSize}]{oldMark}='{oldValue}'({oldClr?.Name}), new {form!.Type}[{form.Size}]{form.TypeMark}='{boxed}'({boxed?.GetType().Name})");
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
    public void Every_standard_function_matches_the_evaluation_over_objects()
    {
        var problems = new List<string>();
        int checkedCount = 0;
        foreach (string name in Unary)
            foreach (var a in Arguments())
            {
                Check(problems, name, [a]);
                checkedCount++;
            }
        foreach (string name in Binary)
        {
            var args = Arguments();
            foreach (var a in args)
                foreach (var b in args)
                {
                    // A width or count beyond 64 is not a call anyone writes (and builds huge vectors).
                    if (!SmallCount(b)) continue;
                    // Keep the run bounded: integer-like second arguments always, vector ones one in four.
                    if (b is Variable { Type: DATATYPES.STD_LOGIC_VECTOR } && Seeded.Next(4) != 0) continue;
                    Check(problems, name, [a, b]);
                    checkedCount++;
                }
        }
        Assert.True(problems.Count == 0, $"{problems.Count} of {checkedCount} calls differ (first 25):\n" + string.Join('\n', problems.Take(25)));
    }
}
