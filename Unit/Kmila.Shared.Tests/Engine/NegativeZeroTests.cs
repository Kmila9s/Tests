using Kmila.Shared.Services.Vcd;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.3 N6: a unary minus negates a real itself, so <c>-0.0</c> and <c>-x</c> with <c>x = 0.0</c> are <c>-0.0</c> and
/// <c>-(-x)</c> is <c>0.0</c>, as GHDL 6 gives them (before, <c>-x</c> was <c>0 - x</c>, and <c>0.0 - 0.0</c> is <c>0.0</c>). The
/// expected dump is GHDL's for <c>Fixtures/V333/negzero</c>.
/// </summary>
public sealed class NegativeZeroTests
{
    [Fact]
    public async Task A_negated_real_zero_keeps_its_sign_as_GHDL_writes_it()
    {
        string dir = TestDesigns.FixturePath("V333", "negzero");
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["negzero.vhd"] = File.ReadAllText(Path.Combine(dir, "negzero.vhd")) }, "negzero", 5);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        string vcd = run.History.ExportToVcd("negzero");
        var golden = VcdReader.Parse(File.ReadAllText(Path.Combine(dir, "expected.vcd")));
        var diffs = WaveformComparer.Compare(golden, VcdReader.Parse(vcd), CompareOptions.Strict(["r", "s", "t"], ignoreT0: false));
        Assert.True(diffs.Count == 3 && diffs.All(d => d.Equal),
            $"r <= -0.0, s <= -x and t <= -(-x) with x = 0.0 are -0.0, -0.0 and 0.0 at 1 ns, as GHDL dumps them:\n{string.Join("\n", diffs.Where(d => !d.Equal).Select(d => d.Describe("GHDL", "Kmila")))}");
        Assert.True(vcd.Contains("r-0.0 ", StringComparison.Ordinal), $"the dump writes r-0.0 as GHDL does:\n{vcd}");
    }
}
