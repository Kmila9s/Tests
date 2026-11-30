using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.2.4 B: Visual Run stops where the design ends the simulation — before, it ignored
/// <c>std.env.stop</c> and kept ticking. A stop or finish is announced with its instant
/// (<see cref="VisualRunCoordinator.OnEnded"/>), a <c>severity failure</c> as a runtime
/// error with its instant, line and message (<see cref="VisualRunCoordinator.OnError"/>).
/// </summary>
public class VisualRunEndTests
{
    /// <summary>n counts 1, 2, 3… every 10 ns (one Visual Run frame); the run ends in the delta that sees n = 3 (20 ns, frame 2).</summary>
    private static string Design(string ending) => $"""
        use std.env.all;
        entity vr_end is
          port (q : out integer);
        end entity;
        architecture sim of vr_end is
          signal n : integer := 0;
        begin
          process
          begin
            for i in 1 to 9 loop
              n <= i;
              wait for 10 ns;
            end loop;
            wait;
          end process;
          q <= n;
          process
          begin
            wait until n = 3;
            {ending}
          end process;
        end architecture;
        """;

    [Theory]
    [InlineData("stop;", "The simulation ended at 20 ns: simulation stopped", null)]
    [InlineData("finish;", "The simulation ended at 20 ns: simulation finished", null)]
    [InlineData("report \"n reached 3\" severity failure;", null, "Runtime error: vr_end.vhdl:20:@20ns:(report failure): n reached 3")]
    public async Task The_run_stops_on_the_frame_the_design_ends_it(string ending, string? endedMessage, string? errorMessage)
    {
        using var run = new VisualRunCoordinator(TestDesigns.LoadTop(Design(ending))) { Speed = VisualSpeed.Free };
        string? ended = null, error = null;
        run.OnEnded += m => ended = m;
        run.OnError += m => error = m;

        await run.StartAsync();
        var loop = run.WaitForStopAsync();
        bool stopped = await Task.WhenAny(loop, Task.Delay(TimeSpan.FromSeconds(20))) == loop;
        if (!stopped) run.Stop();

        Assert.True(stopped, $"'{ending}' at 20 ns must stop the loop by itself; it was still running at frame {run.CurrentTick}");
        Assert.True((run.CurrentTick, ended, error) == (2UL, endedMessage, errorMessage),
            $"'{ending}': expected the last frame 2 (20 ns), ended \"{endedMessage ?? "null"}\", error \"{errorMessage ?? "null"}\"; " +
            $"got frame {run.CurrentTick}, ended \"{ended ?? "null"}\", error \"{error ?? "null"}\"");
    }
}
