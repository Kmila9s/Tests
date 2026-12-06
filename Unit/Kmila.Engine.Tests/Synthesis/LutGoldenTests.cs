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
