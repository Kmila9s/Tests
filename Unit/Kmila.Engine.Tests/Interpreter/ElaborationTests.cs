using Xunit;

namespace Kmila.Engine.Tests;

/// <summary>
/// v3.2.4 I: an assignment always has a target, and a generate's range and condition are static
/// values compiled once. Each failure names the design, what was expected and what came out;
/// lines and wording follow GHDL 6 (rule 25).
/// </summary>
public class ElaborationTests
{
    private static Exception? ErrorOf(string vhdl) => EngineFixture.AnalyzeSource(vhdl).Error;

    private static void ExpectError(string vhdl, string what, int line, params string[] fragments)
    {
        var error = ErrorOf(vhdl) ?? throw new Xunit.Sdk.XunitException($"{what}: expected an analysis error at line {line} (as GHDL), the design was accepted");
        var parse = error as global::Parser.Models.ParserException
            ?? throw new Xunit.Sdk.XunitException($"{what}: expected a ParserException, got {error.GetType().Name}: {error.Message}");
        Assert.True(parse.Line == line, $"{what}: expected the error at line {line} (GHDL), got line {parse.Line}: {parse.Message}");
        foreach (var fragment in fragments)
            Assert.True(parse.Message.Contains(fragment, StringComparison.Ordinal), $"{what}: the message should contain «{fragment}», got: {parse.Message}");
    }

    [Fact]
    public void An_assignment_to_an_undeclared_name_runs_and_the_validator_reports_it()
    {
        // GHDL: undecl.vhdl:6:3:error: no declaration for "x"
        // Rule 26 (v3.2.5 I5): the statement does nothing, the rest runs, the validator gives GHDL's cause.
        EngineFixture.AssertGhdlRejected(EngineFixture.AnalyzeSource("entity undecl is\nend entity;\narchitecture rtl of undecl is\n  signal a : bit;\nbegin\n  x <= a;\nend architecture;\n"),
            "x <= a with no x", 6, "no declaration for \"x\"");
    }

    [Fact]
    public void A_generate_condition_that_reads_a_signal_runs_and_the_validator_says_it_is_not_static()
    {
        // GHDL: nonstatic.vhdl:7:12:error: condition must be a static expression. Rule 26 (v3.2.5 I4g):
        // it elaborates with the signal's initial value and the validator reports GHDL's cause.
        EngineFixture.AssertGhdlRejected(EngineFixture.AnalyzeSource(
            "entity nonstatic is\nend entity;\narchitecture rtl of nonstatic is\n  signal s : integer := 1;\n  signal y : integer;\nbegin\n" +
            "  g : if s <= 4 generate\n    y <= 1;\n  end generate;\nend architecture;\n"),
            "if s <= 4 generate over a signal", 7, "must be a static expression");
    }

    [Fact]
    public void A_generate_with_its_own_signal_analyses()
    {
        var unit = EngineFixture.AnalyzeSource("entity genlocal is\n  port (a : in bit_vector(3 downto 0); y : out bit_vector(3 downto 0));\nend entity;\n" +
            "architecture rtl of genlocal is\nbegin\n  g : for i in 0 to 3 generate\n    signal t : bit;\n  begin\n    t <= not a(i);\n    y(i) <= t;\n  end generate;\nend architecture;\n");
        Assert.True(unit.Error is null, $"a for-generate that declares its own signal t is valid VHDL (GHDL accepts it); got: {unit.Error?.Message}");
    }

    [Fact]
    public void A_comparison_can_be_assigned_with_both_assignment_operators()
    {
        var unit = EngineFixture.AnalyzeSource("entity cmp is\nend entity;\narchitecture sim of cmp is\n  signal a, b : integer := 0;\n  signal y, z : boolean := false;\nbegin\n" +
            "  y <= a <= b;\n  process (a, b)\n    variable v : boolean;\n  begin\n    v := a <= b;\n    z <= v;\n  end process;\nend architecture;\n");
        Assert.True(unit.Error is null, $"y <= a <= b and v := a <= b assign a comparison (GHDL accepts both); got: {unit.Error?.Message}");
    }
}
