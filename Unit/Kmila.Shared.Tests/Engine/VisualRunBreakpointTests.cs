using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.8 V (M8): a Visual Run paused at tick N shows tick N — its frame has run, the transport
/// (<see cref="VisualRunCoordinator.CurrentTick"/>) says N and the ports show that frame — and
/// resuming continues with tick N+1 instead of running N again. Before, the check ran before the
/// tick, so the pause showed tick N−1. A break at tick 0 still holds the run before the first
/// frame (<see cref="RunTwiceTests"/>). Each failure shows the frames the run produced.
/// </summary>
public class VisualRunBreakpointTests
{
    /// <summary>count goes 1, 2, … 10 one Visual Run frame (10 ns) apart, then the design stops the run.</summary>
    private const string Counter = """
        use std.env.all;
        entity vr_break is
          port (count_o : out integer);
        end entity;
        architecture sim of vr_break is
          signal count : integer := 0;
        begin
          process
          begin
            for i in 1 to 10 loop
              count <= count + 1;
              wait for 10 ns;
            end loop;
            stop;
          end process;
          count_o <= count;
        end architecture;
        """;

    private static string FramesOf(VisualRunCoordinator run)
    {
        var frames = new List<string>();
        for (ulong tick = run.Frames.OldestTick; tick <= run.Frames.NewestTick && run.Frames.Count > 0; tick++)
            if (run.Frames.TryGetByTick(tick) is { } f)
                frames.Add($"{tick}={f.PortValues.GetValueOrDefault("count_o", "?")}");
        return string.Join(' ', frames);
    }

    [Fact]
    public async Task A_pause_at_tick_N_shows_tick_N_and_resuming_continues_with_the_next_tick()
    {
        const ulong breakTick = 3;
        using var run = new VisualRunCoordinator(TestDesigns.LoadTop(Counter, "vr_break")) { Speed = VisualSpeed.Free };
        run.TickBreakpoints.Add(breakTick);
        var hit = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        run.OnBreakpointHit += t => hit.TrySetResult(t);
        string? error = null;
        run.OnError += m => error = m;
        await run.StartAsync();
        try
        {
            bool paused = await Task.WhenAny(hit.Task, Task.Delay(TimeSpan.FromSeconds(20))) == hit.Task;
            Assert.True(paused, $"the run should pause at tick {breakTick}; error=\"{error ?? "null"}\", frames: {FramesOf(run)}");

            // Paused: nothing advances, and what is shown is the break tick's frame.
            await Task.Delay(100);
            ulong shown = run.CurrentTick;
            ulong newest = run.Frames.NewestTick;
            string port = run.LatestPortValue("count_o");
            string? frameValue = run.Frames.TryGetByTick(breakTick)?.PortValues.GetValueOrDefault("count_o");
            Assert.True(hit.Task.Result == breakTick && shown == breakTick && newest == breakTick && run.IsPaused,
                $"paused at tick {breakTick}, the transport and the newest frame should be tick {breakTick} (M8 showed {breakTick - 1}); " +
                $"hit={hit.Task.Result}, CurrentTick={shown}, newest frame={newest}, paused={run.IsPaused}, frames: {FramesOf(run)}");
            Assert.True(frameValue is not null && port == frameValue,
                $"the ports shown while paused should be those of frame {breakTick}; count_o shown=\"{port}\", frame {breakTick}=\"{frameValue ?? "missing"}\", frames: {FramesOf(run)}");

            // Resuming runs tick N+1 next, never tick N again, and the run goes on to the design's end.
            run.Resume();
            var loop = run.WaitForStopAsync();
            bool ended = await Task.WhenAny(loop, Task.Delay(TimeSpan.FromSeconds(20))) == loop;
            string frames = FramesOf(run);
            Assert.True(ended && error is null && run.Frames.TryGetByTick(breakTick + 1) is not null && !run.IsPaused,
                $"after Resume the run should continue with tick {breakTick + 1} and end by itself; ended={ended}, error=\"{error ?? "null"}\", paused={run.IsPaused}, frames: {frames}");
            // Frame k shows count k+1 while the loop counts (ticks 0–9): a tick lost or shifted around the pause breaks it.
            var wrong = Enumerable.Range(0, 10)
                .Where(k => run.Frames.TryGetByTick((ulong)k)?.PortValues.GetValueOrDefault("count_o") != (k + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ToList();
            Assert.True(wrong.Count == 0,
                $"frame k should show count_o = k+1 for ticks 0–9 across the pause (no tick lost or shifted); wrong ticks: {string.Join(',', wrong)}; frames: {frames}");
        }
        finally
        {
            run.Stop();
            await run.WaitForStopAsync();
        }
    }
}
