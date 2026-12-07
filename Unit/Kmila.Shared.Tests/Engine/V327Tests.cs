using Kmila.Frontend;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.7 gaps whose effect is printed, not dumped (the fixture cases compare VCDs): each design is the repro of
/// <c>Documentacion/handoffs/repros_gaps_2026-11-16/v327/</c> verbatim, and the expected text is GHDL 6.0.0's.
/// </summary>
public class V327Tests
{
    [Fact]
    public async Task G148_a_line_local_to_a_procedure_starts_empty_at_every_call()
    {
        // GHDL prints «n=2»: each call of emit starts with l null; before v3.2.7 Kmila kept the first call's text («n=1n=2»).
        var run = await EngineHarness.RunAsync(TestDesigns.Fixture("V327", "line_per_call.vhdl"), "line_per_call", 10);
        var printed = run.Log.Where(l => l.StartsWith("[report] ", StringComparison.Ordinal)).Select(l => l["[report] ".Length..]).ToList();
        Assert.True(printed.Count == 1 && printed[0].EndsWith("n=2", StringComparison.Ordinal) && !printed[0].Contains("n=1", StringComparison.Ordinal),
            $"line_per_call: expected one line «n=2» (GHDL 6.0.0), got {printed.Count}: [{string.Join(" | ", printed)}]");
    }

    [Fact]
    public async Task G150_several_sources_is_an_error_before_the_run_that_names_both_drivers()
    {
        // GHDL 6.0.0 rejects it when it elaborates: «irq(1) is driven by setter, clearer», though clearer never assigns
        // (go stays '0'). Before v3.2.7 a driver existed only from its first assignment, so Kmila ran it without error.
        var run = await EngineHarness.RunAllowingEngineErrorAsync(TestDesigns.Fixture("V327", "several_sources.vhdl"), "several_sources", 10);
        string error = run.EngineError ?? "";
        Assert.True(error.Contains("several sources for unresolved signal \"irq\"", StringComparison.Ordinal)
                    && error.Contains("process \"setter\"", StringComparison.Ordinal) && error.Contains("process \"clearer\"", StringComparison.Ordinal),
            $"several_sources: expected «several sources for unresolved signal \"irq\"» naming processes setter and clearer (GHDL 6.0.0), got «{run.EngineError ?? "(no error)"}»");
    }

    [Fact]
    public async Task M3_enumeration_literals_are_values_not_objects_of_the_design()
    {
        // The App's «Semáforo (FSM)» example verbatim (UI queue M3): GHDL 6.0.0's VCD has the 9 declared objects and
        // none of S_RED/S_GREEN/S_YELLOW; before v3.2.7 Kmila tracked each literal as a constant signal (12 in the history).
        var run = await EngineHarness.RunAsync(TestDesigns.Fixture("V327", "traffic_light.vhd"), "traffic_light", 100);
        string[] literals = ["S_RED", "S_GREEN", "S_YELLOW"];
        var tracked = run.History.GetTrackedSignals().Select(s => s.Name).ToList();
        var objects = run.Design.Objects.Select(s => s.Name).ToList();
        Assert.True(!tracked.Intersect(literals, StringComparer.OrdinalIgnoreCase).Any() && tracked.Count == 9,
            $"traffic_light: expected the 9 declared objects in the history and no enumeration literal, got {tracked.Count}: [{string.Join(", ", tracked.Order())}]");
        Assert.True(!objects.Intersect(literals, StringComparer.OrdinalIgnoreCase).Any(),
            $"traffic_light: expected no enumeration literal among the design's objects, got [{string.Join(", ", objects.Order())}]");
    }

    [Fact]
    public async Task M2_a_testbench_that_fails_to_load_is_a_failed_compilation_with_its_diagnostics()
    {
        // UI queue M2: the testbench instantiates an entity the project does not have. GHDL 6.0.0:
        // «tb_bad.vhd:9:21:error: unit "and3" not found in library "work"». Nothing runs; the App must tell it from a
        // failure of the run (before v3.2.7 a plain exception) and mark the testbench's line.
        var project = Path.Combine(Path.GetTempPath(), $"kmila_m2_{Guid.NewGuid():N}");
        Directory.CreateDirectory(project);
        File.Copy(TestDesigns.FixturePath("V327", "m2_and2.vhd"), Path.Combine(project, "and2.vhd"));
        File.Copy(TestDesigns.FixturePath("V327", "m2_tb_bad.vhd"), Path.Combine(project, "tb_bad.vhd"));
        try
        {
            using var builder = new ProgramBuilder();
            var ex = await Assert.ThrowsAsync<DesignLoadException>(() => builder.RunTestbenchAsync(project, "tb_bad.vhd", 10, fastRun: true));

            var failure = ex.Diagnostics.LastOrDefault();
            Assert.True(ex.File.EndsWith("tb_bad.vhd", StringComparison.Ordinal) && failure is { PositionKnown: true, Line: 9 }
                        && failure.Message.Contains("and3", StringComparison.Ordinal),
                $"tb_bad.vhd: expected a load failure of the testbench located at line 9 (GHDL 6.0.0: 9:21) naming and3, got {ex.File}: " +
                $"[{string.Join(" | ", ex.Diagnostics.Select(d => $"{d.Code} {d.File}:{d.Line}:{d.StartColumn} known={d.PositionKnown} {d.Message}"))}]");
            Assert.True(builder.SimulationHistory is null, "tb_bad.vhd: a testbench that fails to load must not run (it left a signal history)");
        }
        finally
        {
            try { Directory.Delete(project, true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
        }
    }
}
