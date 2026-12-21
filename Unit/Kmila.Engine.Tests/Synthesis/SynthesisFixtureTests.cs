using Interpreter.Synthesis;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// The one place the synthesis-fixture tests read a design's netlist and resource estimate
/// (v3.2.4): the sub-stages that move synthesis and resources onto the IR change only this.
/// Every failure says which fixture and entity, what was expected, what came out and a
/// summary of the netlist (handoff rule 25).
/// </summary>
internal static class SynthFixture
{
    /// <summary>The entity <paramref name="top"/> of <c>Fixtures/Synthesis/<paramref name="file"/></c>, with its parse.</summary>
    public static (Kmila.Frontend.ParsedUnit Unit, Entity Entity) Unit(string file, string top)
    {
        var unit = EngineFixture.Parse(EngineFixture.FixturePath("Synthesis", file));
        var entity = unit.Entities.SingleOrDefault(e => e.Name.Equals(top, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"Fixtures/Synthesis/{file}: no entity '{top}' (found: {string.Join(", ", unit.Entities.Select(e => e.Name))})");
        return (unit, entity);
    }

    /// <summary>The entity <paramref name="top"/> of <c>Fixtures/Synthesis/<paramref name="file"/></c>.</summary>
    public static Entity Entity(string file, string top) => Unit(file, top).Entity;

    /// <summary>The synthesized netlist of <paramref name="top"/> (from the IR, v3.2.4 G).</summary>
    public static Netlist Netlist(string file, string top)
    {
        var (unit, entity) = Unit(file, top);
        return Synthesizer.Synthesize(unit.IrOf(entity));
    }

    /// <summary>The resource estimate of <paramref name="top"/> with what it instantiates (from its netlist, v3.2.4 H).</summary>
    public static ResourceUsage Resources(string file, string top)
    {
        var (unit, entity) = Unit(file, top);
        return Kmila.Frontend.DesignHierarchy.Of(Kmila.Frontend.Frontends.For(Kmila.Frontend.HdlLanguages.Vhdl), unit).HierarchicalOf(unit.IrOf(entity));
    }

    /// <summary>The bits of the netlist's registers.</summary>
    public static int DffBits(Netlist n) => n.Cells.Where(c => c.Kind == CellKind.DFF)
        .Sum(c => c.Outputs.Sum(o => o.BusBit is null ? NetById(n, o.NetId).Width : 1));

    /// <summary>The net named <paramref name="name"/>; a failure lists the nets there are.</summary>
    public static Net Net(Netlist n, string name) =>
        n.Nets.SingleOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new Xunit.Sdk.XunitException(
            $"{n.EntityName}: no net named '{name}'. Nets: {string.Join(", ", n.Nets.Select(x => $"{x.Name}/{x.Width}"))}");

    /// <summary>The cell that drives <paramref name="net"/>; a failure says how many drive it.</summary>
    public static Cell Driver(Netlist n, Net net)
    {
        var drivers = n.Cells.Where(c => c.Outputs.Any(o => o.NetId == net.Id)).ToList();
        return drivers.Count == 1 ? drivers[0] : throw new Xunit.Sdk.XunitException(
            $"{n.EntityName}: net '{net.Name}' has {drivers.Count} drivers ({string.Join(", ", drivers.Select(c => c.Kind))}), expected 1.\n{Describe(n)}");
    }

    private static Net NetById(Netlist n, string id) => n.Nets.Single(x => x.Id == id);

    /// <summary>A netlist in a few lines: cells per kind, register bits, diagnostics.</summary>
    public static string Describe(Netlist n) =>
        $"netlist of {n.EntityName}: cells [{string.Join(", ", n.Cells.GroupBy(c => c.Kind).OrderBy(g => g.Key.ToString()).Select(g => $"{g.Key}×{g.Count()}"))}], " +
        $"register bits {DffBits(n)}, diagnostics [{string.Join(" | ", n.Diagnostics.Select(d => $"{d.Severity} {d.Kind}: {d.Message}"))}]";

    /// <summary>A resource estimate in one line.</summary>
    public static string Describe(ResourceUsage r) =>
        $"FF={r.FlipFlops} LUT={r.LUTs} DSP={r.DSPSlices} BRAM={r.BRAMBlocks} IO={r.IOPins} clocks={r.ClockDomains} [{string.Join(",", r.ClockSignals)}]";

    /// <summary>Fails with the fixture, what was measured, expected and actual values and the details.</summary>
    public static void Expect<T>(T expected, T actual, string what, string where, string details)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            Assert.Fail($"{where}: {what}: expected {expected}, got {actual}.\n{details}");
    }

    /// <summary>Fails with the fixture, the condition that does not hold and the details.</summary>
    public static void Holds(bool condition, string what, string where, string details)
    {
        if (!condition) Assert.Fail($"{where}: expected {what}, but it does not hold.\n{details}");
    }
}

/// <summary>
/// Known synthesis, resource and flow bugs (v3.2.4 plan, table «Bugs que se arreglan al
/// migrar»), each with its fixture and the correct value: fixed by G (synthesis on the IR) and
/// H (resources from the netlist). Register counts agree with <c>ghdl synth</c>
/// (<c>SimulatorBench ffcheck</c>).
/// </summary>
public class SynthesisFixtureTests
{

    [Fact]
    public void R1_luts_count_every_branch()
    {
        var r = SynthFixture.Resources("r1_lut_branches.vhdl", "r1_lut_branches");
        // v3.2.5 G (authorized 2026-12-01): with the 4-input LUT mapping the 8-bit adder takes one LUT per bit on
        // the carry chain (it was 3 per bit with the per-cell weights); yosys verifies the counts in CI (lutcheck).
        SynthFixture.Holds(r.LUTs >= 8, $"at least 8 LUTs (the 8-bit adder in the elsif branch, one per bit on the carry chain), got {r.LUTs}",
            "r1_lut_branches", SynthFixture.Describe(r));
    }

    [Fact]
    public void R2_an_internal_register_is_flip_flops()
    {
        var r = SynthFixture.Resources("r2_ff_internal.vhdl", "r2_ff_internal");
        SynthFixture.Expect(4, r.FlipFlops, "flip-flops of the internal 4-bit register r (ghdl synth: 4)", "r2_ff_internal", SynthFixture.Describe(r));
    }

    [Fact]
    public void R3_a_registered_comparison_is_one_flip_flop()
    {
        var r = SynthFixture.Resources("r3_comparison.vhdl", "r3_comparison");
        SynthFixture.Expect(1, r.FlipFlops, "flip-flops of the boolean register lt <= a < b (ghdl synth: 1)", "r3_comparison", SynthFixture.Describe(r));
        SynthFixture.Expect(1, r.ClockDomains, "clock domains (clk)", "r3_comparison", SynthFixture.Describe(r));
    }

    [Fact]
    public void R4_wait_until_rising_edge_is_a_register()
    {
        var n = SynthFixture.Netlist("r4_wait_until.vhdl", "r4_wait_until");
        SynthFixture.Expect(8, SynthFixture.DffBits(n), "register bits after `wait until rising_edge(clk)` (ghdl synth: 8)", "r4_wait_until", SynthFixture.Describe(n));
    }

    [Fact]
    public void R5_generated_registers_count()
    {
        var r = SynthFixture.Resources("r5_generate_ffs.vhdl", "r5_generate_ffs");
        SynthFixture.Expect(8, r.FlipFlops, "flip-flops of four generated 2-bit registers (ghdl synth: 8)", "r5_generate_ffs", SynthFixture.Describe(r));
    }

    [Fact]
    public void R6_block_ram_counts_used_memories_not_types()
    {
        var unused = SynthFixture.Resources("r6_bram.vhdl", "r6_unused_type");
        SynthFixture.Expect(0.0, unused.BRAMBlocks, "block RAM of a declared but unused array type", "r6_unused_type", SynthFixture.Describe(unused));
        var ram = SynthFixture.Resources("r6_bram.vhdl", "r6_ram");
        SynthFixture.Expect(1.0, ram.BRAMBlocks, "18 Kb blocks of a used 1024 × 18 memory", "r6_ram", SynthFixture.Describe(ram));
    }

    [Fact]
    public void R7_a_signal_named_clk_without_an_edge_is_no_clock()
    {
        var r = SynthFixture.Resources("r7_clock_by_name.vhdl", "r7_clock_by_name");
        SynthFixture.Expect(0, r.FlipFlops, "flip-flops of a combinational process sensitive to clk (ghdl synth: 0)", "r7_clock_by_name", SynthFixture.Describe(r));
        SynthFixture.Expect(0, r.ClockDomains, "clock domains without any edge", "r7_clock_by_name", SynthFixture.Describe(r));
    }

    [Fact]
    public void S2_the_event_idiom_is_a_rising_edge()
    {
        var n = SynthFixture.Netlist("s2_event.vhdl", "s2_event");
        SynthFixture.Expect(4, SynthFixture.DffBits(n), "register bits of `clk'event and clk = '1'` (ghdl synth: 4)", "s2_event", SynthFixture.Describe(n));
    }

    [Fact]
    public void S3_an_enable_next_to_the_edge_holds_the_value()
    {
        var n = SynthFixture.Netlist("s3_enable.vhdl", "s3_enable");
        SynthFixture.Expect(4, SynthFixture.DffBits(n), "register bits (ghdl synth: 4)", "s3_enable", SynthFixture.Describe(n));
        var en = SynthFixture.Net(n, "en");
        SynthFixture.Holds(n.Cells.Any(c => c.Kind == CellKind.MUX && c.Inputs.Any(p => p.NetId == en.Id)),
            "a MUX selected by en (q holds its value when en = '0')", "s3_enable", SynthFixture.Describe(n));
    }

    [Fact]
    public void S5_case_on_an_expression_a_slice_and_a_constant_is_a_multiplexer()
    {
        var n = SynthFixture.Netlist("s5_case_expr.vhdl", "s5_case_expr");
        SynthFixture.Holds(!n.Cells.Any(c => c.Kind == CellKind.BLACKBOX_PROCESS), "no black-box process", "s5_case_expr", SynthFixture.Describe(n));
        foreach (var output in new[] { "y", "z" })
        {
            var driver = SynthFixture.Driver(n, SynthFixture.Net(n, output));
            SynthFixture.Holds(driver.Kind != CellKind.CONST, $"{output} driven by logic, not a constant (got {driver.Kind})", "s5_case_expr", SynthFixture.Describe(n));
        }
    }

    [Fact]
    public void S6_the_selector_keeps_its_width()
    {
        var n = SynthFixture.Netlist("s6_select_width.vhdl", "s6_select_width");
        var sel = SynthFixture.Net(n, "sel");
        SynthFixture.Expect(3, sel.Width, "width of the selector net sel", "s6_select_width", SynthFixture.Describe(n));
        foreach (var eq in n.Cells.Where(c => c.Kind == CellKind.EQ && c.Inputs.Any(p => p.NetId == sel.Id && p.BusBit is null)))
            foreach (var p in eq.Inputs)
            {
                var net = n.Nets.Single(x => x.Id == p.NetId);
                SynthFixture.Expect(3, net.Width, $"width of comparator {eq.Id} input {p.Name} ({net.Name})", "s6_select_width", SynthFixture.Describe(n));
            }
    }

    [Fact]
    public void S7_a_conditional_assignment_synthesizes_the_same_way_every_time()
    {
        static string Names() => string.Join(",", SynthFixture.Netlist("s7_conditional.vhdl", "s7_conditional").Nets.Select(x => x.Name));
        string first = Names(), second = Names();
        SynthFixture.Holds(first == second, "the same net names in two syntheses", "s7_conditional", $"first:  {first}\nsecond: {second}");
    }

    [Fact]
    public void S8_the_multiplication_feeds_the_addition()
    {
        var n = SynthFixture.Netlist("s8_precedence.vhdl", "s8_precedence");
        var mul = n.Cells.Where(c => c.Kind == CellKind.MUL).ToList();
        var add = n.Cells.Where(c => c.Kind == CellKind.ADD).ToList();
        SynthFixture.Expect(1, mul.Count, "MUL cells in a + b * c", "s8_precedence", SynthFixture.Describe(n));
        SynthFixture.Expect(1, add.Count, "ADD cells in a + b * c", "s8_precedence", SynthFixture.Describe(n));
        SynthFixture.Holds(add[0].Inputs.Any(p => mul[0].Outputs.Any(o => o.NetId == p.NetId)),
            "the MUL output to be an input of the ADD (b * c binds tighter than +)", "s8_precedence", SynthFixture.Describe(n));
    }

    [Fact]
    public void S11_concurrent_assignments_in_a_generate_are_synthesized()
    {
        var n = SynthFixture.Netlist("s11_arch_generate.vhdl", "s11_arch_generate");
        SynthFixture.Holds(!n.Diagnostics.Any(d => d.Kind == "Unsupported"), "no Unsupported diagnostic", "s11_arch_generate", SynthFixture.Describe(n));
        SynthFixture.Expect(4, n.Cells.Count(c => c.Kind == CellKind.XOR), "XOR cells, one per generated copy", "s11_arch_generate", SynthFixture.Describe(n));
    }

    [Fact]
    public void S12_a_sequential_conditional_assignment_is_a_multiplexer()
    {
        var n = SynthFixture.Netlist("s12_seq_conditional.vhdl", "s12_seq_conditional");
        SynthFixture.Holds(!n.Cells.Any(c => c.Kind == CellKind.BLACKBOX_PROCESS), "no black-box process", "s12_seq_conditional", SynthFixture.Describe(n));
        SynthFixture.Holds(n.Cells.Any(c => c.Kind == CellKind.MUX), "a MUX for `y <= a when s = '1' else b`", "s12_seq_conditional", SynthFixture.Describe(n));
    }

    [Fact]
    public void S14_variables_of_the_same_name_in_two_processes_do_not_share_a_net()
    {
        var n = SynthFixture.Netlist("s14_homonymous_vars.vhdl", "s14_homonymous_vars");
        var y = SynthFixture.Driver(n, SynthFixture.Net(n, "y"));
        var z = SynthFixture.Driver(n, SynthFixture.Net(n, "z"));
        var shared = y.Inputs.Select(p => p.NetId).Intersect(z.Inputs.Select(p => p.NetId)).ToList();
        SynthFixture.Holds(shared.Count == 0, $"y (p1's t = a and b) and z (p2's t = a or b) driven by different nets; shared: {string.Join(", ", shared)}",
            "s14_homonymous_vars", SynthFixture.Describe(n));
    }

    [Fact]
    public void S15_concatenation_adds_the_widths()
    {
        var n = SynthFixture.Netlist("s15_concat.vhdl", "s15_concat");
        var y = SynthFixture.Net(n, "y");
        SynthFixture.Expect(8, y.Width, "width of y = a & b (4 + 4)", "s15_concat", SynthFixture.Describe(n));
        var inputs = n.Cells.SelectMany(c => c.Inputs).Select(p => p.NetId).ToHashSet();
        foreach (var part in new[] { "a", "b" })
            SynthFixture.Holds(inputs.Contains(SynthFixture.Net(n, part).Id), $"{part} to feed the concatenation", "s15_concat", SynthFixture.Describe(n));
    }

    [Fact]
    public void S16_a_large_alu_synthesizes_in_bounded_time()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var n = SynthFixture.Netlist("s16_alu_memory.vhdl", "ALU");
        SynthFixture.Holds(sw.Elapsed < TimeSpan.FromSeconds(10), $"synthesis within 10 s (took {sw.Elapsed.TotalSeconds:0.0} s)", "s16_alu_memory/ALU", SynthFixture.Describe(n));
        SynthFixture.Holds(n.Cells.Count < 100_000, $"fewer than 100 000 cells (got {n.Cells.Count})", "s16_alu_memory/ALU", SynthFixture.Describe(n));
    }

    [Fact]
    public void S1_branches_before_the_clock_edge_are_asynchronous_controls()
    {
        var n = SynthFixture.Netlist("s1_async_set_reset.vhdl", "s1_async_set_reset");
        SynthFixture.Holds(!n.Cells.Any(c => c.Kind == CellKind.BLACKBOX_PROCESS), "no black-box process (reset and set before the edge)", "s1_async_set_reset", SynthFixture.Describe(n));
        SynthFixture.Expect(4, SynthFixture.DffBits(n), "register bits (ghdl synth: one 4-bit $adff)", "s1_async_set_reset", SynthFixture.Describe(n));
    }

    /// <summary>
    /// v3.2.7 L8 (the pattern of 36_ElevatorSystem): a function synthesis draws opaque (its loop bounds are read while
    /// running), called at one site inside a function the process calls twice, is reported once, with its cause; before,
    /// each inlining added the cause and a second «see the diagnostic above» line (4 for one site).
    /// </summary>
    [Fact]
    public void An_opaque_function_is_reported_once_per_site_with_its_cause()
    {
        var n = SynthFixture.Netlist("opaque_once.vhdl", "opaque_once");
        var opaque = n.Diagnostics.Where(d => d.Kind == "UserFunctionBlackBox").ToList();
        SynthFixture.Holds(opaque.Count == 1 && opaque[0].Message.Contains("\"any_above\"") && opaque[0].Message.Contains("not constant"),
            $"one UserFunctionBlackBox for any_above at its one site, with its cause (loop bounds not constant); got {opaque.Count}: "
            + string.Join(" | ", opaque.Select(d => d.Message)), "opaque_once", SynthFixture.Describe(n));
    }

    /// <summary>
    /// v3.2.7 L9 (the add_bv of 76_ProgramCounter PCWithBTB): <c>orv(a, to_bv(4, W))</c>, whose formal <c>b</c> takes its range
    /// from an actual that is a call, is inlined with the body for the width synthesis draws for that actual; before, it
    /// was an opaque constant («its body is not available»).
    /// </summary>
    [Fact]
    public void A_function_shaped_by_an_actual_that_is_a_call_is_inlined()
    {
        var n = SynthFixture.Netlist("call_actual_call.vhdl", "argcall");
        var opaque = n.Diagnostics.Where(d => d.Kind == "UserFunctionBlackBox").Select(d => d.Message).ToList();
        SynthFixture.Holds(opaque.Count == 0, "orv inlined at both calls (no opaque constant); got: " + string.Join(" | ", opaque),
            "call_actual_call", SynthFixture.Describe(n));
    }

    [Fact]
    public void S9_a_function_with_an_early_return_in_a_loop_is_inlined()
    {
        var n = SynthFixture.Netlist("s9_inline_function.vhdl", "s9_inline_fn");
        SynthFixture.Holds(!n.Diagnostics.Any(d => d.Kind == "UserFunctionBlackBox"), "first_one inlined at both calls (no opaque constant)", "s9_inline_function", SynthFixture.Describe(n));
        SynthFixture.Expect(0, SynthFixture.DffBits(n), "register bits (ghdl synth: none)", "s9_inline_function", SynthFixture.Describe(n));
        foreach (var output in new[] { "ya", "yb" })
        {
            var driver = SynthFixture.Driver(n, SynthFixture.Net(n, output));
            var source = n.Nets.Single(x => x.Id == driver.Inputs[0].NetId);
            SynthFixture.Holds(source.Origin != NetOrigin.Constant, $"{output} driven by logic, not by a constant ({source.Name})", "s9_inline_function", SynthFixture.Describe(n));
        }
    }
}
