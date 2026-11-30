using System.IO;
using System.Linq;
using Interpreter.Synthesis;
using Kmila.Frontend;

namespace Kmila.Shared.Tests;

// Hierarchical resource estimation (2026-10-23; v3.2.4 H: from the netlists, through
// DesignHierarchy). Locks the behaviour that a structural top's resource usage aggregates its
// port-mapped sub-components, instead of reporting only its own I/O.
//
//   struct_top  → adder8 + reg8        : the reg8's 8 flip-flops roll up
//   two_regs    → reg8 (x2)            : per-instance counting → 16 FFs
//   generic_top → reg_n generic(N=>16) : generic override scales to 16 FFs
//   default_top → reg_n (no map)       : default generic → 8 FFs
//   nested_top  → reg_pair(W=>16) → reg_n(N=>W) x2 : a non-leaf child specialized → 32 FFs
//   reg8        → (leaf)               : self-usage unchanged under aggregation
//
// Fixtures live under Fixtures/Hierarchy/*.vhd (copied next to the test
// assembly). The whole suite runs serialized (see AssemblyInfo.cs) because parsing
// leans on the process-global engine registries.
public class HierarchicalResourceTests
{
    private static readonly string FixtureDir = Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "Hierarchy");

    // Parses the whole fixture design, then aggregates the named top entity's
    // subtree usage exactly as the app's build / `kmila fit` do.
    private static (DesignHierarchy Hierarchy, Interpreter.Ir.IrDesign Top, ResourceUsage Usage) Aggregate(string topName)
    {
        var hierarchy = DesignHierarchy.Load(Directory.GetFiles(FixtureDir, "*.vhd").OrderBy(f => f, StringComparer.Ordinal));
        var top = hierarchy.Find(topName)
            ?? throw new Xunit.Sdk.XunitException($"Fixtures/Hierarchy: no unit '{topName}'; diagnostics: [{string.Join(" | ", hierarchy.Diagnostics.Select(d => d.Message))}]");
        Assert.True(hierarchy.Diagnostics.Count == 0,
            $"{topName}: the fixture design should load without warnings, got [{string.Join(" | ", hierarchy.Diagnostics.Select(d => $"{d.File}:{d.Line}: {d.Message}"))}]");
        return (hierarchy, top, hierarchy.HierarchicalOf(top));
    }

    private static string Describe(ResourceUsage r) =>
        $"FF={r.FlipFlops} LUT={r.LUTs} DSP={r.DSPSlices} BRAM={r.BRAMBlocks} IO={r.IOPins} clocks={r.ClockDomains} [{string.Join(",", r.ClockSignals)}]";

    private static void Expect(int expected, int actual, string what, string top, ResourceUsage r)
    {
        if (expected != actual) Assert.Fail($"{top}: {what}: expected {expected}, got {actual} ({Describe(r)})");
    }

    [Fact]
    public void StructuralTop_RollsUpChildFlipFlops()
    {
        var (_, _, r) = Aggregate("struct_top");
        // reg8 contributes 8 FFs; adder8 is purely combinational.
        Expect(8, r.FlipFlops, "flip-flops (reg8's 8)", "struct_top", r);
        // I/O is the TOP entity's own ports only (clk + x + y + outp = 25),
        // never the internal child ports.
        Expect(25, r.IOPins, "I/O pins (the top's own ports)", "struct_top", r);
        // The child's clocked process surfaces one clock domain.
        Expect(1, r.ClockDomains, "clock domains", "struct_top", r);
    }

    [Fact]
    public void RepeatedInstances_AreCountedPerInstance()
    {
        var (_, _, r) = Aggregate("two_regs");
        // Two reg8 instances = two hardware copies = 16 FFs.
        Expect(16, r.FlipFlops, "flip-flops of two reg8 instances", "two_regs", r);
    }

    [Fact]
    public void GenericMapOverride_ScalesChildWidth()
    {
        var (_, _, r) = Aggregate("generic_top");
        // reg_n instantiated at N => 16 must count 16 FFs, not its default 8.
        Expect(16, r.FlipFlops, "flip-flops of reg_n at N => 16", "generic_top", r);
    }

    [Fact]
    public void NoGenericMap_UsesChildDefaults()
    {
        var (_, _, r) = Aggregate("default_top");
        // reg_n with no generic map falls back to its declared default N = 8.
        Expect(8, r.FlipFlops, "flip-flops of reg_n at its default N = 8", "default_top", r);
    }

    [Fact]
    public void GenericMapOverride_SpecializesANonLeafChild()
    {
        var (_, _, r) = Aggregate("nested_top");
        // reg_pair at W => 16 passes W to two reg_n: 2 x 16 = 32 FFs (ghdl synth: 32), not 2 x 4.
        Expect(32, r.FlipFlops, "flip-flops of reg_pair at W => 16 (two reg_n at N => 16; ghdl synth: 32)", "nested_top", r);
    }

    [Fact]
    public void LeafEntity_AggregatesToItsOwnSelfUsage()
    {
        // A leaf (no instantiations) aggregates to exactly its self estimate.
        var (hierarchy, top, hier) = Aggregate("reg8");
        Expect(hierarchy.SelfOf(top).FlipFlops, hier.FlipFlops, "aggregate flip-flops of a leaf (its self estimate)", "reg8", hier);
        Expect(8, hier.FlipFlops, "flip-flops of reg8", "reg8", hier);
    }
}
