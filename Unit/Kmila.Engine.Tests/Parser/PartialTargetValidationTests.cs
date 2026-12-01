namespace Kmila.Engine.Tests.Parser;

/// <summary>
/// v3.1.1 (G17, G49): a part target with literal indices is checked at analysis — an index
/// outside the declared range and a slice whose width differs from its value are reported at the
/// assignment's line, never a silent no-op. Since v3.2.5 I (rule 26) the design runs (the write is
/// dropped, the value aligned to the right) and the report is a conformance diagnostic, an error
/// of the strict validator (<c>kmila check</c>).
/// </summary>
public class PartialTargetValidationTests
{
    private static string Design(string statement) => $"""
        library ieee;
        use ieee.std_logic_1164.all;
        entity e is
          port (a, b : in std_logic; y : out std_logic_vector(3 downto 0));
        end entity e;
        architecture rtl of e is
        begin
          {statement}
        end architecture rtl;
        """;

    [Theory]
    [InlineData("y(5) <= a;", "out of range")]
    [InlineData("y(4 downto 3) <= a & b;", "out of range")]
    [InlineData("y(3 downto 1) <= a & b;", "width mismatch")]
    public void A_bad_literal_part_target_runs_and_is_reported_at_its_line(string statement, string message)
    {
        var unit = EngineFixture.AnalyzeSource(Design(statement));
        Assert.True(unit.Error is null, $"rule 26: '{statement}' must load and run; it failed: {unit.Error?.Message}");
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("design.vhdl")));
        Assert.True(unit.Diagnostics.Any(d => d.GhdlRejects && d.Line == 8 && d.Message.Contains(message, StringComparison.Ordinal)
                                             && d.AsValidated().Severity == global::Parser.Models.DiagnosticSeverity.Error),
            $"'{statement}': expected a conformance error saying \"{message}\" at the statement's line 8; the unit has:\n{shown}");
    }

    [Theory]
    [InlineData("y(3 downto 2) <= a & b;")]
    [InlineData("y(0) <= a;")]
    public void A_valid_part_target_analyses(string statement)
    {
        Assert.Null(EngineFixture.AnalyzeSource(Design(statement)).Error);
    }
}
