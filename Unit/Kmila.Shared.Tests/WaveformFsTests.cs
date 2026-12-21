using System.Text;
using Kmila.Shared.Models;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Vcd;
using Kmila.Shared.Services.Waveform;
using static Kmila.Shared.Tests.Engine.EngineHarness;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-B4 (queue P2): the waveform keeps every instant in femtoseconds, as the engine runs. Before,
/// the viewer floored each instant to a whole nanosecond and kept the last value of each ns, so an
/// <c>after 3 ps</c> was drawn at the start of its ns and a glitch inside one ns disappeared. The
/// API in ns stays for compatibility (rule 34 of the handoff) with the meaning it had.
/// </summary>
public class WaveformFsTests
{
    private const long FsPerNs = Interpreter.Vhdl.Models.PhysicalTime.FsPerNs;
    private const long FsPerPs = Interpreter.Vhdl.Models.PhysicalTime.FsPerPs;

    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity ps_steps is
        end entity;

        architecture sim of ps_steps is
          signal a : std_logic := '0';
          signal b : std_logic_vector(3 downto 0) := "0000";
          signal n : integer := 0;
        begin
          process
          begin
            wait for 1 ns;
            a <= '1' after 3 ps;
            b <= "0101" after 250 ps;
            wait for 2 ns;
            a <= '0';
            n <= 7 after 500 ps;
            wait for 2 ns;
            a <= '1' after 100 ps, '0' after 600 ps;
            wait;
          end process;
        end architecture;
        """;

    private static readonly Lazy<Task<HeadlessRunResult>> Run = new(() => RunAsync(Design, "ps_steps", 10));

    private static async Task<WaveformSignal> Row(string name)
    {
        var wf = WaveformData.FromSignalHistory((await Run.Value).History);
        return wf.Signals.SingleOrDefault(s => s.Name == name)
            ?? throw new Xunit.Sdk.XunitException($"no waveform row «{name}»; rows: {string.Join(", ", wf.Signals.Select(s => s.Name))}");
    }

    private static string Times(WaveformSignal s) =>
        string.Join(", ", s.Transitions.Select(t => $"{t.TimeFs} fs={t.Value?.ToString() ?? t.Label ?? "?"}"));

    [Fact]
    public async Task Each_instant_is_kept_in_femtoseconds()
    {
        var a = await Row("a");
        long[] expected = [0, FsPerNs + 3 * FsPerPs, 3 * FsPerNs, 5 * FsPerNs + 100 * FsPerPs, 5 * FsPerNs + 600 * FsPerPs];
        Assert.True(a.Transitions.Select(t => t.TimeFs).SequenceEqual(expected),
            $"«a» should change at {string.Join(", ", expected)} fs (the 3 ps delay and the glitch inside ns 5 kept); got {Times(a)}");

        var b = await Row("b");
        Assert.True(b.Transitions.Any(t => t.TimeFs == FsPerNs + 250 * FsPerPs && t.Bits == "0101"),
            $"«b» should become 0101 at 1.25 ns ({FsPerNs + 250 * FsPerPs} fs); got {Times(b)}");
    }

    [Fact]
    public async Task A_query_in_ns_reads_the_end_of_that_ns_as_before()
    {
        // The grade samples whole ns: the value once every event of that ns has happened,
        // which is what the viewer kept when it collapsed each ns to its last value.
        var a = await Row("a");
        Assert.True(a.ValueAtNs(1).Value == 1.0, $"«a» at ns 1 (after its 3 ps event) should be 1; transitions: {Times(a)}");
        Assert.True(a.ValueAtNs(5).Value == 0.0, $"«a» at the end of ns 5 (after the glitch) should be 0; transitions: {Times(a)}");
        Assert.True(a.ValueAtFs(5 * FsPerNs + 300 * FsPerPs).Value == 1.0,
            $"«a» at 5.3 ns, inside the glitch, should be 1 now that the instants are kept; transitions: {Times(a)}");
        Assert.True(a.ValueAtFs(FsPerNs + 2 * FsPerPs).Value == 0.0,
            $"«a» at 1.002 ns, before its 3 ps delay, should still be 0; transitions: {Times(a)}");
    }

    [Fact]
    public async Task The_trace_draws_the_change_at_its_instant()
    {
        var a = await Row("a");
        // View [1 ns, 2 ns] on 1000 px: the change at 1.003 ns lands at x = 3.
        var w = WaveTraceGeometry.SliceFs(a, FsPerNs, 2 * FsPerNs)
            ?? throw new Xunit.Sdk.XunitException($"«a» has no trace in [1 ns, 2 ns]; transitions: {Times(a)}");
        Assert.True(w.HaveEntry && w.Entry.TimeFs == 0 && w.Points.Count == 1 && w.Points[0].TimeFs == FsPerNs + 3 * FsPerPs,
            $"the slice of [1 ns, 2 ns] should enter at 0 fs and hold one change at 1.003 ns; got entry {w.Entry.TimeFs} fs ({w.HaveEntry}), points {string.Join(", ", w.Points.Select(p => p.TimeFs))}");

        var sb = new StringBuilder();
        WaveTraceGeometry.AppendTraceFs(sb, WaveStyle.Kmila, a, w.Entry, w.HaveEntry, w.Points, FsPerNs, 2 * FsPerNs,
            new TraceBox(0, 0, 1000, 40), new TracePaint("#000", "#000", "#f59e0b", "#f00"), _ => null);
        string svg = sb.ToString();
        Assert.True(svg.Contains("L 3 ", StringComparison.Ordinal),
            $"the step of «a» should be drawn at x = 3 (1.003 ns in a 1 ns view of 1000 px); svg: {svg}");
    }

    [Fact]
    public async Task The_viewer_vcd_has_the_engines_changes()
    {
        var run = await Run.Value;
        var wf = WaveformData.FromSignalHistory(run.History);
        string[] names = ["a", "b", "n"];
        var shown = wf.Signals.Where(s => names.Contains(s.Name)).ToList();
        string viewerText = WaveformVcdWriter.Build(shown, new DateTime(2026, 12, 11));
        string engineText = run.History.ExportToVcd("ps_steps");

        var viewer = VcdReader.Parse(viewerText);
        var engine = VcdReader.Parse(engineText);
        Assert.True(viewer.TimescaleFs == FsPerPs,
            $"every instant is a whole picosecond, so the viewer's VCD should use 1ps like the engine's; got {viewer.TimescaleFs} fs per unit:\n{viewerText}");

        var diffs = WaveformComparer.Compare(engine, viewer, new CompareOptions { Signals = names, InitialValue = "U" });
        Assert.True(diffs.Count == names.Length && diffs.All(d => d.Equal),
            $"the viewer's VCD should hold the engine's changes for {string.Join(", ", names)}:\n" +
            string.Join("\n", diffs.Where(d => !d.Equal).Select(d => d.Describe("engine", "viewer"))) +
            $"\n--- engine ---\n{engineText}\n--- viewer ---\n{viewerText}");
    }

    [Fact]
    public void Json_writes_fs_and_still_reads_the_ns_of_runs_saved_before()
    {
        const string old = """{"TotalFs":50000000,"Signals":[{"Name":"q","DataType":"std_logic","BitWidth":1,"PortType":"OUT","Transitions":[{"TimeNs":0,"Value":0},{"TimeNs":40,"Value":1}]}]}""";
        var read = WaveformData.FromJson(old) ?? throw new Xunit.Sdk.XunitException($"a run saved before UI2-B4 should still read: {old}");
        var q = read.Signals.Single();
        Assert.True(q.Transitions.Select(t => t.TimeFs).SequenceEqual([0L, 40 * FsPerNs]),
            $"the TimeNs of a saved run should read as whole ns in fs; got {Times(q)}");

        var data = new WaveformData
        {
            TotalFs = 2 * (ulong)FsPerNs,
            Signals = [new WaveformSignal { Name = "q", Transitions = [WaveformTransition.AtFs(0, 0, null), WaveformTransition.AtFs(FsPerNs + 3 * FsPerPs, 1, null)] }],
        };
        string json = data.ToJson();
        // Since 2026-12-12 (rule 36, decision of the user) TimeNs is written too, for the versions that read only it.
        Assert.True(json.Contains("\"TimeFs\":1003000,\"TimeNs\":1,", StringComparison.Ordinal),
            $"the JSON should write TimeFs (1003000 for 1.003 ns) and the TimeNs that holds it (1); got {json}");
        var back = WaveformData.FromJson(json)!.Signals.Single();
        Assert.True(back.Transitions.SequenceEqual(data.Signals[0].Transitions),
            $"a run should come back from its JSON with the same instants; wrote {Times(data.Signals[0])}, read {Times(back)}");
    }

    [Fact]
    public void The_ns_compatibility_means_what_it_meant()
    {
        var ns = new WaveformTransition(5, 1, "x", 7, "1");
        var fs = WaveformTransition.AtFs(5 * FsPerNs, 1, "x", 7, "1");
        Assert.True(ns == fs, $"new WaveformTransition(5 ns, …) should be the transition at {5 * FsPerNs} fs; got {ns} vs {fs}");
        Assert.True(WaveformTransition.AtFs(6 * FsPerNs - 1, null, null).TimeNs == 5 && WaveformTransition.AtFs(-1, null, null).TimeNs == -1,
            "TimeNs is the nanosecond that holds the instant, rounded toward minus infinity");

        // An archive written in ns (as the existing tests write theirs) answers the fs queries exactly.
        var archive = new NsArchive([new WaveformTransition(5, 1, null), new WaveformTransition(6, 0, null), new WaveformTransition(9, 1, null)]);
        ITransitionArchive view = archive;
        Assert.True(view.LastAtOrBeforeFs(5 * FsPerNs + 500 * FsPerPs)?.TimeNs == 5 && view.LastAtOrBeforeFs(5 * FsPerNs - 1) is null,
            "an ns archive: at 5.5 ns the transition of ns 5 is in effect; just before 5 ns there is none");
        var range = view.ReadRangeFs(5 * FsPerNs + 1, 9 * FsPerNs).Select(t => t.TimeNs).ToList();
        Assert.True(range.SequenceEqual([6L, 9L]), $"an ns archive read over (5 ns, 9 ns] in fs should give ns 6 and 9; got {string.Join(", ", range)}");
    }

    [Theory]
    [InlineData(0L, "0 ns")]
    [InlineData(40_000_000L, "40 ns")]
    [InlineData(1_500_000_000L, "1.5 µs")]
    [InlineData(1_234_000_000L, "1.23 µs")]
    [InlineData(2_000_000_000_000L, "2 ms")]
    [InlineData(1_000_000_000_000_000L, "1 s")]
    [InlineData(1_003_000L, "1.003 ns")]
    [InlineData(2_500_000L, "2.5 ns")]
    [InlineData(250_000L, "250 ps")]
    [InlineData(3L, "3 fs")]
    public void One_time_text_for_whole_and_sub_ns_instants(long fs, string text)
    {
        string got = WaveformData.FormatTime(fs);
        Assert.True(got == text, $"FormatTime({fs} fs) should read «{text}» (a whole ns as the viewer always wrote it); got «{got}»");
    }

    [Fact]
    public void The_ruler_keeps_whole_ns_and_goes_below_them_when_zoomed()
    {
        var whole = Enumerable.Range(0, 4).Select(i => WaveformData.RulerTickFs(0, 40 * FsPerNs, i, 3)).ToList();
        Assert.True(whole.SequenceEqual([0L, 13 * FsPerNs, 26 * FsPerNs, 40 * FsPerNs]),
            $"a 40 ns view in 3 divisions should tick at whole ns as before (0, 13, 26, 40 ns); got {string.Join(", ", whole)}");
        var deep = Enumerable.Range(0, 5).Select(i => WaveformData.FormatTime(WaveformData.RulerTickFs(0, 2 * FsPerNs, i, 4))).ToList();
        Assert.True(deep.SequenceEqual(["0 ns", "500 ps", "1 ns", "1.5 ns", "2 ns"]),
            $"a 2 ns view in 4 divisions should tick every 500 ps; got {string.Join(", ", deep)}");
    }

    /// <summary>An on-disk history written in ns only, like the archives of the existing tests.</summary>
    private sealed class NsArchive(List<WaveformTransition> items) : ITransitionArchive
    {
        public long Count => items.Count;
        public WaveformTransition? LastAtOrBefore(long ns)
        {
            WaveformTransition? found = null;
            foreach (var t in items) if (t.TimeNs <= ns) found = t;
            return found;
        }
        public IEnumerable<WaveformTransition> ReadRange(long fromNs, long toNs) => items.Where(t => t.TimeNs >= fromNs && t.TimeNs <= toNs);
    }
}
