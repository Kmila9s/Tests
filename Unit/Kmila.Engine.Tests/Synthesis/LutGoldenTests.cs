using Interpreter.Synthesis;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// The LUT estimate against yosys (v3.2.6 L9). The designs under <c>Fixtures/Synthesis/Yosys/</c> are verbatim
/// copies of corpus designs (the bench's and a practice solution); the expected counts are the
/// <c>SB_LUT4</c> cells yosys <c>synth_ice40</c> mapped for them in the CI table of job 3675, and Kmila's iCE40 HX
/// estimate (the profile <c>SimulatorBench lutcheck</c> compares with) gives the same. The block RAM and k = 6 cases
/// are counted by hand from the data sheets (the CI has yosys; this machine does not). Each failure names the
/// design, the source of the expected value and the estimate by class (rule 25).
/// </summary>
public class LutGoldenTests
{
    private static LutEstimate Luts(string file, string top, FabricProfile fabric) =>
        ResourceEstimator.LutsOf(SynthFixture.Netlist(Path.Combine("Yosys", file), top), fabric);

    [Theory]
    [InlineData("counter.vhdl", "counter", 9, "an 8-bit counter: 8 LUTs on the carry chain and the reset")]
    [InlineData("shift_register.vhdl", "shift_register", 0, "a shift register: only flip-flops")]
    [InlineData("Seven_Segment.vhdl", "Seven_Segment", 7, "a 7-segment decoder: one LUT per segment of a 4-bit digit")]
    [InlineData("mux8x1_sel.vhdl", "mux8x1_sel", 5, "an 8:1 multiplexer: a tree of 4-input LUTs")]
    [InlineData("mult4.vhdl", "mult4", 27, "a 4 x 4 multiplier without DSP: partial products and adders")]
    public void The_estimate_on_ice40_matches_yosys_synth_ice40(string file, string top, int yosys, string what)
    {
        var luts = Luts(file, top, FabricProfile.Ice40Hx);
        Assert.True(luts.Total == yosys,
            $"Fixtures/Synthesis/Yosys/{file} ({top}, {what}): yosys synth_ice40 maps {yosys} SB_LUT4 (CI job 3675), Kmila estimates {luts.Total} ({luts})");
    }

    /// <summary>
    /// v3.2.7 L3: integer-counting idioms of the corpus (a full adder by counting ones, add_bv, to_bv), own designs. The
    /// expected counts are yosys 0.33 (Ubuntu noble's, the CI's) <c>synth_ice40</c> of <c>ghdl synth --out=verilog</c>,
    /// the pipeline of <c>lutcheck</c>, run on 2026-12-11. add_bv's result is <c>bit_vector(a'range)</c>: every bit
    /// counts (it was synthesized at 8 bits); to_bv's <c>temp mod 2</c> is wiring and <c>temp / 2</c> of a sum of
    /// zero-extended values a shift (its sign bit is 0 above the carry out).
    /// </summary>
    [Theory]
    [InlineData("fulladd_int.vhdl", "fa", 5, "a full adder counting its ones in an integer (sum >= 2, sum mod 2)")]
    [InlineData("add_bv4.vhdl", "addbv4", 13, "a 4-bit adder of bit_vector by counting ones, result(a'range)")]
    [InlineData("add_bv16.vhdl", "addbv16", 73, "a 16-bit adder of bit_vector by counting ones, result(a'range)")]
    [InlineData("to_bv_sum.vhdl", "tobv", 8, "to_bv(to_int(a) + to_int(b), 8): mod 2 and / 2 of a non-negative sum")]
    public void Integer_counting_idioms_on_ice40_match_yosys(string file, string top, int yosys, string what)
    {
        var luts = Luts(file, top, FabricProfile.Ice40Hx);
        Assert.True(luts.Total == yosys,
            $"Fixtures/Synthesis/Yosys/{file} ({top}, {what}): yosys 0.33 synth_ice40 maps {yosys} SB_LUT4, Kmila estimates {luts.Total} ({luts})");
    }

    [Fact]
    public void Identical_cells_are_counted_once_as_yosys_opt_merge()
    {
        // L3 (v3.2.7): the same sum written twice is one circuit after yosys's opt_merge.
        int Count(string body)
        {
            var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT("a, b : in unsigned(7 downto 0); y1, y2 : out unsigned(7 downto 0)", body));
            unit.ThrowIfFailed();
            return ResourceEstimator.LutsOf(Synthesizer.Synthesize(unit.IrOf(unit.Entities.Single(x => x.Name == "t"))), FabricProfile.Ice40Hx).Total;
        }
        int twice = Count("y1 <= a + b; y2 <= a + b;"), once = Count("y1 <= a + b; y2 <= y1;");
        Assert.True(twice == once, $"y1 <= a + b; y2 <= a + b must cost what one sum costs ({once} LUTs, y2 <= y1); Kmila estimates {twice}");
    }

    [Fact]
    public void A_signed_halving_is_an_adder_and_a_floor_mod_is_wiring()
    {
        // L3 (v3.2.7): GHDL emits x mod 2 as x's bit 0 whatever x's sign (VHDL's mod takes the divisor's sign), and
        // x / 2 of a signed x as an sdiv, which yosys keeps as an increment by the sign.
        LutEstimate Of(string body)
        {
            var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT("x : in integer range -128 to 127; y : out std_logic", body));
            unit.ThrowIfFailed();
            return ResourceEstimator.LutsOf(Synthesizer.Synthesize(unit.IrOf(unit.Entities.Single(e => e.Name == "t"))), FabricProfile.Ice40Hx);
        }
        var mod = Of("y <= '1' when x mod 2 = 1 else '0';");
        var div = Of("y <= '1' when (x / 2) mod 2 = 1 else '0';");
        Assert.True(mod.Total == 0, $"y <= '1' when x mod 2 = 1 on x : integer range -128 to 127 is x's bit 0 (no LUT); Kmila estimates {mod.Total} ({mod})");
        Assert.True(div.Total > 0, $"(x / 2) mod 2 on a signed x rounds toward zero: an increment by the sign, not wiring; Kmila estimates {div.Total} ({div})");
    }

    /// <summary>
    /// v3.2.7 L4: state machines, own designs. yosys 0.33 <c>synth_ice40</c> of <c>ghdl synth --out=verilog</c>, run on
    /// 2026-12-11: fsm_onehot (a case with <c>when others => null</c>) is recoded one-hot by fsm_recode; fsm_selfreset (a
    /// case naming every state, so GHDL's default is 'X') is "self-resetting" for fsm_detect and keeps its encoding.
    /// </summary>
    [Theory]
    [InlineData("fsm_onehot.vhdl", "fsm_onehot", 5, "a 5-state detector recoded one-hot (case with others => null)")]
    [InlineData("fsm_selfreset.vhdl", "fsm_selfreset", 5, "the same detector with a case naming every state: self-resetting, binary")]
    [InlineData("fsm_twoproc_full.vhdl", "fsm_twoproc_full", 4, "two processes, nxt <= cur before a case naming every state: self-resetting (L5)")]
    public void State_machines_on_ice40_match_yosys(string file, string top, int yosys, string what)
    {
        var luts = Luts(file, top, FabricProfile.Ice40Hx);
        Assert.True(luts.Total == yosys,
            $"Fixtures/Synthesis/Yosys/{file} ({top}, {what}): yosys 0.33 synth_ice40 maps {yosys} SB_LUT4, Kmila estimates {luts.Total} ({luts})");
    }

    /// <summary>
    /// v3.2.7 L4: a state register is recoded one-hot exactly where yosys 0.33's fsm_detect takes it (its log on 2026-12-11:
    /// fsm_selfreset "Circuit seems to be self-resetting", fsm_init "Register has an initialization value"), and only in
    /// the copy the LUT estimate maps: the design's netlist keeps one 3-bit register, as <c>ghdl synth</c> reports it.
    /// </summary>
    [Theory]
    [InlineData("fsm_onehot.vhdl", "fsm_onehot", 5, true, "case with others => null and an asynchronous reset")]
    [InlineData("fsm_selfreset.vhdl", "fsm_selfreset", 5, false, "case naming every state: self-resetting")]
    [InlineData("fsm_init.vhdl", "fsm_init", 5, false, "initial value and synchronous reset: an init attribute")]
    [InlineData("fsm_twoproc.vhdl", "fsm_twoproc", 4, true, "two processes: the next state through a signal of its own, synchronous reset (L5)")]
    [InlineData("fsm_twoproc_full.vhdl", "fsm_twoproc_full", 4, false, "two processes, nxt <= cur before a case naming every state: self-resetting (L5)")]
    public void A_state_register_is_recoded_one_hot_only_where_yosys_recodes_it(string file, string top, int states, bool recoded, string what)
    {
        int width = (int)Math.Ceiling(Math.Log2(states));
        var netlist = SynthFixture.Netlist(Path.Combine("Yosys", file), top);
        var registers = netlist.Cells.Where(c => c.Kind == CellKind.DFF).ToList();
        string Describe(Netlist n) => string.Join(", ", n.Cells.Where(c => c.Kind == CellKind.DFF)
            .Select(c => $"{c.Outputs[0].NetId}/{n.Nets.First(x => x.Id == c.Outputs[0].NetId).Width}"));
        Assert.True(registers.Count == 1 && netlist.Nets.First(n => n.Id == registers[0].Outputs[0].NetId).Width == width,
            $"{file} ({what}): the design's netlist keeps the state as declared, one {width}-bit register; it has {Describe(netlist)}");

        var mapped = FsmRecode.OneHot(netlist);
        // The copy adds one flip-flop per state (the old register stays, unreached by the estimate).
        int bits = mapped.Cells.Count(c => c.Kind == CellKind.DFF) - registers.Count;
        Assert.True(recoded ? bits == states : ReferenceEquals(mapped, netlist),
            $"{file} ({what}): yosys {(recoded ? $"recodes the {states} states one-hot ({states} flip-flops)" : "keeps the register as declared")}; "
            + $"Kmila's copy for the estimate has {Describe(mapped)}");
    }

    /// <summary>
    /// v3.2.7 L5: a shift by an amount known only while running is a logarithmic shifter, as yosys's techmap draws $shl:
    /// one stage of 2:1 multiplexers per amount bit, shared by every result bit. yosys 0.33 synth_ice40 maps shl16 to 55
    /// SB_LUT4 (2026-12-11). Kmila's estimate is held to lutcheck's tolerance (max(4, yosys / 2)); a multiplexer per result
    /// bit over all the bits it can come from, the estimate before L5, gave 95.
    /// </summary>
    [Fact]
    public void A_variable_shift_is_a_logarithmic_shifter_as_yosys_maps_it()
    {
        const int yosys = 55, perBitMuxes = 95;
        var luts = Luts("shl16.vhdl", "shl16", FabricProfile.Ice40Hx);
        int tolerance = Math.Max(4, yosys / 2);
        Assert.True(Math.Abs(luts.Total - yosys) <= tolerance && luts.Total < perBitMuxes,
            $"Fixtures/Synthesis/Yosys/shl16.vhdl (shift_left(x, to_integer(n)), 16 bits by 4): yosys 0.33 maps {yosys} SB_LUT4 (tolerance ±{tolerance}), "
            + $"a multiplexer per result bit costs {perBitMuxes}; Kmila estimates {luts.Total} ({luts})");
    }

    /// <summary>
    /// v3.2.7 L5: yosys flattens before mapping, so a full adder of two half adders packs into two LUTs. Kmila maps the
    /// flat netlist (<see cref="NetlistFlattener"/>); the outputs into parts of the carry vector (<c>co =&gt; c(i + 1)</c>)
    /// drive it as an assignment does. yosys 0.33 maps 9 SB_LUT4 (2026-12-11); added instance by instance it was 21.
    /// </summary>
    [Fact]
    public void A_hierarchy_is_mapped_flat_as_yosys_flattens_it()
    {
        const int yosys = 9, byInstance = 21;
        var (unit, entity) = SynthFixture.Unit(Path.Combine("Yosys", "rca4_hier.vhdl"), "rca4_hier");
        var hierarchy = Kmila.Frontend.DesignHierarchy.Of(Kmila.Frontend.Frontends.For(Kmila.Frontend.HdlLanguages.Vhdl), unit, FabricProfile.Ice40Hx);
        var usage = hierarchy.HierarchicalOf(unit.IrOf(entity));
        int tolerance = Math.Max(4, yosys / 2);
        Assert.True(Math.Abs(usage.LUTs - yosys) <= tolerance && usage.LUTs < byInstance,
            $"Fixtures/Synthesis/Yosys/rca4_hier.vhdl (4 full adders of half adders in a for generate): yosys 0.33 maps {yosys} SB_LUT4 "
            + $"(tolerance ±{tolerance}); added instance by instance it is {byInstance}; Kmila estimates {usage.LUTs} LUTs");
    }

    /// <summary>
    /// v3.2.7 L8: a word read at <c>k * 8 + i</c> (k in 0 to 3, i from an unrolled loop; the get_addr of 84_BusArbiter).
    /// The index's constant low bits leave 4 reachable words per bit, a 4:1 multiplexer in two LUT4s; the product
    /// <c>k * 8</c> is 5 bits (it was 4, the wider operand, and lost k's top bit). yosys 0.33 maps 16 SB_LUT4
    /// (2026-12-11); before L8 Kmila estimated 8 here, and 17 967 for BusArbiter (yosys 241 with its homograph renamed).
    /// </summary>
    [Fact]
    public void A_read_at_a_stride_reaches_only_the_words_its_constant_index_bits_allow()
    {
        const int yosys = 16;
        var luts = Luts("stride_read.vhdl", "stride_read", FabricProfile.Ice40Hx);
        Assert.True(luts.Total == yosys,
            $"Fixtures/Synthesis/Yosys/stride_read.vhdl (8-bit words read at k * 8 + i, k in 0 to 3): yosys 0.33 maps {yosys} SB_LUT4 "
            + $"(a 4:1 multiplexer per bit); Kmila estimates {luts.Total} ({luts})");
    }

    /// <summary>
    /// v3.2.7 L7: one entity with two architectures, each instance naming its own (<c>entity work.parity16(first_bit)</c>,
    /// <c>(xor_tree)</c>). yosys 0.33 over ghdl synth maps 5 SB_LUT4 (2026-12-11): the 16-bit parity once, the wire 0.
    /// Taking one architecture for both instances gives 0 or 10.
    /// </summary>
    [Fact]
    public void Each_instance_is_mapped_with_the_architecture_it_names()
    {
        const int yosys = 5;
        var (unit, entity) = SynthFixture.Unit(Path.Combine("Yosys", "arch_select.vhdl"), "arch_select");
        var hierarchy = Kmila.Frontend.DesignHierarchy.Of(Kmila.Frontend.Frontends.For(Kmila.Frontend.HdlLanguages.Vhdl), unit, FabricProfile.Ice40Hx);
        var usage = hierarchy.HierarchicalOf(unit.IrOf(entity));
        Assert.True(usage.LUTs == yosys,
            $"Fixtures/Synthesis/Yosys/arch_select.vhdl (parity16(xor_tree) and parity16(first_bit)): yosys 0.33 maps {yosys} SB_LUT4; "
            + $"Kmila estimates {usage.LUTs} LUTs (0 or 10 means one architecture was used for both instances)");
    }

    /// <summary>
    /// v3.2.7 L6: a register file that is an array of arrays, cleared by a reset loop and written at a bank and an address
    /// read while running. The word written is the inner element (not the whole bank), the reset's constant reaches the
    /// mapping through the flat bits of each word, and each word loads through its clock enable. yosys 0.33 maps 48
    /// SB_LUT4 (2026-12-11); before L6 Kmila estimated 188.
    /// </summary>
    [Fact]
    public void A_register_file_of_arrays_of_arrays_loads_each_word_through_its_enable()
    {
        const int yosys = 48, beforeL6 = 188;
        var luts = Luts("regfile2d.vhdl", "regfile2d", FabricProfile.Ice40Hx);
        int tolerance = Math.Max(4, yosys / 2);
        Assert.True(Math.Abs(luts.Total - yosys) <= tolerance,
            $"Fixtures/Synthesis/Yosys/regfile2d.vhdl (2 banks x 4 words x 8 bits, reset loop, write at bank and address): yosys 0.33 maps {yosys} "
            + $"SB_LUT4 (tolerance ±{tolerance}); before L6 the estimate was {beforeL6}; Kmila estimates {luts.Total} ({luts})");
    }

    [Fact]
    public void A_ram_with_registered_reads_is_block_ram_without_luts_for_its_array()
    {
        // r6_ram: 1024 x 18 written and read on the clock. An SB_RAM40_4K holds 1024 x 4 at that depth, so 18 bits
        // take 5 blocks (iCE40 HX data sheet, FPGA-DS-02029); the array needs no LUT, only the write enable.
        var (unit, entity) = SynthFixture.Unit("r6_bram.vhdl", "r6_ram");
        var design = unit.IrOf(entity);
        var netlist = Synthesizer.Synthesize(design);
        var usage = ResourceEstimator.Estimate(netlist, design, FabricProfile.Ice40Hx);
        SynthFixture.Expect(5.0, usage.BRAMBlocks, "4 Kbit EBR blocks of a 1024 x 18 memory on iCE40 HX", "r6_ram", SynthFixture.Describe(usage));
        var luts = ResourceEstimator.LutsOf(netlist, FabricProfile.Ice40Hx);
        Assert.True(luts.Total <= 1,
            $"r6_ram: a memory in block RAM takes no LUT for its array (at most one for the write enable), Kmila estimates {luts.Total} ({luts})");
    }

    [Fact]
    public void A_function_of_six_inputs_is_one_lut6_and_two_lut4()
    {
        var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT("a, b, c, d, e, f : in std_logic; y : out std_logic", "y <= a xor b xor c xor d xor e xor f;"));
        unit.ThrowIfFailed();
        var netlist = Synthesizer.Synthesize(unit.IrOf(unit.Entities.Single(x => x.Name == "t")));
        var k6 = FabricProfile.Ice40Hx with { Family = "6-input LUTs", LutInputs = 6 };
        int lut6 = ResourceEstimator.LutsOf(netlist, k6).Total, lut4 = ResourceEstimator.LutsOf(netlist, FabricProfile.Ice40Hx).Total;
        Assert.True(lut6 == 1 && lut4 == 2,
            $"y <= a xor b xor c xor d xor e xor f: expected 1 LUT6 (all six inputs fit one) and 2 LUT4 (4 inputs, then the result with the other 2); Kmila estimates {lut6} LUT6 and {lut4} LUT4");
    }
}
