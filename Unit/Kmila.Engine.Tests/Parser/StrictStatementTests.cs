using Parser.Models;

namespace Kmila.Engine.Tests.Parser;

/// <summary>
/// v3.1.3 (G25–G33): every statement GHDL 6.0.0 rejects is reported at GHDL's line — never a
/// silently dropped statement — and every valid one analyses. Since v3.2.5 I (rule 26) the report
/// is an error of the strict validator (<c>kmila check</c>): either the analysis still stops there,
/// or the design runs with a conformance diagnostic (<see cref="Diagnostic.GhdlRejects"/>) at that line. The designs are the repros of
/// <c>Documentacion/handoffs/repros_gaps_2026-11-16/parser/</c> (table in its
/// <c>EXPECTED.md</c>) and the invalid ones of <c>v313/</c>, verbatim
/// (<c>Fixtures/StrictStatements</c>).
/// </summary>
public class StrictStatementTests
{
    private static ParsedUnitResult Analyze(string file)
    {
        var unit = EngineFixture.Analyze(Path.Combine(AppContext.BaseDirectory, "Fixtures", "StrictStatements", file));
        return new(unit.Error, unit.Error is null ? null : Diagnostic.FromAnyException(unit.Error, unit.Source, "PARSE-ERROR"),
            [.. unit.Diagnostics.Where(d => d.GhdlRejects)]);
    }

    private sealed record ParsedUnitResult(Exception? Error, Diagnostic? Diagnostic, IReadOnlyList<Diagnostic> Conformance);

    /// <summary>file → GHDL's error line.</summary>
    public static TheoryData<string, int> Rejected => new()
    {
        { "c1.vhdl", 22 },   // count <= count + 1; by one  (FillGap)
        { "v1.vhdl", 16 }, { "v2.vhdl", 16 }, { "v3.vhdl", 16 }, { "v4.vhdl", 16 },
        { "v5.vhdl", 17 }, { "v6.vhdl", 19 }, { "v7.vhdl", 19 }, { "v8.vhdl", 19 },
        { "v9.vhdl", 12 }, { "v10.vhdl", 12 }, { "v11.vhdl", 16 }, { "v12.vhdl", 16 },
        { "v13.vhdl", 12 }, { "v14.vhdl", 19 }, { "v15.vhdl", 16 }, { "v16.vhdl", 19 },
        { "v17.vhdl", 16 }, { "v18.vhdl", 19 },
        { "w1.vhdl", 15 }, { "w2.vhdl", 18 }, { "w3.vhdl", 21 }, { "w8.vhdl", 21 },
        { "undeclared.vhdl", 9 },   // foo(n(k)); in a generate body
        { "label_bad.vhdl", 14 },   // end if other;  (label chk)
        { "exit_bad.vhdl", 15 },    // exit l1; outside loop l1
        { "agg_undeclared.vhdl", 7 }, // (a, zz) <= v;  no declaration for "zz"
        { "agg_width.vhdl", 7 },    // (a, b) <= v(2 downto 0);  GHDL: bound check failure at line 7
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public void An_invalid_statement_is_an_error_at_GHDLs_line(string file, int line)
    {
        var result = Analyze(file);
        if (result.Error is not null)
        {
            Assert.True(result.Diagnostic!.Line == line, $"{file}: the analysis stops at line {result.Diagnostic.Line}, GHDL at {line}: {result.Error.Message}");
            return;
        }
        Assert.True(result.Conformance.Any(d => d.Line == line && d.AsValidated().Severity == DiagnosticSeverity.Error),
            $"{file}: it runs (rule 26), so the validator needs a conformance error at GHDL's line {line}; it has: "
            + (result.Conformance.Count == 0 ? "none" : string.Join(" | ", result.Conformance.Select(d => d.Format(file)))));
    }

    [Theory]
    [InlineData("w0.vhdl")]   // case + for, valid base
    [InlineData("w4.vhdl")]   // lbl: count <= count + 1;
    [InlineData("w5.vhdl")]   // (a, b) <= std_logic_vector'("10");  aggregate target (G55, v3.1.4)
    [InlineData("w6.vhdl")]   // std.env.stop;
    [InlineData("w7.vhdl")]   // a <= '1' after 1 ns, '0' after 2 ns;
    [InlineData("w9.vhdl")]   // lbl: a <= not a;
    public void A_valid_statement_analyses(string file)
    {
        Assert.Null(Analyze(file).Error);
    }

    /// <summary>
    /// The named aggregate target (valid VHDL, which GHDL 6.0.0 itself cannot compile: internal
    /// error) analyses; its meaning is checked against the LRM in PermissiveSyntaxTests.
    /// </summary>
    [Fact]
    public void A_named_aggregate_target_analyses()
    {
        // C7 (v3.2.5 I7): `(1 => a, 0 => b) <= v;` is legal VHDL and now runs (LRM 9.3.3.3: the
        // smallest choice is the leftmost element). GHDL 6.0.0 cannot elaborate it (internal error).
        var unit = EngineFixture.Analyze(EngineFixture.FixturePath("StrictStatements", "agg_named.vhdl"));
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("agg_named.vhdl")));
        Assert.True(unit.Error is null && !unit.Diagnostics.Any(d => d.GhdlRejects),
            $"a named aggregate target is legal VHDL; it must analyse without a conformance diagnostic. Error: {unit.Error?.Message ?? "(none)"}; diagnostics:\n{shown}");
    }
}
