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
}
