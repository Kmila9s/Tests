using System.IO;
using System.Linq;
using Interpreter.Synthesis;
using Kmila.Frontend;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.2.4 H: the flip-flops a structural top counts through its hierarchy (each instance's
/// unit, specialized by its generic map) are the register bits of the same top flattened by the
/// elaborator and synthesized as one design. Two roads to one figure: if they disagree, one of
/// them is wrong.
/// </summary>
public class HierarchyMatchesFlattenedTests
{
    private static readonly string FixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hierarchy");

    [Theory]
    [InlineData("struct_top")]
    [InlineData("two_regs")]
    [InlineData("generic_top")]
    [InlineData("default_top")]
    [InlineData("nested_top")]
    public void Hierarchical_flip_flops_equal_the_flattened_registers(string topName)
    {
        var files = Directory.GetFiles(FixtureDir, "*.vhd").OrderBy(f => f, StringComparer.Ordinal).ToList();
        var hierarchy = DesignHierarchy.Load(files);
        var top = hierarchy.Find(topName) ?? throw new Xunit.Sdk.XunitException($"Fixtures/Hierarchy: no unit '{topName}'");
        int hierarchical = hierarchy.HierarchicalOf(top).FlipFlops;

        var frontend = Frontends.For(HdlLanguages.Vhdl);
        var flat = frontend.ElaborateSource(files, topName)
            ?? throw new Xunit.Sdk.XunitException($"{topName}: the elaborator returned no flattened text (it should inline the instances)");
        var unit = frontend.ParseSource(flat);
        if (unit.Error is { } error) Assert.Fail($"{topName}: the flattened design does not analyse: {error.Message}");
        var flatTop = frontend.PickTop(unit.Entities, topName)
            ?? throw new Xunit.Sdk.XunitException($"{topName}: no top in the flattened design (entities: {string.Join(", ", unit.Entities.Select(e => e.Name))})");
        var netlist = Synthesizer.Synthesize(unit.IrOf(flatTop));
        int flattened = ResourceEstimator.Estimate(netlist, unit.IrOf(flatTop)).FlipFlops;

        Assert.True(hierarchical == flattened,
            $"{topName}: flip-flops through the hierarchy = {hierarchical}, registers of the flattened top = {flattened}; they must agree");
    }
}
