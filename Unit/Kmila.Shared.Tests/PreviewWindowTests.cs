using Kmila.Shared.Models;
using Kmila.Shared.Services.Waveform;
using static Interpreter.Vhdl.Models.PhysicalTime;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-E4: Inicio's miniature of a run (WavePreview) shows the whole run when it reads well, else its last stretch,
/// short enough that no row changes more than <see cref="PreviewWindow.MaxChanges"/> times in it.
/// </summary>
public class PreviewWindowTests
{
    /// <summary>A row that toggles every <paramref name="periodNs"/> ns from <paramref name="firstNs"/>, <paramref name="count"/> times.</summary>
    private static WaveformSignal Toggling(string name, long firstNs, long periodNs, int count) => new()
    {
        Name = name,
        Transitions = [.. Enumerable.Range(0, count).Select(i => WaveformTransition.AtFs((firstNs + i * periodNs) * FsPerNs, i % 2, null))],
    };

    [Fact]
    public void A_short_run_is_shown_whole()
    {
        var rows = new[] { Toggling("clk", 0, 10, PreviewWindow.MaxChanges), Toggling("q", 5, 40, 3) };
        var (start, end) = PreviewWindow.For(rows, 1_000 * FsPerNs);
        Assert.True(start == 0 && end == 1_000 * FsPerNs,
            $"rows with at most {PreviewWindow.MaxChanges} changes should show the whole run [0, 1000 ns]; got [{start}, {end}] fs");
    }

    [Fact]
    public void A_long_run_shows_its_last_stretch_with_at_most_MaxChanges_changes_per_row()
    {
        // A 10 ns clock over 1 ms: 100 000 changes would run together in 400 px.
        var clk = Toggling("clk", 0, 10, 100_000);
        long end = 1_000_000 * FsPerNs;
        var (start, _) = PreviewWindow.For([clk], end);
        long expected = clk.Transitions[^PreviewWindow.MaxChanges].TimeFs;
        int shown = clk.Transitions.Count(t => t.TimeFs > start && t.TimeFs <= end);
        Assert.True(start == expected && shown < PreviewWindow.MaxChanges,
            $"the window should start at the clock's {PreviewWindow.MaxChanges}-th change from the end ({expected} fs) " +
            $"and show fewer than {PreviewWindow.MaxChanges} changes after its entry; got start {start} fs with {shown} changes");
    }

    [Fact]
    public void The_busiest_row_near_the_end_sets_the_start_and_every_row_is_known_across_the_window()
    {
        // A saved run keeps the tail of a long run: the counter's kept changes begin late (900 µs),
        // the clock's earlier; the window must not start before the counter's first kept change.
        long end = 1_000_000 * FsPerNs;
        var clk = Toggling("clk", 999_000, 10, 100);           // last 1 µs, 100 changes
        var count = Toggling("count", 900_000, 50, 2_000);      // from 900 µs, every 50 ns
        var flag = Toggling("done", 999_990, 1, 2);             // two changes near the end: not busy
        var (start, _) = PreviewWindow.For([clk, count, flag], end);
        long latest = Math.Max(clk.Transitions[^PreviewWindow.MaxChanges].TimeFs, count.Transitions[^PreviewWindow.MaxChanges].TimeFs);
        Assert.True(start == latest && start >= count.Transitions[0].TimeFs && start >= clk.Transitions[0].TimeFs,
            $"the start should be the latest busy row's {PreviewWindow.MaxChanges}-th change from the end ({latest} fs), " +
            $"after every busy row's first kept change (clk {clk.Transitions[0].TimeFs}, count {count.Transitions[0].TimeFs}); got {start} fs");
    }
}
