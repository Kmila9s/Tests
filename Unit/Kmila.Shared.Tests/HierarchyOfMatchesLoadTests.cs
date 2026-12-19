using System.IO;
using System.Linq;
using Interpreter.Synthesis;
using Kmila.Frontend;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.0 C (S6): the hierarchy of a loaded design (<see cref="DesignHierarchy.Of(DesignResult, FabricProfile?)"/>, the units its
/// load already parsed) is the hierarchy of its files analysed again (<see cref="DesignHierarchy.Load"/>): the same units, each with
/// the same body, instances and resources, and the same diagnostics. The build then reads the load it made instead of scanning the project twice.
/// </summary>
public class HierarchyOfMatchesLoadTests
{
    private static readonly string HierarchyDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hierarchy");

    public static TheoryData<string> Targets()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(HierarchyDir, "*.vhd").OrderBy(f => f, StringComparer.Ordinal)) data.Add(Path.GetFileName(file));
        return data;
    }

    [Theory]
    [MemberData(nameof(Targets))]
    public void The_hierarchy_of_a_build_is_the_hierarchy_of_its_files(string target)
    {
        var files = Directory.GetFiles(HierarchyDir, "*.vhd").OrderBy(f => f, StringComparer.Ordinal).ToList();
        // As ProgramBuilder builds the file being edited: every project source scanned, the target parsed.
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Files = files, ParseTarget = Path.Combine(HierarchyDir, target) });
        design.ThrowIfFailed();

        var load = DesignHierarchy.Load(files);
        var of = DesignHierarchy.Of(design);
        var expected = Describe(load);
        var actual = Describe(of);
        var onlyLoad = expected.Except(actual).Select(l => "  only in Load: " + l);
        var onlyOf = actual.Except(expected).Select(l => "  only in Of:   " + l);
        var differences = onlyLoad.Concat(onlyOf).ToList();
        Assert.True(differences.Count == 0,
            $"target {target}: the hierarchy of the build (Of, {actual.Count} units) differs from the hierarchy of its files (Load, {expected.Count} units):\n" +
            string.Join('\n', differences));
    }

    /// <summary>One line per unit, by name: body, instances (unit names), own and hierarchical resources; then each diagnostic.</summary>
    private static List<string> Describe(DesignHierarchy hierarchy) =>
        [.. Units(hierarchy), .. hierarchy.Diagnostics.Select(d => "diagnostic " + d.Format("project"))];

    private static IEnumerable<string> Units(DesignHierarchy hierarchy) =>
        hierarchy.DesignUnits.Select(u => u.Design).OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase).Select(u =>
        {
            var ir = u.Design;
            string resources = ir.HasBody ? $"self {Usage(hierarchy.SelfOf(ir))} | hier {Usage(hierarchy.HierarchicalOf(ir))}" : "interface";
            return $"{u.Name}: instances [{string.Join(", ", ir.Instances.Select(i => i.Unit))}] {resources}";
        });

    private static string Usage(ResourceUsage r) => $"FF {r.FlipFlops} LUT {r.LUTs} DSP {r.DSPSlices} BRAM {r.BRAMBlocks} IO {r.IOPins}";
}
