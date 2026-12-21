using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Harness;
using Kmila.TestKit.Reference;

namespace Kmila.Shared.Tests.TestKit;

/// <summary>v3.0.9: the testbench that replays Kmila's stimulus on a reference simulator, and sampling at graded instants.</summary>
public class HarnessTests
{
    private const ulong Ns = 1_000_000;   // fs

    private static readonly HarnessSpec Spec = new(
        "counter",
        [new("clk", 1, false), new("d", 4, true), new("q", 4, true)],
        [new("clk", 10 * Ns, false)],
        [new(0, "d", "0011"), new(0, "clk", "0"), new(25 * Ns, "d", "1100")],
        new Dictionary<string, string> { ["d"] = "0000" },
        100 * Ns);

    [Fact]
    public void Vhdl_DeclaresPortsInstantiatesTheDutAndReplaysTheStimulus()
    {
        string tb = new VhdlHarnessGenerator().Generate(Spec);
        Assert.Contains("entity kmila_harness is", tb);
        Assert.Contains("signal d : std_logic_vector(3 downto 0) := \"0000\";", tb);
        Assert.Contains("signal clk : std_logic;", tb);
        Assert.Contains("dut: entity work.counter port map (", tb);
        Assert.Contains("    q => q", tb);
        Assert.Contains("      wait for 10 ns;\n      clk <= not clk;", tb);
        // Time-0 values, then the 25 ns change, then wait forever.
        Assert.Matches(@"d <= ""0011"";\s+clk <= '0';\s+wait for 25 ns;\s+d <= ""1100"";\s+wait;", tb);
    }

    [Fact]
    public void Vhdl_WritesATimeThatIsNotAWholeNanosecondInFemtoseconds()
    {
        // v3.2.3: time is exact in fs, so a 2.5 ns half period is replayed as written.
        string tb = new VhdlHarnessGenerator().Generate(Spec with { Clocks = [new("clk", 2_500_000, false)] });
        Assert.Contains("      wait for 2500000 fs;\n      clk <= not clk;", tb);
    }

    [Fact]
    public void Vhdl_RefusesValuesItWouldHaveToReinterpret()
    {
        var gen = new VhdlHarnessGenerator();
        Assert.Throws<NotSupportedException>(() => gen.Generate(Spec with { Events = [new(0, "d", "12")] }));
        Assert.Throws<NotSupportedException>(() => gen.Generate(Spec with { Events = [new(0, "d", "011")] }));
    }

    // v3.3.1 B: each port declared with the DUT's own mark (IrSignal.DeclaredType), not rebuilt from its width.
    private static readonly HarnessSpec Typed = new(
        "typed",
        [new("a", 4, true) { Mark = "unsigned" }, new("n", 1, false) { Mark = "integer" }, new("en", 1, false) { Mark = "boolean" },
         new("s", 1, false) { Mark = "std_ulogic" }, new("y", 4, true) { Mark = "UNSIGNED" }, new("m", 1, false) { Mark = "natural" }],
        [],
        [new(0, "a", "0011"), new(0, "n", "-5"), new(0, "en", "True"), new(0, "s", "1"), new(10 * Ns, "a", "1100"), new(10 * Ns, "en", "False")],
        new Dictionary<string, string> { ["n"] = "0" },
        30 * Ns);

    private const string TypedDut = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity typed is
          port (a : in unsigned(3 downto 0); n : in integer; en : in boolean; s : in std_ulogic;
                y : out unsigned(3 downto 0); m : out natural);
        end entity;
        architecture rtl of typed is
        begin
          y <= a + 1 when en and s = '1' else a;
          m <= to_integer(a) when n < 0 else 0;
        end architecture;
        """;

    [Fact]
    public void Vhdl_DeclaresEachPortWithItsDeclaredMark()
    {
        string tb = new VhdlHarnessGenerator().Generate(Typed);
        foreach (var line in new[]
        {
            "use ieee.numeric_std.all;", "signal a : unsigned(3 downto 0);", "signal n : integer := 0;", "signal en : boolean;",
            "signal s : std_ulogic;", "signal y : unsigned(3 downto 0);", "signal m : natural;",
            "a <= \"0011\";", "n <= -5;", "en <= true;", "s <= '1';", "en <= false;",
        })
            Assert.True(tb.Contains(line, StringComparison.Ordinal), $"the harness of the typed ports must contain «{line}»; it is:\n{tb}");
    }

    [Fact]
    public void Vhdl_KeepsTheStdLogicTextOfAPortWithoutAMark()
    {
        // Ports whose mark the front-end does not know keep the harness of v3.0.9 (std_logic by width), without numeric_std.
        string tb = new VhdlHarnessGenerator().Generate(Spec);
        Assert.True(!tb.Contains("numeric_std", StringComparison.Ordinal) && tb.Contains("signal d : std_logic_vector(3 downto 0) := \"0000\";", StringComparison.Ordinal),
            $"a spec without marks must give the std_logic harness without numeric_std; it is:\n{tb}");
    }

    [Fact]
    public void Vhdl_RefusesAMarkItCannotSpellNamingThePort()
    {
        var spec = Spec with { Ports = [new("clk", 1, false), new("state", 2, true) { Mark = "state_t" }, new("q", 4, true)] };
        var ex = Assert.Throws<NotSupportedException>(() => new VhdlHarnessGenerator().Generate(spec with { Events = [], Initials = new Dictionary<string, string>() }));
        Assert.True(ex.Message.Contains("state", StringComparison.Ordinal) && ex.Message.Contains("state_t", StringComparison.Ordinal),
            $"the error must name the port (state) and its mark (state_t); it is «{ex.Message}»");
    }

    [Fact]
    public async Task Vhdl_TheTypedHarnessRunsOnGhdl()
    {
        // The oracle side: GHDL 6 analyses, elaborates and runs the harness of a DUT with unsigned, integer, boolean and
        // std_ulogic ports (before v3.3.1 B it declared them std_logic and GHDL rejected the port map).
        var ghdl = new GhdlReferenceSimulator();
        var (installed, version) = await ghdl.VersionAsync();
        Assert.True(installed, $"GHDL is required by this test (the reference simulator of the practices; Tests/run-all.sh needs GHDL 6): {version}");
        var dir = Directory.CreateTempSubdirectory("kmila-typed-harness-").FullName;
        try
        {
            string dut = Path.Combine(dir, "typed.vhd"), bench = Path.Combine(dir, "kmila_harness.vhd");
            File.WriteAllText(dut, TypedDut);
            var generator = new VhdlHarnessGenerator();
            File.WriteAllText(bench, generator.Generate(Typed));
            var run = await ghdl.RunAsync(new ReferenceRequest([dut, bench], generator.TopName, 30));
            Assert.True(run.Ok && run.Vcd is { } vcd && System.Text.RegularExpressions.Regex.IsMatch(vcd, @"\$var\s+\S+\s+\d+\s+\S+\s+y\b"),
                $"GHDL must run the typed harness and dump y; ok={run.Ok} exit={run.ExitCode}; $var lines: {string.Join(" | ", (run.Vcd ?? "").Split('\n').Where(l => l.Contains("$var", StringComparison.Ordinal)))}\nlog: {run.LogTail}\nharness:\n{File.ReadAllText(bench)}");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Comparer_SamplesOnlyAtTheGivenInstants()
    {
        const string A = "$timescale 1ns $end $var wire 1 ! y $end $enddefinitions $end #0 0! #10 1! #20 0!";
        const string B = "$timescale 1ns $end $var wire 1 ! y $end $enddefinitions $end #0 0! #10 0! #20 0!";
        var options = new CompareOptions { Signals = ["y"], InitialValue = "U", SampleTimesFs = [5_000_000, 25_000_000] };
        var d = WaveformComparer.Compare(VcdReader.Parse(A), VcdReader.Parse(B), options).Single();
        Assert.Equal((2, 0), (d.Samples, d.Mismatches)); // they only differ between 10 and 20 ns
        d = WaveformComparer.Compare(VcdReader.Parse(A), VcdReader.Parse(B), options with { SampleTimesFs = [15_000_000] }).Single();
        Assert.Equal(1, d.Mismatches);
    }
}
