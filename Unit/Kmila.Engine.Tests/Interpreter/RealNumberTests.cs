using global::Interpreter.Engine;
using global::Interpreter.Vhdl.Semantics;

namespace Interpreter.Tests;

/// <summary>
/// v3.2.5 E: <c>real</c> objects hold a double (before: an integer 0), the VCD dumps them as GHDL does,
/// and <c>integer(x)</c> rounds to the nearest integer, a half away from zero.
/// </summary>
public class RealNumberTests
{
    /// <summary>The texts are GHDL 6.0.0's VCD dump of each value (repro v325/e/real_formato).</summary>
    [Theory]
    [InlineData(0.0, "0.0")]
    [InlineData(-0.25, "-2.5e-1")]
    [InlineData(123456.789, "1.23456789e5")]
    [InlineData(1.0e10, "1.0e10")]
    [InlineData(1.0e16, "1.0e16")]
    [InlineData(1.0e-10, "1.0e-10")]
    [InlineData(-1.5e300, "-1.5e300")]
    [InlineData(100.0, "1.0e2")]
    [InlineData(0.1, "1.0e-1")]
    [InlineData(1.0 / 3.0, "3.333333333333333e-1")]
    [InlineData(2.0 / 3.0, "6.666666666666666e-1")]
    [InlineData(12345678901234567.0, "1.2345678901234568e16")]
    [InlineData(2.75, "2.75")]
    [InlineData(-1.7976931348623157e308, "-1.7976931348623157e308")]
    public void A_real_is_dumped_as_GHDL_writes_it(double value, string ghdl)
    {
        string got = SignalHistory.RealVcdText(value);
        Assert.True(got == ghdl, $"real {value:R}: GHDL dumps \"{ghdl}\", Kmila wrote \"{got}\"");
    }

    [Theory]
    [InlineData(2.5, 3)]
    [InlineData(-2.5, -3)]
    [InlineData(2.4999, 2)]
    [InlineData(7.75, 8)]
    [InlineData(-0.5, -1)]
    public void Integer_of_a_real_rounds_half_away_from_zero(double x, int expected)
    {
        int got = StandardFunctions.ToIntegerConversion(x);
        Assert.True(got == expected, $"integer({x:R}): GHDL gives {expected}, Kmila gave {got}");
    }
}
