using Interpreter.Synthesis;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// v3.2.7 L9: one design of each category of the retained LUT set (<c>SimulatorBench/lut-retained</c>, copied verbatim
/// under <c>Fixtures/Synthesis/Retained</c> with the extension the fixtures use) and its counterexample, where the
/// category's rule must not apply. Each golden is yosys 0.33 <c>synth_ice40</c> over <c>ghdl synth</c> (CI job of the
/// branch oracle-v327, L1); the estimate must be inside lutcheck's tolerance, max(4, half of yosys). The memory categories
/// (async-read-memory, register-memories) have no yosys count: yosys 0.33 cannot read the Verilog ghdl writes for them
/// (lut-residual.tsv).
/// </summary>
public sealed class LutRetainedGoldenTests
{
    [Theory]
    [InlineData("carry", "add-sub16.vhdl", "ca_addsub16", 33, "a 16-bit adder/subtractor on the carry chain")]
    [InlineData("carry", "counter-equality16.vhdl", "ca_equality16", 12, "counterexample: 16-bit equality by XOR and reduction, no carry")]
    [InlineData("controller-counters", "load-timer.vhdl", "cc_load_timer", 30, "a loadable timer that counts down to zero")]
    [InlineData("controller-counters", "counter-free-running.vhdl", "cc_free_running", 8, "counterexample: a free-running 8-bit counter, only an incrementer")]
    [InlineData("decoders", "decoder-3to8.vhdl", "dc_dec3to8", 8, "a 3-to-8 decoder")]
    [InlineData("decoders", "counter-case-select.vhdl", "dc_case_select", 12, "counterexample: a case that selects data buses (a multiplexer)")]
    [InlineData("fsm-onehot", "traffic-light.vhdl", "fo_traffic_light", 18, "a traffic-light FSM yosys recodes one-hot")]
    [InlineData("fsm-onehot", "counter-state-port.vhdl", "fo_state_port", 7, "counterexample: the state register is the output port, not recoded")]
    [InlineData("hierarchy", "ripple-adder8", "hi_ripple_adder8", 20, "an 8-bit ripple adder of full-adder instances, mapped flat")]
    [InlineData("hierarchy", "counter-two-architectures.vhdl", "hi_arch_select", 6, "counterexample: only the architecture the instance names counts")]
    [InlineData("integer-widths", "clock-mmss.vhdl", "iw_clock_mmss", 22, "a mm:ss clock on integers with ranges")]
    [InlineData("integer-widths", "counter-free-integer.vhdl", "iw_free_integer", 44, "counterexample: an integer without a range is 32 bits")]
    [InlineData("multipliers-no-dsp", "mult4x4.vhdl", "mu_mult4x4", 27, "a 4 x 4 multiplier without DSP")]
    [InlineData("multipliers-no-dsp", "counter-power-of-two.vhdl", "mu_power_of_two", 0, "counterexample: x*8 and x*16 are shifts")]
    [InlineData("priority", "fixed-arbiter4.vhdl", "pr_arbiter4", 6, "a fixed-priority arbiter of 4 requests")]
    [InlineData("priority", "counter-case-mux4.vhdl", "pr_case_mux4", 16, "counterexample: a case of exclusive branches, no priority chain")]
    [InlineData("sum-of-products", "truth-table4.vhdl", "sp_truth_table", 6, "a 4-input truth table")]
    [InlineData("sum-of-products", "counter-parity16.vhdl", "sp_parity16", 6, "counterexample: 16-bit XOR parity has no compact sum of products")]
    [InlineData("variable-loops", "leading-zeros.vhdl", "vl_leading_zeros", 140, "leading zeros counted in a loop over a variable")]
    [InlineData("variable-loops", "counter-bit-reverse.vhdl", "vl_bit_reverse", 0, "counterexample: a loop that only reverses the bits (wiring)")]
    [InlineData("variable-shift", "shift-left16.vhdl", "vs_shl16", 55, "a 16-bit shift left by a variable amount (logarithmic shifter)")]
    [InlineData("variable-shift", "counter-const-shift.vhdl", "vs_const_shift", 12, "counterexample: constant shifts are wiring and a 2:1 multiplexer")]
    public void Each_category_is_inside_the_tolerance_of_yosys(string category, string design, string top, int yosys, string what)
    {
        string path = EngineFixture.FixturePath("Synthesis", "Retained", category, design);
        var files = Directory.Exists(path) ? Directory.GetFiles(path, "*.vhdl").Order(StringComparer.Ordinal).ToList() : [path];
        var hierarchy = Kmila.Frontend.DesignHierarchy.Load(files, fabric: FabricProfile.Ice40Hx);
        var unit = hierarchy.Find(top) ?? throw new Xunit.Sdk.XunitException(
            $"Fixtures/Synthesis/Retained/{category}/{design}: no unit \"{top}\" (found: {string.Join(", ", hierarchy.Units.Select(u => u.Entity.Name))})");
        int luts = hierarchy.HierarchicalOf(unit).LUTs;
        int tolerance = Math.Max(4, yosys / 2);
        Assert.True(Math.Abs(luts - yosys) <= tolerance,
            $"Fixtures/Synthesis/Retained/{category}/{design} ({top}, {what}): yosys 0.33 maps {yosys} SB_LUT4 (tolerance ±{tolerance}); "
            + $"Kmila estimates {luts} LUTs");
    }
}
