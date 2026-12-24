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
/// API in ns that stayed for compatibility went at v3.4.0 (UI2-H5); the cases below check the fs
/// paths at instants inside one nanosecond.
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
        Assert.True(a.ValueAtFs(WaveformData.EndOfNs(1)).Value == 1.0, $"«a» at ns 1 (after its 3 ps event) should be 1; transitions: {Times(a)}");
        Assert.True(a.ValueAtFs(WaveformData.EndOfNs(5)).Value == 0.0, $"«a» at the end of ns 5 (after the glitch) should be 0; transitions: {Times(a)}");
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
    public void TimeNs_is_the_nanosecond_that_holds_the_instant()
    {
        // The JSON writes it beside TimeFs for the versions before UI2-B4 (rule 36).
        Assert.True(WaveformTransition.AtFs(6 * FsPerNs - 1, null, null).TimeNs == 5 && WaveformTransition.AtFs(-1, null, null).TimeNs == -1,
            "TimeNs is the nanosecond that holds the instant, rounded toward minus infinity");
    }

    /// <summary>A signal with three changes inside nanosecond 5 (300 ps, 700 ps) and one at 9 ns.</summary>
    private static List<WaveformTransition> SubNs() =>
    [
        WaveformTransition.AtFs(5 * FsPerNs, 0, null),
        WaveformTransition.AtFs(5 * FsPerNs + 300 * FsPerPs, 1, null),
        WaveformTransition.AtFs(5 * FsPerNs + 700 * FsPerPs, 0, null),
        WaveformTransition.AtFs(9 * FsPerNs, 1, null),
    ];

    [Fact]
    public void An_archive_answers_like_the_list_inside_one_nanosecond()
    {
        var mem = new WaveformSignal { Name = "s", DataType = "std_logic", Transitions = SubNs() };
        var arc = new WaveformSignal { Name = "s", DataType = "std_logic", Archive = new FsArchive(SubNs()) };
        foreach (long ps in new long[] { 4999, 5000, 5100, 5300, 5500, 5700, 5900, 8999, 9000, 9500 })
        {
            long fs = ps * FsPerPs;
            Assert.True(mem.TransitionAtOrBeforeFs(fs) == arc.TransitionAtOrBeforeFs(fs),
                $"at {ps} ps the archive should give the list's transition: list {mem.TransitionAtOrBeforeFs(fs)}, archive {arc.TransitionAtOrBeforeFs(fs)}");
        }
        foreach (var (fromPs, toPs, width) in new[] { (5000L, 6000L, 400), (5200L, 5800L, 4), (0L, 10000L, 1), (5301L, 5699L, 50) })
        {
            var (m, r) = (mem.GetWindowFs(fromPs * FsPerPs, toPs * FsPerPs, width), arc.GetWindowFs(fromPs * FsPerPs, toPs * FsPerPs, width));
            Assert.True(m.HaveEntry == r.HaveEntry && m.Entry == r.Entry && m.Points.SequenceEqual(r.Points),
                $"window ({fromPs} ps, {toPs} ps] at {width} points: list entry {m.Entry} known {m.HaveEntry} [{string.Join(", ", m.Points.Select(p => p.TimeFs))}], " +
                $"archive entry {r.Entry} known {r.HaveEntry} [{string.Join(", ", r.Points.Select(p => p.TimeFs))}]");
        }
    }

    [Fact]
    public void A_slice_inside_one_nanosecond_keeps_its_changes()
    {
        var s = new WaveformSignal { Name = "s", DataType = "std_logic", Transitions = SubNs() };
        var w = WaveTraceGeometry.SliceFs(s, 5 * FsPerNs + 200 * FsPerPs, 5 * FsPerNs + 800 * FsPerPs)
            ?? throw new Xunit.Sdk.XunitException("a signal that changes has a slice");
        var got = (w.Entry.TimeFs, w.HaveEntry, string.Join(",", w.Points.Select(p => p.TimeFs)));
        var want = (5 * FsPerNs, true, $"{5 * FsPerNs + 300 * FsPerPs},{5 * FsPerNs + 700 * FsPerPs}");
        Assert.True(got == want,
            $"over [5.2 ns, 5.8 ns] the trace enters with the change of 5 ns and draws 5.3 and 5.7 ns; got entry {got.Item1} known {got.Item2} [{got.Item3}], expected {want}");
    }

    [Fact]
    public void A_glitch_inside_one_nanosecond_is_drawn_where_it_happens()
    {
        // 0 → 1 at 250 ps → 0 at 500 ps over a 1 ns view of 400 units: the same path as 10/20 ns over 40 ns.
        var s = new WaveformSignal
        {
            Name = "g", DataType = "std_logic",
            Transitions = [WaveformTransition.AtFs(0, 0, null), WaveformTransition.AtFs(250 * FsPerPs, 1, null), WaveformTransition.AtFs(500 * FsPerPs, 0, null)],
        };
        var sb = new StringBuilder();
        WaveTraceGeometry.AppendTraceFs(sb, WaveStyle.Kmila, s, s.Transitions[0], true, s.Transitions.Skip(1).ToList(), 0, FsPerNs,
            new TraceBox(0, 0, 400, 40), new TracePaint("#3c82f6", "#111111", "#f59e0b", "#dc2626"), _ => null);
        string svg = sb.ToString();
        Assert.True(svg.Contains("d=\"M 0 36 L 100 36 L 100 4 L 200 4 L 200 36 L 400 36 \"", StringComparison.Ordinal),
            $"the glitch should rise at x 100 (250 ps) and fall at x 200 (500 ps); SVG: {svg}");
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

    /// <summary>An on-disk history in fs, as <see cref="ITransitionArchive"/> is since v3.4.0.</summary>
    private sealed class FsArchive(List<WaveformTransition> items) : ITransitionArchive
    {
        public long Count => items.Count;
        public WaveformTransition? LastAtOrBeforeFs(long fs)
        {
            WaveformTransition? found = null;
            foreach (var t in items) if (t.TimeFs <= fs) found = t;
            return found;
        }
        public IEnumerable<WaveformTransition> ReadRangeFs(long fromFs, long toFs) => items.Where(t => t.TimeFs >= fromFs && t.TimeFs <= toFs);
    }
}
