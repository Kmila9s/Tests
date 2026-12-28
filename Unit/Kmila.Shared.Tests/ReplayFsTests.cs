using System.Globalization;
using System.Text.Json;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using static Kmila.Shared.Tests.Engine.EngineHarness;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-B4b: the rest of the viewer in femtoseconds. The step-by-step replay keeps each instant (two
/// changes inside one nanosecond are two steps, and a step's values are the waveform's at the step's
/// instant); the full view of a run shorter than 1 ns ends one unit of its own length past it; and
/// the ruler writes every label to the resolution it can tell apart.
/// </summary>
public class ReplayFsTests
{
    private const long FsPerNs = Interpreter.Vhdl.Models.PhysicalTime.FsPerNs;
    private const long FsPerPs = Interpreter.Vhdl.Models.PhysicalTime.FsPerPs;

    /// <summary>The design of <see cref="WaveformFsTests"/>: changes at 1.003, 1.25, 3, 3.5, 5.1 and 5.6 ns.</summary>
    private const string SubNs = """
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

    /// <summary>A design whose every change falls on a whole nanosecond.</summary>
    private const string WholeNs = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity ns_steps is
        end entity;

        architecture sim of ns_steps is
          signal q : std_logic := '0';
        begin
          process
          begin
            wait for 2 ns;
            q <= '1';
            wait for 3 ns;
            q <= '0' after 1 ns;
            wait;
          end process;
        end architecture;
        """;

    private static readonly Lazy<Task<WaveformData>> SubNsWave = new(async () =>
        WaveformData.FromSignalHistory((await RunAsync(SubNs, "ps_steps", 10)).History));

    private static readonly Lazy<Task<WaveformData>> WholeNsWave = new(async () =>
        WaveformData.FromSignalHistory((await RunAsync(WholeNs, "ns_steps", 10)).History));

    private static ExecutionTimelineDoc Replay(WaveformData wf, string code) =>
        ReplayBuilder.Build(wf, code)
        ?? throw new Xunit.Sdk.XunitException($"ReplayBuilder gave no replay for rows {string.Join(", ", wf.Signals.Select(s => s.Name))}");

    private static string Steps(ExecutionTimelineDoc doc) =>
        string.Join("; ", doc.Steps.Select(s => $"T={s.T} TFs={s.TFs?.ToString(CultureInfo.InvariantCulture) ?? "null"} " +
            string.Join(",", s.Signals.Select(kv => $"{kv.Key}={kv.Value}"))));

    [Fact]
    public async Task Each_instant_is_its_own_step()
    {
        var doc = Replay(await SubNsWave.Value, SubNs);
        long[] expected =
        [
            0, FsPerNs + 3 * FsPerPs, FsPerNs + 250 * FsPerPs, 3 * FsPerNs, 3 * FsPerNs + 500 * FsPerPs,
            5 * FsPerNs + 100 * FsPerPs, 5 * FsPerNs + 600 * FsPerPs,
        ];
        var got = doc.Steps.Select(s => s.InstantFs).ToList();
        Assert.True(got.SequenceEqual(expected),
            $"the replay of ps_steps should have one step per instant ({string.Join(", ", expected)} fs), the two changes of ns 1 and of ns 5 apart; got {Steps(doc)}");
        Assert.True(doc.Steps.All(s => s.TFs is { } fs && s.T == WaveformData.NsFloor(fs)),
            $"every step should carry its instant (TFs) and, as T, the nanosecond that holds it; got {Steps(doc)}");
    }

    [Fact]
    public async Task A_step_shows_the_waveform_at_its_instant()
    {
        var wf = await SubNsWave.Value;
        var doc = Replay(wf, SubNs);
        var a = wf.Signals.Single(s => s.Name == "a");
        foreach (var step in doc.Steps)
        {
            var (value, _) = a.ValueAtFs(step.InstantFs);
            string expected = value == 1.0 ? "1" : value == 0.0 ? "0" : "U";
            Assert.True(step.Signals.TryGetValue("a", out var shown) && shown == expected,
                $"at the step of {WaveformData.FormatTime(step.InstantFs)} «a» should read {expected}, the waveform's value at that instant; got «{shown}». Steps: {Steps(doc)}");
        }
        // Inside the glitch of ns 5 (1 from 5.1 ns to 5.6 ns): before, the step was the whole ns and read its end, 0.
        var glitch = doc.Steps.Single(s => s.InstantFs == 5 * FsPerNs + 100 * FsPerPs);
        Assert.True(glitch.Signals["a"] == "1",
            $"the step at 5.1 ns is inside the glitch of «a», which reads 1; got «{glitch.Signals["a"]}». Steps: {Steps(doc)}");
    }

    [Fact]
    public async Task A_run_in_whole_ns_steps_as_before()
    {
        var wf = await WholeNsWave.Value;
        var doc = Replay(wf, WholeNs);
        long[] ns = [0, 2, 6];
        Assert.True(doc.Steps.Select(s => s.T).SequenceEqual(ns),
            $"a run of whole nanoseconds should step at the same ns as before ({string.Join(", ", ns)}); got {Steps(doc)}");
        Assert.True(doc.Steps.All(s => s.InstantFs == WaveformData.StartOfNs(s.T)),
            $"in a run of whole nanoseconds each step's instant is the start of its ns, where the cursor went before; got {Steps(doc)}");
    }

    [Fact]
    public void A_lesson_step_has_no_instant_and_reads_its_ordinal()
    {
        var step = JsonSerializer.Deserialize<TimelineStep>("""{"t":3,"highlightLines":[2],"signals":{"a":"1"}}""")
            ?? throw new Xunit.Sdk.XunitException("the lesson step did not deserialize");
        Assert.True(step.TFs is null && step.InstantFs == 3 * FsPerNs,
            $"a hand-authored step (no \"tfs\") keeps TFs null and reads the start of ns T; got TFs={step.TFs}, InstantFs={step.InstantFs}");
        string json = JsonSerializer.Serialize(step);
        Assert.True(!json.Contains("tfs", StringComparison.Ordinal),
            $"a step without an instant should not write \"tfs\", so the lesson JSON stays as it is; got {json}");
    }

    [Theory]
    [InlineData(5 * FsPerPs, 6 * FsPerPs)]
    [InlineData(800L, 801L)]
    [InlineData(0L, FsPerNs)]
    [InlineData(40 * FsPerNs, 41 * FsPerNs)]
    [InlineData(40 * FsPerNs + 500 * FsPerPs, 41 * FsPerNs)]
    public void The_full_view_ends_one_unit_of_the_runs_length_past_it(long totalFs, long viewEndFs)
    {
        var wf = new WaveformData { TotalFs = (ulong)totalFs };
        Assert.True(wf.ViewEndFs == viewEndFs,
            $"a run of {WaveformData.FormatTime(totalFs)} should open its view to {WaveformData.FormatTime(viewEndFs)} " +
            $"(1 ns past a run of at least 1 ns, as before; 1 ps or 1 fs past a shorter one); got {WaveformData.FormatTime(wf.ViewEndFs)}");
    }

    [Theory]
    [InlineData(1_234_000_000L, FsPerNs, "1.234 µs")]
    [InlineData(1_234_000_000L, 10_000_000_000L, "1 µs")]
    [InlineData(13_451_000L, 10 * FsPerPs, "13.45 ns")]
    [InlineData(833_333_000_000L, 10_000_000_000L, "833 µs")]
    [InlineData(1_003_000L, FsPerPs, "1.003 ns")]
    [InlineData(1_250_000L, 10 * FsPerPs, "1.25 ns")]
    [InlineData(250_000L, 1L, "250 ps")]
    [InlineData(3L, 1L, "3 fs")]
    [InlineData(0L, FsPerNs, "0 ns")]
    public void A_time_is_written_to_the_resolution_it_is_read_at(long fs, long resolutionFs, string text)
    {
        string got = WaveformData.FormatTime(fs, resolutionFs);
        Assert.True(got == text, $"FormatTime({fs} fs) at a resolution of {resolutionFs} fs should read «{text}»; got «{got}»");
    }

    [Fact]
    public void Every_label_of_a_ruler_reads_its_tick_exactly()
    {
        // A 2.5 µs view of whole ns, 12 divisions, 800 px: ticks at 208, 416, 625, 833, 1041… ns. Before, a tick
        // of 1 µs or more was written with two decimals (1041 ns read «1.04 µs») and a sub-ns one with three.
        const int divisions = 12, width = 800;
        long end = 2_500 * FsPerNs;
        var wrong = new List<string>();
        for (int i = 0; i <= divisions; i++)
        {
            long tick = WaveformData.RulerTickFs(0, end, i, divisions);
            string label = WaveformData.RulerLabel(0, end, i, divisions, width);
            if (ParseFs(label) != tick) wrong.Add($"division {i}: tick {tick} fs, label «{label}»");
        }
        Assert.True(wrong.Count == 0, $"every label of a 2.5 µs ruler should read its tick exactly (resolution 1 ns):\n{string.Join("\n", wrong)}");

        var deep = Enumerable.Range(0, 5).Select(i => WaveformData.RulerLabel(0, 2 * FsPerNs, i, 4, width)).ToList();
        Assert.True(deep.SequenceEqual(["0 ns", "500 ps", "1 ns", "1.5 ns", "2 ns"]),
            $"a 2 ns ruler in 4 divisions should read as it did (0 ns, 500 ps, 1 ns, 1.5 ns, 2 ns); got {string.Join(", ", deep)}");
    }

    private static long ParseFs(string label)
    {
        var parts = label.Split(' ');
        decimal n = decimal.Parse(parts[0], CultureInfo.InvariantCulture);
        decimal per = parts[1] switch
        {
            "s" => 1_000_000_000_000_000m, "ms" => 1_000_000_000_000m, "µs" => 1_000_000_000m,
            "ns" => FsPerNs, "ps" => FsPerPs, "fs" => 1m,
            _ => throw new Xunit.Sdk.XunitException($"unknown unit in the label «{label}»"),
        };
        return (long)(n * per);
    }
}
