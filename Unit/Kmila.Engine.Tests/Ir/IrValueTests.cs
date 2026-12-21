using System.Numerics;
using Interpreter.Ir;
using Parser.Models;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Models;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 B: the packed value types. <see cref="LogicVector"/> (two planes + a table for the weak
/// values) reads back to the exact text, compares by value and agrees with the text functions it
/// replaces (StdLogic tables, the integer conversions); <see cref="IrValue"/> writes every kind as
/// the boxed values were written. Each failure names the case, the expected and the actual value.
/// </summary>
public class IrValueTests
{
    private static readonly Random Seeded = new(3250);

    private static string RandomBits(int width, string alphabet = StdLogic.Values) =>
        new([.. Enumerable.Range(0, width).Select(_ => alphabet[Seeded.Next(alphabet.Length)])]);

    [Fact]
    public void A_vector_reads_back_to_its_exact_text()
    {
        foreach (int width in new[] { 1, 2, 7, 63, 64, 65, 128, 130 })
            for (int n = 0; n < 40; n++)
            {
                string text = RandomBits(width, n % 2 == 0 ? StdLogic.Values : "01XZ");
                var v = LogicVector.Parse(text);
                Assert.True(v.ToString() == text, $"width {width}: '{text}' read back as '{v}'");
                Assert.True(v.Width == width, $"'{text}': width {v.Width}, expected {width}");
                for (int k = 0; k < width; k++)
                    Assert.True(v.At(k) == text[width - 1 - k], $"'{text}': element {k} is '{v.At(k)}', expected '{text[width - 1 - k]}'");
            }
    }

    [Theory]
    [InlineData("")]
    [InlineData("01a")]
    [InlineData("u01")]   // lower case is not normalized: the text must read back exactly
    [InlineData("1 0")]
    public void A_text_that_is_not_a_vector_is_rejected(string text)
    {
        Assert.False(LogicVector.TryParse(text, out _), $"'{text}' should not parse as a std_logic vector");
        if (text.Length > 0)
        {
            var e = Assert.Throws<FormatException>(() => LogicVector.Parse(text));
            Assert.True(e.Message.Contains(text, StringComparison.Ordinal), $"the error should name the text '{text}': {e.Message}");
        }
    }

    [Fact]
    public void Vectors_compare_and_hash_by_value()
    {
        foreach (string text in new[] { "0", "1", "U", "01XZ", "UUUU0000", "LH-W", RandomBits(100), RandomBits(64, "01") })
        {
            var a = LogicVector.Parse(text);
            var b = LogicVector.Parse(new string(text.ToCharArray()));
            Assert.True(a.Equals(b) && a.GetHashCode() == b.GetHashCode(), $"'{text}': two parses differ (equal {a.Equals(b)}, hashes {a.GetHashCode()} / {b.GetHashCode()})");
        }
        Assert.False(LogicVector.Parse("0101").Equals(LogicVector.Parse("0100")), "'0101' equals '0100'");
        Assert.False(LogicVector.Parse("0101").Equals(LogicVector.Parse("00101")), "'0101' equals '00101' (different widths)");
        Assert.False(LogicVector.Parse("X").Equals(LogicVector.Parse("U")), "'X' equals 'U'");
        Assert.False(LogicVector.Parse("X").Equals(LogicVector.Parse("W")), "'X' equals 'W' (the planes read W as X; the table must decide)");
    }

    [Fact]
    public void The_weak_value_table_is_kept_only_while_a_weak_value_is_present()
    {
        var withU = LogicVector.Parse("U01");
        var after = LogicVector.Zip(withU, LogicVector.Parse("011"), StdLogic.Or);   // U or 0 = U, 0 or 1 = 1, 1 or 1 = 1
        Assert.True(after.ToString() == "U11", $"'U01' or '011' = '{after}', expected 'U11'");
        var resolved = LogicVector.Zip(LogicVector.Parse("U01"), LogicVector.Parse("001"), StdLogic.And);   // U and 0 = 0
        Assert.True(resolved.ToString() == "001", $"'U01' and '001' = '{resolved}', expected '001'");
        Assert.True(resolved.IsBinary, $"'{resolved}' has no weak value and no metavalue: it should be binary (table dropped)");
        Assert.True(resolved.Equals(LogicVector.Parse("001")), $"'{resolved}' (from a weak vector) should equal a fresh '001'");
        Assert.False(withU.IsBinary, "'U01' is not binary");
    }

    [Fact]
    public void Element_wise_operations_match_the_IEEE_1164_tables()
    {
        foreach (var (name, op) in new (string, Func<char, char, char>)[] { ("and", StdLogic.And), ("or", StdLogic.Or), ("xor", StdLogic.Xor), ("resolve", StdLogic.Resolve), ("?=", StdLogic.MatchEq) })
        {
            foreach (char a in StdLogic.Values)
                foreach (char b in StdLogic.Values)
                {
                    string got = LogicVector.Zip(LogicVector.Parse(a.ToString()), LogicVector.Parse(b.ToString()), op).ToString();
                    string expected = op(a, b).ToString();
                    Assert.True(got == expected, $"'{a}' {name} '{b}' = '{got}', the table gives '{expected}'");
                }
            for (int n = 0; n < 50; n++)
            {
                string x = RandomBits(70), y = RandomBits(70);
                string got = LogicVector.Zip(LogicVector.Parse(x), LogicVector.Parse(y), op).ToString();
                string expected = StdLogic.Vector(op, x, y);
                Assert.True(got == expected, $"'{x}' {name} '{y}' = '{got}', expected '{expected}'");
            }
        }
        for (int n = 0; n < 50; n++)
        {
            string x = RandomBits(90);
            string got = LogicVector.Parse(x).Map(StdLogic.Not).ToString();
            Assert.True(got == StdLogic.Not(x), $"not '{x}' = '{got}', expected '{StdLogic.Not(x)}'");
        }
    }

    [Fact]
    public void A_zip_of_different_widths_says_both_widths()
    {
        var e = Assert.Throws<ArgumentException>(() => LogicVector.Zip(LogicVector.Parse("01"), LogicVector.Parse("011"), StdLogic.And));
        Assert.True(e.Message.Contains('2') && e.Message.Contains('3'), $"the error should give both widths (2 and 3): {e.Message}");
    }

    [Fact]
    public void Integer_conversions_agree_with_the_text_functions()
    {
        foreach (var signedness in new[] { Signedness.Unsigned, Signedness.Signed })
            foreach (int width in new[] { 1, 5, 31, 62, 63, 64, 65, 100 })
                for (int n = 0; n < 30; n++)
                {
                    string text = RandomBits(width, n % 3 == 0 ? "01LH" : n % 3 == 1 ? "01" : "01XU");
                    bool signed = signedness == Signedness.Signed;
                    bool okText = LogicVector.TryToInteger(text, signed, out var fromText);
                    bool okPacked = LogicVector.Parse(text).TryToInteger(signed, out var fromPacked);
                    Assert.True(okText == okPacked && (!okText || fromText == fromPacked),
                        $"'{text}' {signedness}: text gives ({okText}, {fromText}), packed gives ({okPacked}, {fromPacked})");
                }
        foreach (var value in new BigInteger[] { 0, 1, -1, 5, -6, 255, -129, long.MaxValue, long.MinValue, BigInteger.Pow(2, 70) + 3, -BigInteger.Pow(2, 70) })
            foreach (int width in new[] { 1, 4, 8, 63, 64, 65, 80 })
            {
                string expected = LogicVector.FromInteger(value, width);
                string got = LogicVector.OfInteger(value, width).ToString();
                Assert.True(got == expected, $"{value} in {width} bits: packed '{got}', text '{expected}'");
            }
    }

    [Fact]
    public void Each_value_kind_writes_the_text_of_the_boxed_value()
    {
        var literals = new[] { "idle", "run", "done" };
        var cases = new (IrValue Value, object Boxed)[]
        {
            (IrValue.Logic('1'), "1"),
            (IrValue.Logic('U'), "U"),
            (IrValue.Vector(LogicVector.Parse("01UX")), "01UX"),
            (IrValue.Integer(-42), -42),
            (IrValue.Integer(42L), 42L),
            (IrValue.Integer(BigInteger.Pow(2, 80)), BigInteger.Pow(2, 80)),
            (IrValue.Boolean(true), true),
            (IrValue.Boolean(false), false),
            (IrValue.Real(2.5), 2.5),
            (IrValue.Time(1_500_000), 1_500_000L),
            (IrValue.Enum(1, literals), "run"),
            (IrValue.Text("hello"), "hello"),
            (IrValue.None, null!),
        };
        foreach (var (value, boxed) in cases)
        {
            string expected = Convert.ToString(boxed) ?? string.Empty;
            Assert.True(value.ToString() == expected, $"{value.Kind}: wrote '{value}', the boxed value writes '{expected}'");
        }
    }

    [Fact]
    public void Values_compare_by_value()
    {
        Assert.True(IrValue.Vector(LogicVector.Parse("0101")) == IrValue.Vector(LogicVector.Parse("0101")), "two vectors '0101' differ");
        Assert.True(IrValue.Integer(7) == IrValue.Integer(new BigInteger(7)), "7 and BigInteger 7 differ (a big integer that fits is kept in 64 bits)");
        Assert.True(IrValue.Integer(7) != IrValue.Time(7), "an integer 7 equals a time of 7 fs");
        Assert.True(IrValue.Logic('1') != IrValue.Vector(LogicVector.Parse("1")), "a logic '1' equals a one-element vector '1'");
        string[] literals = ["a", "b"];
        Assert.True(IrValue.Enum(1, literals) == IrValue.Enum(1, literals), "the same literal of the same type differs");
        Assert.True(IrValue.Enum(0, literals) != IrValue.Enum(1, literals), "two literals of one type are equal");
    }

    [Fact]
    public void A_wrong_kind_or_position_says_what_was_expected()
    {
        var e = Assert.Throws<ArgumentOutOfRangeException>(() => IrValue.Enum(3, ["a", "b"]));
        Assert.True(e.Message.Contains("position 3") && e.Message.Contains("a, b"), $"the error should give the position and the literals: {e.Message}");
        var w = Assert.Throws<InvalidOperationException>(() => _ = IrValue.Integer(1).Bits);
        Assert.True(w.Message.Contains("Vector") && w.Message.Contains("Integer"), $"the error should name the expected and the actual kind: {w.Message}");
        var c = Assert.Throws<ArgumentException>(() => IrValue.Logic('q'));
        Assert.True(c.Message.Contains("'q'"), $"the error should name the character: {c.Message}");
    }

    [Fact]
    public void Boxed_values_convert_with_the_type_of_their_object()
    {
        var literals = new[] { "s0", "s1" };
        var cases = new (object? Boxed, IrTypeKind Type, IrValueKind Kind)[]
        {
            ("1", IrTypeKind.Logic, IrValueKind.Logic),
            ('0', IrTypeKind.Logic, IrValueKind.Logic),
            ("0101", IrTypeKind.LogicVector, IrValueKind.Vector),
            ("0101", IrTypeKind.Record, IrValueKind.Vector),
            ("s1", IrTypeKind.Enum, IrValueKind.Enum),
            ("nope", IrTypeKind.Enum, IrValueKind.Text),
            ("u01", IrTypeKind.LogicVector, IrValueKind.Text),
            (5, IrTypeKind.Integer, IrValueKind.Integer),
            (5L, IrTypeKind.Time, IrValueKind.Time),
            (true, IrTypeKind.Boolean, IrValueKind.Boolean),
            (1.25, IrTypeKind.Unknown, IrValueKind.Real),
            ("text", IrTypeKind.String, IrValueKind.Text),
            (null, IrTypeKind.Logic, IrValueKind.None),
        };
        foreach (var (boxed, type, kind) in cases)
        {
            var v = IrValues.Of(boxed, type, literals);
            string expected = Convert.ToString(boxed) ?? string.Empty;
            Assert.True(v.Kind == kind && v.ToString() == expected,
                $"'{boxed}' as {type}: got {v.Kind} '{v}', expected {kind} '{expected}'");
        }
    }
}
