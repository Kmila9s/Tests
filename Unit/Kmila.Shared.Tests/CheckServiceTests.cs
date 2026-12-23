using Kmila.CLI.Services;
using Kmila.CLI.Simulation;
using Parser.Models;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.2 E: <c>kmila check</c>'s core (engine queue M13) reports what GHDL 6.0.0 rejects, at GHDL's file and line, on the
/// repros of <c>repros_gaps_2026-11-16/v332/e_check_elabora/</c>, M15 and <c>v331/aggr_dyn</c> verbatim. Running still
/// executes each one (rule 26); only the check rejects.
/// </summary>
public class CheckServiceTests
{
    private static string Fx(string name) => TestDesigns.FixturePath("V332", name);

    private static string Shown(CheckReport r) =>
        string.Join("\n", r.Files.SelectMany(f => f.Diagnostics.Select(d => d.Format(Path.GetFileName(f.File)))));

    [Theory]
    // M15 (GHDL: counter_tb.vhd:17:14: primary expression expected).
    [InlineData(new[] { "m15_counter.vhd", "m15_counter_tb.vhd" }, "GHDL-WAIT-FOR-EMPTY", "m15_counter_tb.vhd", 17)]
    // GHDL: aggr_dyn.vhdl:14:3: signal name must be static.
    [InlineData(new[] { "aggr_dyn.vhdl" }, "GHDL-NOT-STATIC", "aggr_dyn.vhdl", 14)]
    // GHDL: aggr_var.vhd:9:5: element of a target aggregate must be a static name.
    [InlineData(new[] { "aggr_var.vhd" }, "GHDL-NOT-STATIC", "aggr_var.vhd", 9)]
    // Only the elaboration sees it (GHDL -e: top_e.vhd:11:3: no architecture in library for entity "inv").
    [InlineData(new[] { "top_e.vhd", "inv.vhd" }, null, "top_e.vhd", 11)]
    public void The_check_rejects_what_GHDL_rejects_at_its_line(string[] names, string? code, string file, int line)
    {
        var report = CheckService.Check([.. names.Select(Fx)]);
        var errors = report.Files.SelectMany(f => f.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => (File: Path.GetFileName(d.File ?? f.File), d))).ToList();
        Assert.True(errors.Count == 1 && errors[0].File == file && errors[0].d.Line == line && (code is null || errors[0].d.Code == code),
            $"expected one error{(code is null ? "" : $" [{code}]")} at {file}:{line} (as GHDL 6.0.0), got {errors.Count}:\n{Shown(report)}");
    }

    [Fact]
    public void A_design_GHDL_accepts_has_no_error_after_elaborating_its_roots()
    {
        var report = CheckService.Check([Fx("inv.vhd")]);
        Assert.True(report.Errors == 0, $"inv.vhd alone (an entity, nothing to elaborate) is valid; got:\n{Shown(report)}");
    }

    [Fact]
    public void A_labeled_block_inside_a_generate_may_repeat_its_label_at_its_end()
    {
        // v3.3.2 Z (strict_scan): `b : block … end block b;` in a for-generate was reported as GHDL-END-LABEL ("end label
        // for an unlabeled … statement"); GHDL 6.0.0 accepts it (the fixture's expected.vcd is its run).
        var report = CheckService.Check([TestDesigns.FixturePath("Cases", "gaps", "b-block-in-generate-copies", "variants", "vhdl", "reference", "blk_gen.vhdl")]);
        Assert.True(report.Errors == 0, $"blk_gen.vhdl is valid VHDL that GHDL 6.0.0 analyzes and runs; got:\n{Shown(report)}");
    }

    [Fact]
    public void An_inferred_entry_no_unit_matches_elaborates_the_top_it_picks_and_says_which()
    {
        // M9: main_test.vhd declares ha_tb (it instantiates ha from ha.vhd); before v3.3.2 E it ran without its instance, in silence.
        using var loaded = DesignLoader.Load(Fx("main_test.vhd"), [Fx("ha.vhd")], entry: null);
        var notice = loaded.Result.Diagnostics.FirstOrDefault(d => d.Code == "ENTRY-NOT-FOUND");
        Assert.True(loaded.Top.Name == "ha_tb" && loaded.Top.Design.Instances.Count == 0 && notice is { Severity: DiagnosticSeverity.Warning },
            $"expected top ha_tb with its instance of ha elaborated and an ENTRY-NOT-FOUND warning naming it; got top {loaded.Top.Name}, " +
            $"{loaded.Top.Design.Instances.Count} instance(s) left, diagnostics: {string.Join("; ", loaded.Result.Diagnostics.Select(d => d.Format("main_test.vhd")))}");
    }

    [Fact]
    public void Stimulus_options_parse_as_kmila_sim_reads_them()
    {
        var moments = StimulusParser.BuildStimuli(["a@20ns=1", "a@0=0", "b@5=1"], Interpreter.Ir.IrNames.CaseInsensitive);
        var clock = StimulusParser.ParseClock("clk:50MHz");
        Assert.True(moments.Count == 2 && moments[0].Values.Select(v => v.Time).SequenceEqual([0, 20]) && clock.Port == "clk" && clock.PeriodNs == 20,
            $"a: two moments in time order (0, 20 ns), b: one; clk: 50 MHz = 20 ns; got {moments.Count} port(s) " +
            $"[{string.Join("; ", moments.Select(m => m.PortName + ": " + string.Join(",", m.Values.Select(v => v.Time))))}], clock {clock.Port} {clock.PeriodNs} ns");
    }
}
