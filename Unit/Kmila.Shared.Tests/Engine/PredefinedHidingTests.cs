using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.8 S «L5» (LRM 12.3): a function the design declares hides the predefined one of that name only where a call sees
/// it. Here a package declares its own <c>maximum</c> (it returns its first argument, so the result tells which ran).
/// Without <c>use work.l5_pkg.all</c> only the predefined <c>maximum</c> (VHDL-2008) is visible: GHDL 6 gives 5, and
/// before v3.2.8 Kmila took the package's (2) with a wrong GHDL-NOT-VISIBLE warning. With the <c>use</c>, the explicit
/// declaration hides the predefined one: GHDL gives 2. Goldens from <c>ghdl --std=08</c> (2026-12-13).
/// </summary>
public class PredefinedHidingTests
{
    private const string Package = """
        package l5_pkg is
          function maximum(l, r : integer) return integer;
        end package;
        package body l5_pkg is
          function maximum(l, r : integer) return integer is
          begin
            return l;  -- deliberately the first argument: tells which function ran
          end function;
        end package body;
        """;

    private static string Top(string context) => $$"""
        {{context}}
        entity l5_top is
        end entity;
        architecture sim of l5_top is
          signal y : integer := 0;
        begin
          y <= maximum(2, 5);
        end architecture;
        """;

    private static async Task<string> FinalYAsync(string source)
    {
        var design = TestDesigns.LoadTop(source, "l5_top");
        var config = StimulusBuilder.BuildConfig(design, portMoments: null, totalNs: 10, systemClockMhz: 50);
        using var runner = new Interpreter.Services.SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run failed: {runner.Error}");
        var vcd = runner.Engine!.History.ExportToVcd("l5_top");
        // y is the only signal: its last vector value is the result (a VCD integer dump, in binary).
        string? last = vcd.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('b'))?.Split(' ')[0][1..];
        return last is null ? $"no value in\n{vcd}" : Convert.ToInt32(last, 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task A_package_function_no_use_clause_makes_visible_does_not_hide_the_predefined_one()
    {
        string y = await FinalYAsync(Package + Top("-- no use clause: only the predefined maximum is visible"));
        Assert.True(y == "5", $"without `use work.l5_pkg.all` maximum(2, 5) is the predefined one: GHDL gives 5; Kmila gave {y}");
    }

    [Fact]
    public async Task A_visible_declaration_hides_the_predefined_one()
    {
        string y = await FinalYAsync(Package + Top("use work.l5_pkg.all;"));
        Assert.True(y == "2", $"with `use work.l5_pkg.all` the package's maximum hides the predefined one: GHDL gives 2; Kmila gave {y}");
    }
}
