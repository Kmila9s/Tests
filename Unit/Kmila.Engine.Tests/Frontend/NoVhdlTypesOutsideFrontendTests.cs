using System.Text.RegularExpressions;
using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// v3.3.0 B: outside the front-ends a parse is read through <see cref="DesignUnit"/> and the IR (<c>Units</c>, <c>TopUnit</c>,
/// <c>PickTop(units)</c>, <see cref="DesignUnit.Design"/>), not through the VHDL entities (<c>ParsedUnit.Entities</c>,
/// <c>DesignResult.Entities</c>, <c>ParsedUnit.IrOf(Entity)</c>). Those stay for the UI until it moves (UI queue P17) and for the
/// tests of the VHDL front-end itself; the uses left are listed here per file, and a file may only use them less.
/// </summary>
public class NoVhdlTypesOutsideFrontendTests
{
    /// <summary>Lines that use <c>.Entities</c> / <c>IrOf</c> per file today (repository-relative path → count); only goes down.</summary>
    private static readonly Dictionary<string, int> Allowed = new(StringComparer.Ordinal)
    {
        // The UI (rule 32: changed by the UI agent, UI queue P17).
        ["App/Kmila/Kmila.Shared/Components/FlowDiagramViewer.razor"] = 2,
        ["App/Kmila/Kmila.Shared/Components/PortsPanel.razor"] = 1,
        ["App/Kmila/Kmila.Shared/Components/VisualRun/VisualPanel.razor"] = 2,
        ["App/Kmila/Kmila.Shared/Pages/Editor.razor"] = 7,
        // Tests that read the VHDL front-end's own entities (parser, adapter, synthesis fixtures).
        ["Tests/Unit/Kmila.Engine.Tests/Frontend/FrontendTests.cs"] = 9,
        ["Tests/Unit/Kmila.Engine.Tests/Frontend/InitialValueTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Frontend/ParseValueTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Interpreter/DeltaCycleEngineTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Interpreter/SignalAttributeTimeTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Interpreter/SimulationEndTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/ConcurrentSensitivityTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/IrExprTreeTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/IrStatementViewTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/IrWalkTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/VhdlDesignAdapterTests.cs"] = 9,
        ["Tests/Unit/Kmila.Engine.Tests/Ir/VhdlWaitRulesTests.cs"] = 2,
        ["Tests/Unit/Kmila.Engine.Tests/Parser/ParserCorpusTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Parser/RecordLayoutTests.cs"] = 1,
        ["Tests/Unit/Kmila.Engine.Tests/Synthesis/LutGoldenTests.cs"] = 6,
        ["Tests/Unit/Kmila.Engine.Tests/Synthesis/ResourceEstimatorTests.cs"] = 3,
        ["Tests/Unit/Kmila.Engine.Tests/Synthesis/SynthesisFixtureTests.cs"] = 4,
        ["Tests/Unit/Kmila.Engine.Tests/Synthesis/SynthesisTests.cs"] = 4,
        ["Tests/Unit/Kmila.Shared.Tests/Flow/FlowModelTests.cs"] = 1,
        ["Tests/Unit/Kmila.Shared.Tests/HierarchyMatchesFlattenedTests.cs"] = 4,
        ["Tests/Unit/Kmila.Shared.Tests/ScannerEndHandlingTests.cs"] = 5,
    };

    // A use in code (comment lines do not count); EditorTab.Entities is the UI's tab, not a parse's entities.
    private static readonly Regex Use = new(@"(?<!EditorTab)\.Entities\b|\bIrOf\b", RegexOptions.Compiled);

    [Fact]
    public void VhdlEntitiesAreReadOnlyWhereListed()
    {
        string root = RepositoryRoot();
        var grown = new List<string>();
        foreach (var dir in new[] { "App/Kmila", "Tests/Unit" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.*", SearchOption.AllDirectories))
            {
                if (!(file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))) continue;
                string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (rel.Contains("/obj/") || rel.Contains("/bin/") || rel.StartsWith("App/Kmila/Kmila.Frontend/", StringComparison.Ordinal)
                    || rel.EndsWith("/" + nameof(NoVhdlTypesOutsideFrontendTests) + ".cs", StringComparison.Ordinal)) continue;
                int count = File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Count(l => Use.IsMatch(l));
                int allowed = Allowed.GetValueOrDefault(rel);
                if (count > allowed)
                    grown.Add($"{rel}: {count} lines using .Entities/IrOf (allowed {allowed}): read the parse through Units/TopUnit/PickTop(units) and DesignUnit.Design instead");
            }
        Assert.True(grown.Count == 0,
            "VHDL entities read outside the front-end where the list does not allow them (v3.3.0 B):\n" + string.Join('\n', grown));
    }

    /// <summary>The checkout's root (the folder with <c>App/Kmila</c> and <c>Tests/Unit</c>), walking up from the test binaries.</summary>
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "App", "Kmila", "Kmila.Frontend")) && Directory.Exists(Path.Combine(dir.FullName, "Tests", "Unit")))
                return dir.FullName;
        throw new DirectoryNotFoundException(
            $"no folder above {AppContext.BaseDirectory} holds App/Kmila/Kmila.Frontend and Tests/Unit: the test reads the sources of the checkout and needs both");
    }
}
