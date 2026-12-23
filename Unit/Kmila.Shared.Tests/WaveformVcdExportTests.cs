using Kmila.Shared.Models;
using Kmila.Shared.Services.Vcd;
using Kmila.Shared.Services.Waveform;
using static Kmila.Shared.Tests.Engine.EngineHarness;

namespace Kmila.Shared.Tests;

/// <summary>UI queue P20 (1): the viewer's VCD export is the engine's, by scope, when the run is at hand; else flat, as GHDL types it.</summary>
public sealed class WaveformVcdExportTests
{
    private static readonly string Design = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "V332", "scopes_nested.vhd"));

    [Fact]
    public async Task A_live_run_exports_the_engines_vcd_with_its_scopes()
    {
        var run = await RunAsync(Design, "scopes_top", 10);
        var wf = WaveformData.FromSignalHistory(run.History);
        wf.Run = new LiveRun(run.History, "scopes_top");

        string exported = WaveformVcdWriter.Export(wf, new HashSet<string>(), new DateTime(2026, 12, 22));
        string engine = run.History.ExportToVcd("scopes_top");
        static string Body(string vcd) => vcd[vcd.IndexOf("$timescale", StringComparison.Ordinal)..];
        Assert.True(Body(exported) == Body(engine),
            $"the export should be the engine's VCD (the same file as kmila sim, but the date):\n--- export ---\n{exported}\n--- engine ---\n{engine}");
        var doc = VcdReader.Parse(exported);
        foreach (string path in new[] { "m0.g(0).u.inner", "m0.c" })
            Assert.True(doc.ByPath.ContainsKey(path), $"the export should hold {path} in its scope; it has {string.Join(", ", doc.Paths)}");
    }

    [Fact]
    public async Task Rows_know_their_scope_and_keep_it_in_a_stored_run()
    {
        var run = await RunAsync(Design, "scopes_top", 10);
        var stored = WaveformData.FromJson(WaveformData.FromSignalHistory(run.History).ToJson())!;
        var inner = stored.Signals.Where(s => s.Scope == "m0.g(0).u").Select(s => s.Label).ToList();
        Assert.True(inner.Contains("inner"),
            $"the signal inner of m0.g(0).u should be a row of that scope named inner (P20 (2)); rows: " +
            string.Join(", ", stored.Signals.Select(s => $"{s.Name} @ {s.Scope ?? "(top)"} as {s.Label}")));
        Assert.True(stored.Signals.Any(s => s.Scope is null && s.Name == "a"), "the top's own signals have no scope");
    }

    [Fact]
    public async Task A_stored_run_exports_flat_with_regs_named_with_their_range()
    {
        var run = await RunAsync(Design, "scopes_top", 10);
        var stored = WaveformData.FromJson(WaveformData.FromSignalHistory(run.History).ToJson())!;
        Assert.True(stored.Run is null, "a run read back from its JSON has no engine history");

        string exported = WaveformVcdWriter.Export(stored, new HashSet<string>(), new DateTime(2026, 12, 22));
        Assert.True(exported.Contains(" a[1:0] $end", StringComparison.Ordinal) && exported.Contains("$var reg 2 ", StringComparison.Ordinal)
                    && !exported.Contains("$var wire", StringComparison.Ordinal),
            $"a stored run's vector should be a reg named with its declared range, as GHDL writes it:\n{exported}");
    }
}
