using Interpreter.Services;
using Xunit;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// M4 from the UI (v3.2.7): the engine's VCD of some signals only, for the waveform viewer's export of what it shows,
/// and the two choices every VCD writer shares (<see cref="VcdFormat"/>).
/// </summary>
public class VcdExportTests
{
    private const string TwoSignals = """
        entity t is end;
        architecture a of t is
          signal x, y : bit := '0';
        begin
          process begin
            wait for 1 ns; x <= '1';
            wait for 1 ns; y <= '1';
            wait for 1 ns; x <= '0';
            wait;
          end process;
        end;
        """;

    [Fact]
    public async Task A_vcd_of_some_signals_has_only_them_with_the_changes_of_the_whole_dump()
    {
        var run = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["t.vhdl"] = TwoSignals }, "t", 5);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        string all = run.History.ExportToVcd("t"), onlyX = run.History.ExportToVcd("t", ["X"]);

        static List<string> Vars(string vcd) => vcd.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("$var", StringComparison.Ordinal)).ToList();
        var vars = Vars(onlyX);
        Assert.True(vars.Count == 1 && vars[0].EndsWith(" x $end", StringComparison.Ordinal),
            $"filtered by \"X\" (case ignored) the VCD declares only x; it declares:\n{string.Join("\n", vars)}");

        // x's changes, by instant, in each dump (its identifier in each).
        static List<string> Changes(string vcd, string name)
        {
            string id = Vars(vcd).Single(v => v.EndsWith($" {name} $end", StringComparison.Ordinal)).Split(' ')[3];
            var result = new List<string>();
            string time = "";
            foreach (var line in vcd.Split('\n').Select(l => l.Trim()))
                if (line.StartsWith('#')) time = line;
                else if (line.Length > 1 && line[1..] == id) result.Add($"{time} {line[0]}");
            return result;
        }
        var want = Changes(all, "x");
        var got = Changes(onlyX, "x");
        Assert.True(want.SequenceEqual(got), $"x must change at the same instants as in the whole dump.\nwhole: {string.Join(", ", want)}\nfiltered: {string.Join(", ", got)}");
        string Scale(string vcd) => vcd.Split("$timescale")[1].Split("$end")[0].Trim();
        Assert.True(Scale(all) == Scale(onlyX), $"the time unit must be the whole run's: {Scale(all)}; filtered: {Scale(onlyX)}");
    }

    [Theory]
    [InlineData(0, "!")]
    [InlineData(93, "~")]
    [InlineData(94, "!!")]
    [InlineData(95, "!\"")]
    [InlineData(94 + 94 * 94, "!!!")]
    public void A_column_identifier_is_a_base_94_numeral_of_printable_characters(int index, string expected)
    {
        string id = VcdFormat.Id(index);
        Assert.True(id == expected, $"VcdFormat.Id({index}) must be \"{expected}\"; it is \"{id}\"");
    }

    [Fact]
    public void The_time_unit_is_ps_only_when_every_instant_is_a_whole_ps()
    {
        var ps = VcdFormat.Timescale([0UL, 1_000UL, 5_000_000UL]);
        var fs = VcdFormat.Timescale([0UL, 1_500UL]);
        Assert.True(ps == ("1ps", 1_000UL), $"instants 0, 1 ps and 5 ns: 1ps (1000 fs per unit), as GHDL; got {ps}");
        Assert.True(fs == ("1fs", 1UL), $"an instant of 1.5 ps: 1fs; got {fs}");
    }
}
