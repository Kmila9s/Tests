using static Kmila.Shared.Tests.Engine.EngineHarness;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.3: every process, concurrent statement and subprogram body runs through one
/// executor with an explicit frame stack (no control-flow exceptions). Designs in
/// <c>Fixtures/Executor</c>; expected values are GHDL 6.0.0's (the return-after-resume
/// case, G115, is the fixture <c>gaps/g115-return-after-wait</c>).
/// </summary>
public class ExecutorTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Executor", name + ".vhdl"));

    [Fact]
    public async Task Labelled_exit_and_next_work_after_resuming_inside_the_inner_loop()
    {
        // GHDL: cnt = 21 @2ns, 52 @4ns, 84 @5ns; last = 84 @7ns (exit outer when i = 4).
        var run = await RunAsync(Fixture("exec_loops"), "exec_loops", 30);
        Assert.Equal(["21", "52", "84"], new[] { 2, 4, 5 }.Select(t => RawAt(run, "cnt", t)));
        Assert.Equal("84", RawAt(run, "last", 7));
    }

    [Fact]
    public async Task A_sensitivity_list_is_the_body_followed_by_wait_on_it()
    {
        var run = await RunAsync(Fixture("exec_equiv"), "exec_equiv", 40,
            Port("a", At(0, "0"), At(10, "1"), At(20, "1"), At(30, "0")),
            Port("b", At(0, "0"), At(10, "0"), At(20, "1"), At(30, "1")));
        foreach (int t in new[] { 0, 10, 20, 30 })
            Assert.Equal(RawAt(run, "y1", t), RawAt(run, "y2", t));
        Assert.Equal(["0", "1", "0", "1"], new[] { 0, 10, 20, 30 }.Select(t => RawAt(run, "y1", t)));
    }

    [Fact]
    public async Task A_plain_loop_with_a_wait_runs_as_long_as_the_simulation()
    {
        // Before v3.2.3 such a loop stopped after 100 000 iterations. GHDL: n = 120001 @120ns.
        var run = await RunAsync(Fixture("exec_clock"), "exec_clock", 120);
        Assert.Equal("120001", RawAt(run, "n", 120));
    }

    [Fact]
    public async Task A_function_that_waits_runs_in_one_instant_and_says_GHDL_rejects_it()
    {
        // GHDL (analysis): exec_fwait.vhdl:13:5: function "f" must not contain wait statement, but calls pause.
        // v3.2.4 E rejected it at analysis; v3.2.5 I (rule 26, decided with the user): it runs — the wait
        // does nothing, the function evaluates in one instant — and the notice keeps the pinned text.
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_fwait"), "exec_fwait", 5);
        Assert.True(run.EngineError is null, $"exec_fwait must run (rule 26): {run.EngineError}");
        AssertWaitNotice(run, "exec_fwait", "a function cannot wait", 13);
    }

    // A conformance notice saying <paramref name="message"/> at <paramref name="line"/>, an error for the strict validator.
    private static void AssertWaitNotice(Kmila.Shared.Services.Api.HeadlessRunResult run, string design, string message, int line)
    {
        var shown = string.Join("\n", run.Notices.Select(n => n.Format(design + ".vhdl")));
        Assert.True(run.Notices.Any(n => n.Message.Contains(message, StringComparison.Ordinal) && n.Line == line
                                         && n.AsValidated().Severity == Parser.Models.DiagnosticSeverity.Error),
            $"{design}: expected a conformance notice \"{message}\" at line {line} (GHDL's), an error for kmila check; the run's notices:\n{shown}");
    }

    [Fact]
    public async Task A_process_with_a_sensitivity_list_that_waits_runs_and_says_GHDL_rejects_it()
    {
        // G118. GHDL (analysis): process must not contain wait statement, but calls pause. Rule 26: the
        // process suspends at the wait and, at its end, waits for its list.
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_swait"), "exec_swait", 5);
        Assert.True(run.EngineError is null, $"exec_swait must run (rule 26): {run.EngineError}");
        Assert.True(run.Notices.Any(n => n.Message.Contains("a process with a sensitivity list cannot contain a wait statement", StringComparison.Ordinal)),
            "exec_swait: expected the R1 conformance notice; got:\n" + string.Join("\n", run.Notices.Select(n => n.Format("exec_swait.vhdl"))));
    }

    // v3.2.4 E: the LRM wait rules at analysis, each at the line GHDL 6 cites (repros in
    // Documentacion/handoffs/repros_gaps_2026-11-16/v324/{r1_wait_directo,r1_wait_indirecto,r2_funcion_wait}).
    [Theory]
    [InlineData("exec_swait_direct", "wait statement not allowed in a process with a sensitivity list", 15)]
    [InlineData("exec_swait_indirect", "but calls \"a_calls\", which has (indirectly) a wait statement", 26)]
    [InlineData("exec_fwait_direct", "wait statement not allowed in a function subprogram (\"slow\")", 13)]
    public async Task A_wait_rule_runs_and_is_reported_at_the_line_ghdl_cites(string design, string message, int line)
    {
        // v3.2.5 I (rule 26): the design runs; the validator reports the rule at GHDL's line.
        var run = await RunAllowingEngineErrorAsync(Fixture(design), design, 5);
        Assert.True(run.EngineError is null, $"{design} must run (rule 26): {run.EngineError}");
        AssertWaitNotice(run, design, message, line);
    }

    [Fact]
    public async Task A_process_without_list_or_wait_is_a_warning_at_analysis_and_an_error_when_simulated()
    {
        // GHDL: exec_nowait.vhdl:12:3: warning: infinite loop for this process without a wait statement.
        var unit = Kmila.Frontend.Frontends.For(Kmila.Frontend.HdlLanguages.Vhdl).ParseSource(Fixture("exec_nowait"));
        var warning = unit.Diagnostics.SingleOrDefault(d => d.Code == "PROCESS-NO-WAIT");
        Assert.True(warning is { Severity: Parser.Models.DiagnosticSeverity.Warning, Line: 12 },
            $"exec_nowait: expected a PROCESS-NO-WAIT warning at line 12, got [{string.Join("; ", unit.Diagnostics.Select(d => $"{d.Severity} {d.Code} L{d.Line}: {d.Message}"))}]");
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_nowait"), "exec_nowait", 5);
        Assert.True(run.EngineError?.Contains("never suspends", StringComparison.Ordinal) == true,
            $"exec_nowait simulated: expected \"never suspends\", got: {run.EngineError ?? "no error"}");
    }

    [Fact]
    public async Task A_loop_that_never_suspends_is_stopped_with_an_error()
    {
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_runaway"), "exec_runaway", 5);
        Assert.Contains("without suspending", run.EngineError);
    }
}
