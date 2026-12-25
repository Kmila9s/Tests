using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.3 N6: a value outside a scalar subtype's range is GHDL 6's «bound check failure», at the line and instant GHDL stops:
/// also for a part of an object (an array element, a record field), a real subtype and an enumeration subtype (before, only
/// a whole integer object was checked, and an enumeration subtype was dropped and its objects read as opaque 32-bit vectors).
/// The fixtures are in <c>Fixtures/V333/bounds</c> (repro <c>v333/n6_4_rangos</c>, with GHDL's output).
/// </summary>
public sealed class SubtypeBoundTests
{
    private static Task<HeadlessRunResult> RunAsync(string name, int ns = 5) =>
        EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { [name + ".vhd"] = File.ReadAllText(TestDesigns.FixturePath("V333", "bounds", name + ".vhd")) }, name, ns);

    [Theory]
    [InlineData("elem", 8, "\"s(1)\" takes 0 to 9, assigned 12")]
    [InlineData("field", 9, "\"v.d\" takes 0 to 7, assigned 8")]
    [InlineData("realr", 8, "\"p\" takes 0.0 to 1.0, assigned 1.5")]
    [InlineData("enumr", 9, "\"c\" takes r to b, assigned w")]
    public async Task A_value_outside_the_subtype_stops_the_run_where_GHDL_does(string name, int line, string what)
    {
        var run = await RunAsync(name);
        string error = run.EngineError ?? "(the run did not fail)";
        Assert.True(error.Contains("bound check failure: " + what, StringComparison.Ordinal) && error.Contains($"{name}.vhd:{line}:", StringComparison.Ordinal),
            $"{name}.vhd: GHDL 6 stops with «bound check failure at {name}.vhd:{line}» at 1 ns; Kmila must say bound check failure: {what} at line {line}; it said: {error}");
    }

    /// <summary>
    /// A subtype of time (<c>time range 0 ns to 10 ns</c>) and std.standard's <c>delay_length</c> are times (before, both were
    /// dropped and their objects read as opaque 32-bit vectors): GHDL 6's reports, textio line, <c>wait for d</c> and its stop
    /// at line 22, when 20 ns goes outside the range, at 7 ns.
    /// </summary>
    [Fact]
    public async Task A_subtype_of_time_is_a_time_with_its_range_as_GHDL_reads_it()
    {
        var run = await RunAsync("timesub", 20);
        string log = string.Join("\n", run.Log);
        string[] expected =
        [
            "timesub.vhd:15:@2ns:(report note): t=7000000 fs d=5000000 fs sum=12000000 fs img=7000000 fs",
            "7 ns 10 ns",
            "timesub.vhd:21:@7ns:(report note): waited 7000000 fs",
        ];
        foreach (string line in expected)
            Assert.True(log.Contains(line, StringComparison.Ordinal), $"GHDL 6 writes «{line}» for timesub.vhd; Kmila's log:\n{log}");
        string error = run.EngineError ?? "(the run did not fail)";
        Assert.True(error.Contains("timesub.vhd:22:@7ns", StringComparison.Ordinal)
                    && error.Contains("bound check failure: \"t\" takes 0 fs to 10000000 fs, assigned 20000000 fs", StringComparison.Ordinal),
            $"GHDL 6 stops with «bound check failure at timesub.vhd:22» at 7 ns; Kmila said: {error}");
    }

    /// <summary>A function that returns a subtype of time (<c>short</c>, <c>delay_length</c>) returns a time: GHDL 6's reports.</summary>
    [Fact]
    public async Task A_function_returning_a_subtype_of_time_returns_a_time()
    {
        var run = await RunAsync("timefn", 20);
        string log = string.Join("\n", run.Log);
        Assert.True(run.EngineError is null, $"timefn.vhd runs to the end in GHDL 6; Kmila failed: {run.EngineError}");
        foreach (string line in new[] { "timefn.vhd:16:@2ns:(report note): a 6000000 fs 3000000 fs 2000000 fs", "timefn.vhd:18:@5ns:(report note): b 5000000 fs" })
            Assert.True(log.Contains(line, StringComparison.Ordinal), $"GHDL 6 writes «{line}» for timefn.vhd; Kmila's log:\n{log}");
    }

    [Fact]
    public async Task An_object_of_an_enumeration_subtype_holds_its_literals()
    {
        var run = await RunAsync("enumok");
        Assert.True(run.EngineError is null, $"enumok.vhd assigns b, inside r to b: the run must not fail: {run.EngineError}");
        string vcd = run.History.ExportToVcd("enumok");
        Assert.True(vcd.Contains("$var reg 2 ", StringComparison.Ordinal) && vcd.Contains("b10 ", StringComparison.Ordinal),
            $"c : rgb (subtype of color, four literals) is dumped as its enumeration is (2 bits) and holds b (position 2) at 1 ns:\n{vcd}");
    }
}
