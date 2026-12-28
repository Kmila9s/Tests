using System.Diagnostics;
using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// A host's wall-clock limit (<see cref="HeadlessRunOptions.WallTimeoutMs"/>) stops a run even inside a statement loop that never
/// reaches a wait: the executor checks the stop every few thousand statements, so the run does not wait for the loop to end.
/// </summary>
public sealed class RunStopTests
{
    // Two billion iterations with no wait: minutes of work, so only the stop can end it in seconds.
    private const string LongLoop = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity top is
        end entity;

        architecture a of top is
          signal s : integer := 0;
        begin
          process
            variable v : integer := 0;
          begin
            for i in 0 to 2000000000 loop
              v := (v + 1) mod 7;
            end loop;
            s <= v;
            wait;
          end process;
        end architecture;
        """;

    [Fact]
    public async Task The_wall_clock_limit_stops_a_loop_that_never_waits()
    {
        var clock = Stopwatch.StartNew();
        var run = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["l.vhd"] = LongLoop }, "top", 10, wallTimeoutMs: 1000);
        clock.Stop();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20),
            $"a 1 s wall-clock limit must stop the loop of two billion iterations within seconds; it took {clock.Elapsed.TotalSeconds:F1} s " +
            $"(engine error: {run.EngineError ?? "none"})");
    }
}
