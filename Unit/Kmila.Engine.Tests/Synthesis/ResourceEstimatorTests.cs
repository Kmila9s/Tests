using Interpreter.Ir;
using Interpreter.Synthesis;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// The resource estimate read from the netlist (v3.2.4 H): flip-flops are the synthesized
/// registers, clocks the nets on their clock pins, DSPs the multipliers, I/O the ports' bits,
/// and the hierarchical sum counts each instance once and a unit on its own path never twice.
/// Each failure names the case, what was expected and the estimate (rule 25).
/// </summary>
public class ResourceEstimatorTests
{
    private static IrDesign DesignOf(string ports, string body, string decls = "")
    {
        var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT(ports, body, decls));
        unit.ThrowIfFailed();
        return unit.IrOf(unit.Entities.Single(e => e.Name == "t"));
    }

    private static ResourceUsage Estimate(IrDesign design) => ResourceEstimator.Estimate(Synthesizer.Synthesize(design), design);

    private static void Expect<T>(T expected, T actual, string what, ResourceUsage r)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            Assert.Fail($"{what}: expected {expected}, got {actual} ({SynthFixture.Describe(r)})");
    }

    [Fact]
    public void A_registered_gate_is_one_flip_flop_on_its_clock()
    {
        var r = Estimate(DesignOf("clk, a, b : in std_logic; q : out std_logic",
            "process (clk) begin if rising_edge(clk) then q <= a and b; end if; end process;"));
        Expect(1, r.FlipFlops, "flip-flops of q", r);
        Expect(1, r.ClockDomains, "clock domains", r);
        Expect("clk", r.ClockSignals.Single(), "the clock", r);
        Assert.True(r.LUTs >= 1, $"the and gate needs a LUT, got {r.LUTs} ({SynthFixture.Describe(r)})");
    }

    [Fact]
    public void A_multiplier_is_a_dsp_and_the_ports_are_the_io()
    {
        var r = Estimate(DesignOf("a, b : in unsigned(7 downto 0); y : out unsigned(15 downto 0)", "y <= a * b;"));
        Expect(1, r.DSPSlices, "DSP slices of an 8 x 8 multiplier", r);
        Expect(0, r.FlipFlops, "flip-flops of a combinational multiplier", r);
        Expect(32, r.IOPins, "I/O pins (8 + 8 + 16)", r);
    }

    [Fact]
    public void Dividing_a_natural_by_a_power_of_two_is_wiring()
    {
        // L2 (v3.2.7): x / 2 and x mod 2 of a value whose sign bit is a constant 0 are its bits (yosys reduces them too).
        var r = Estimate(DesignOf("x : in integer range 0 to 15; y : out std_logic",
            "y <= '1' when (x / 2) mod 2 = 1 else '0';"));
        Expect(0, r.LUTs, "LUTs of y <= '1' when (x / 2) mod 2 = 1 on a natural (y is bit 1 of x)", r);
    }

    [Fact]
    public void A_small_memory_is_neither_block_ram_nor_flip_flops()
    {
        var r = Estimate(DesignOf("clk, we : in std_logic; addr : in unsigned(3 downto 0); d : in std_logic_vector(7 downto 0); q : out std_logic_vector(7 downto 0)",
            "process (clk) begin if rising_edge(clk) then if we = '1' then mem(to_integer(addr)) <= d; end if; end if; end process;\nq <= mem(to_integer(addr));",
            "type ram_t is array (0 to 15) of std_logic_vector(7 downto 0);\nsignal mem : ram_t;"));
        Expect(0.0, r.BRAMBlocks, "block RAM of a 16 x 8 memory (128 bits, under 1024)", r);
        Expect(0, r.FlipFlops, "flip-flops of a memory (it is RAM, not registers)", r);
    }

    [Fact]
    public void A_memory_cleared_by_a_reset_loop_is_flip_flops()
    {
        // As ghdl synth: a reset that writes every word keeps the memory in registers (no RAM): 16 x 8 = 128.
        var r = Estimate(DesignOf("clk, rst, we : in std_logic; addr : in unsigned(3 downto 0); d : in std_logic_vector(7 downto 0); q : out std_logic_vector(7 downto 0)",
            "process (clk, rst) begin if rst = '1' then for i in 0 to 15 loop mem(i) <= (others => '0'); end loop; elsif rising_edge(clk) then if we = '1' then mem(to_integer(addr)) <= d; end if; end if; end process;\nq <= mem(to_integer(addr));",
            "type ram_t is array (0 to 15) of std_logic_vector(7 downto 0);\nsignal mem : ram_t;"));
        Expect(128, r.FlipFlops, "flip-flops of a 16 x 8 memory cleared by a reset loop (ghdl synth: 128)", r);
        Expect(0.0, r.BRAMBlocks, "block RAM (the memory is registers)", r);
    }

    [Fact]
    public void The_hierarchical_sum_counts_a_unit_on_its_own_path_once()
    {
        var unit = EngineFixture.AnalyzeSource(EngineFixture.IeeeLibraries +
            "entity leaf is port (clk, d : in std_logic; q : out std_logic); end entity;\n" +
            "architecture rtl of leaf is\nbegin\nprocess (clk) begin if rising_edge(clk) then q <= d; end if; end process;\nend architecture;\n" +
            "entity top is port (clk, d : in std_logic; q : out std_logic); end entity;\n" +
            "architecture rtl of top is\nbegin\nu : entity work.leaf port map (clk => clk, d => d, q => q);\nend architecture;\n");
        unit.ThrowIfFailed();
        var top = unit.IrOf(unit.Entities.Single(e => e.Name == "top"));
        var leaf = unit.IrOf(unit.Entities.Single(e => e.Name == "leaf"));

        var whole = ResourceEstimator.Hierarchical(top, Estimate, _ => leaf);
        Expect(1, whole.FlipFlops, "flip-flops of top with its leaf instance", whole);
        Expect(3, whole.IOPins, "I/O pins (the top's own ports)", whole);

        // A resolver that names the top again (a cycle) does not count the top twice.
        var cyclic = ResourceEstimator.Hierarchical(top, Estimate, _ => top);
        Expect(Estimate(top).FlipFlops, cyclic.FlipFlops, "flip-flops of a top that instantiates itself (counted once)", cyclic);
    }

    [Fact]
    public void A_register_loaded_from_a_ram_read_is_inside_the_block_ram()
    {
        // ghdl synth folds the registered read port into the memory (as block RAM does): 0 flip-flops.
        var r = SynthFixture.Resources("r6_bram.vhdl", "r6_ram");
        Expect(0, r.FlipFlops, "flip-flops of dout <= mem(addr) in the clocked process (ghdl synth: 0)", r);
        Expect(1.0, r.BRAMBlocks, "18 Kb blocks of the 1024 x 18 memory", r);
    }

    // v3.2.5 G: LUTs packed into the devices' 4-input LUTs (LutMapper), counted by hand.
    [Theory]
    [InlineData("a : in std_logic_vector(5 downto 0); y : out std_logic_vector(5 downto 0)", "y <= not a;", 6, "a 6-bit inverter: one LUT per bit")]
    [InlineData("s : in std_logic_vector(2 downto 0); y : out std_logic_vector(7 downto 0)",
        "with s select y <= \"00000001\" when \"000\", \"00000010\" when \"001\", \"00000100\" when \"010\", \"00001000\" when \"011\", \"00010000\" when \"100\", \"00100000\" when \"101\", \"01000000\" when \"110\", \"10000000\" when others;",
        8, "a 3-to-8 decoder: each output a function of the 3 selector bits")]
    [InlineData("a, b : in std_logic_vector(3 downto 0); y : out std_logic", "y <= '1' when a = b else '0';", 3, "a 4-bit equality: 8 inputs, a tree of ⌈7/3⌉ = 3 LUTs")]
    [InlineData("a, b : in unsigned(3 downto 0); y : out unsigned(3 downto 0)", "y <= a + b;", 4, "a 4-bit adder on the carry chain: one LUT per bit")]
    [InlineData("a : in unsigned(7 downto 0); y : out unsigned(7 downto 0)", "y <= shift_right(a, 2);", 0, "a shift by a constant is wiring")]
    public void Logic_is_packed_into_four_input_luts(string ports, string body, int luts, string what)
    {
        var r = Estimate(DesignOf(ports, body));
        Expect(luts, r.LUTs, what, r);
    }
}
