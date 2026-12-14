using Kmila.Shared.Models;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.8 (UI queue M9): running the active file elaborates its instances. A testbench without ports that instantiates
/// an entity of another file of the project (<c>dut : entity work.ha</c>) ran only its own processes from the editor
/// (<see cref="ProgramBuilder.RunSimulationAsync"/>), so the DUT's outputs never moved; the testbench run and the CLI
/// elaborate. The designs are the repro verbatim (<c>handoffs/repros_ui/M9_tb_con_instancia/</c>); the expected values
/// are GHDL 6's (and <c>kmila sim --top-file ha_tb.vhd --file ha.vhd</c>'s): s = 1 from 0 ns, s = 0 and c = 1 at 20 ns,
/// s = 0 and c = 0 at 30 ns.
/// </summary>
public class ActiveFileElaborationTests
{
    private const string Ha = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity ha is
          port (a, b : in std_logic; s, c : out std_logic);
        end entity;
        architecture rtl of ha is
        begin
          s <= a xor b;
          c <= a and b;
        end architecture;
        """;

    private const string HaTb = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity ha_tb is
        end entity;
        architecture sim of ha_tb is
          signal a, b, s, c : std_logic := '0';
        begin
          dut : entity work.ha port map (a => a, b => b, s => s, c => c);
          process
          begin
            a <= '0'; b <= '1'; wait for 10 ns;
            a <= '1'; b <= '0'; wait for 10 ns;
            a <= '1'; b <= '1'; wait for 10 ns;
            a <= '0'; b <= '0'; wait;
          end process;
        end architecture;
        """;

    /// <summary>The value of the testbench signal <paramref name="name"/> at each instant of <paramref name="vcd"/> where it changes: "ns=v".</summary>
    private static string Changes(string vcd, string name)
    {
        var doc = Kmila.Shared.Services.Vcd.VcdReader.Parse(vcd);
        // The testbench's own signal: the first declaration of that name.
        if (doc.Signals.FirstOrDefault(v => v.Name == name) is not { } signal)
            return $"no {name} in the dump (signals: {string.Join(", ", doc.Signals.Select(v => v.Name))})";
        return string.Join(' ', signal.Transitions.Select(t =>
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{t.TimeFs / 1e6:0.###}={t.Value}")));
    }

    [Fact]
    public async Task Running_a_testbench_file_from_the_editor_elaborates_its_dut()
    {
        var project = Path.Combine(Path.GetTempPath(), $"kmila_m9_{Guid.NewGuid():N}");
        Directory.CreateDirectory(project);
        try
        {
            File.WriteAllText(Path.Combine(project, "ha.vhd"), Ha);
            File.WriteAllText(Path.Combine(project, "ha_tb.vhd"), HaTb);
            using var builder = new ProgramBuilder();
            var file = new ProjectFile { FileName = "ha_tb.vhd", Project = new Project { BasePath = project } };
            Assert.True(await builder.BuildAsync(file), "the project should build");
            await builder.RunSimulationAsync(portMoments: null, totalNs: 60, fastRun: true);
            Assert.True(builder.LastRunError is null, $"the run failed: {builder.LastRunError}");
            string vcd = builder.SimulationHistory!.ExportToVcd("ha_tb");
            string s = Changes(vcd, "s"), c = Changes(vcd, "c");
            Assert.True(s.StartsWith("0=1", StringComparison.Ordinal) && s.Contains("20=0", StringComparison.Ordinal)
                    && c.Contains("20=1", StringComparison.Ordinal) && c.Contains("30=0", StringComparison.Ordinal),
                $"the DUT should drive s and c as in GHDL (s=1 at 0 ns; s=0, c=1 at 20 ns; c=0 at 30 ns); got s: {s} | c: {c}");
        }
        finally
        {
            try { Directory.Delete(project, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary folder is harmless */ }
        }
    }
}
