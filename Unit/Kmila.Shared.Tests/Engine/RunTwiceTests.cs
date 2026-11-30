using Interpreter.Services;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 D1a: running the same compiled design again starts from the values it was declared
/// with, not from the last run's final values ("Run again" without recompiling): two runs of one
/// <see cref="Interpreter.Ir.IrDesign"/> give the same VCD. Each failure shows both dumps.
/// </summary>
public class RunTwiceTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity run_twice is
          port (clk : in std_logic; done_o : out std_logic; count_o : out integer);
        end entity;
        architecture rtl of run_twice is
          signal done : std_logic := '0';
          signal count : integer := 3;
        begin
          process (clk)
            variable steps : integer := 0;
          begin
            if rising_edge(clk) then
              steps := steps + 1;
              count <= count + 1;
              if steps = 2 then
                done <= '1';
              end if;
            end if;
          end process;
          done_o <= done;
          count_o <= count;
        end architecture;
        """;

    private static async Task<string> RunAsync(Interpreter.Ir.IrDesign design)
    {
        var config = StimulusBuilder.BuildConfig(design, portMoments: null, totalNs: 100, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run failed: {runner.Error}");
        var vcd = runner.Engine!.History.ExportToVcd("run_twice");
        // The $date block is the only part that may differ between two runs.
        return string.Join('\n', vcd.Split('\n').SkipWhile(l => !l.StartsWith("$timescale", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_second_run_of_the_same_design_starts_from_the_declared_values()
    {
        var design = TestDesigns.LoadTop(Design, "run_twice");
        string first = await RunAsync(design);
        string second = await RunAsync(design);
        Assert.True(first == second,
            $"the second run of the same design differs from the first (it started from the first run's final values?)\n--- first ---\n{first}\n--- second ---\n{second}");
        int instants = System.Text.RegularExpressions.Regex.Matches(first, @"^#\d+", System.Text.RegularExpressions.RegexOptions.Multiline).Count;
        Assert.True(instants > 1, $"the run should change values after time 0 (instants dumped: {instants}):\n{first}");
    }
}
