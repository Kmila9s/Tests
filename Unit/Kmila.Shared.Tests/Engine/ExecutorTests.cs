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
    public async Task A_function_that_waits_is_an_error()
    {
        // GHDL (analysis): function "f" must not contain wait statement, but calls pause.
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_fwait"), "exec_fwait", 5);
        Assert.Contains("a function cannot wait", run.EngineError);
    }

    [Fact]
    public async Task A_process_with_a_sensitivity_list_that_waits_is_rejected_at_analysis()
    {
        // G118. GHDL (analysis): process must not contain wait statement, but calls pause.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => RunAllowingEngineErrorAsync(Fixture("exec_swait"), "exec_swait", 5));
        Assert.Contains("a process with a sensitivity list cannot contain a wait statement", error.ToString());
    }

    [Fact]
    public async Task A_loop_that_never_suspends_is_stopped_with_an_error()
    {
        var run = await RunAllowingEngineErrorAsync(Fixture("exec_runaway"), "exec_runaway", 5);
        Assert.Contains("without suspending", run.EngineError);
    }
}
