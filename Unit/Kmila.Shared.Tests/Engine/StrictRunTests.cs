using Interpreter.Services;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 D4: strict or permissive is a rule of each run (<c>EvalContext</c>), not of the process.
/// A strict run (the bench, the GHDL oracles) stops at a width mismatch with GHDL's «bound check
/// failure»; a permissive run (rule 26) aligns the value to the right and goes on — also right after
/// a strict run on the same thread, which before D4 depended on a flag scoped to an async flow.
/// </summary>
public class StrictRunTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity widths is
          port (y : out std_logic_vector(3 downto 0));
        end entity;
        architecture rtl of widths is
        begin
          process
          begin
            y <= "101";
            wait;
          end process;
        end architecture;
        """;

    private static async Task<(string? Error, string? Y)> RunAsync(bool strict)
    {
        var design = TestDesigns.LoadTop(Design, "widths");
        var config = StimulusBuilder.BuildConfig(design, portMoments: null, totalNs: 10, systemClockMhz: 50);
        config.Strict = strict;
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        var y = design.Ports.Single(p => p.Name == "y");
        return (runner.Error, runner.Engine?.History.LastValue(y)?.ToString());
    }

    [Fact]
    public async Task A_strict_run_stops_where_GHDL_stops_and_a_permissive_run_after_it_aligns_the_value()
    {
        var strict = await RunAsync(strict: true);
        var permissive = await RunAsync(strict: false);
        Assert.True(strict.Error?.Contains("bound check failure", StringComparison.Ordinal) == true,
            $"the strict run should stop with GHDL's bound check failure; error: {strict.Error ?? "none"}, y = {strict.Y ?? "null"}");
        Assert.True(permissive.Error is null && permissive.Y == "0101",
            $"the permissive run after it should align \"101\" to \"0101\" without error; error: {permissive.Error ?? "none"}, y = {permissive.Y ?? "null"}");
    }
}
