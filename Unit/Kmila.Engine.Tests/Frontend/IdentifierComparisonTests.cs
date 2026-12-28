using System.Text.RegularExpressions;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// G45 (v3.3.2): outside a front-end, the names of a design compare by the language's rule (<c>IrNames</c>, from
/// <c>IrRuntime.Names</c>/<c>HdlLanguage.Names</c>), never by a fixed case-insensitive comparison: a case-sensitive language
/// (SystemVerilog) must not see <c>a</c> and <c>A</c> collapse. The language-neutral code still holds case-insensitive text
/// rules that are not identifier comparisons (extensions, options, ids, severities, heuristics, the VHDL block codec); they
/// are counted here per file, and a file may only hold fewer. A new one is either a name (use the language's rule) or
/// text (add it with its reason). <c>Kmila-9s-work/tools/idcase_trim.sh</c> lowers the counts that went down.
/// </summary>
public class IdentifierComparisonTests
{
    /// <summary>Case-insensitive text rules per file today (repository-relative path → lines); only goes down.</summary>
    private static readonly Dictionary<string, int> Allowed = new(StringComparer.Ordinal)
    {
        // Core (the IR and the engine, v3.3.3 N1): IrNames itself; time units and hex prefixes (IrTime, IrCodec).
        // Interpreter: IEEE function names of the VHDL primitives table; constant values and pin-name heuristics of the
        // netlist (FsmRecode, LutMapper, BlockGraphBuilder).
        ["Core/Ir/IrTime.cs"] = 1,
        ["Core/Ir/IrNames.cs"] = 2,
        ["Core/Ir/IrCodec.cs"] = 2,
        ["Interpreter/Synthesis/SynthesisContext.cs"] = 1,
        ["Interpreter/Synthesis/IEEEPrimitives.cs"] = 1,
        ["Interpreter/Synthesis/LutMapper.cs"] = 3,
        ["Interpreter/Synthesis/FsmRecode.cs"] = 1,
        ["Interpreter/Synthesis/Layout/BlockGraphBuilder.cs"] = 6,
        // Front-end: extensions and language ids (HdlLanguage, HdlRegistry) and the VHDL front-end's own files (Vhdl*.cs).
        ["App/Kmila/Kmila.Frontend/HdlRegistry.cs"] = 3,
        ["App/Kmila/Kmila.Frontend/VhdlLibraryPreparer.cs"] = 11,
        ["App/Kmila/Kmila.Frontend/HdlLanguage.cs"] = 2,
        ["App/Kmila/Kmila.Frontend/VhdlFrontend.cs"] = 4,
        // Shared: file names, settings, catalog ids, keywords of stimulus options, clock-name heuristics, the VHDL block codec
        // (VhdlBlockBuilder/Emitter, GateAnimationChecker), value text (WaveformComparer.Same), and the files ui2-b changed
        // (ReplayState, ReplayBuilder, ExecutionTimeline, PracticeEvaluator: UI queue P20) plus WaveformData (the UI's).
        // ColorContrast (UI2-I4): CSS colour text (#hex, rgb(), hsl()) is case-insensitive by CSS; it is no name.
        ["App/Kmila/Kmila.Shared/Services/ColorContrast.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/StimulusOptions.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/FeedbackHelper.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/ReplayBuilder.cs"] = 4,
        ["App/Kmila/Kmila.Shared/Services/ConceptCatalog.cs"] = 3,
        ["App/Kmila/Kmila.Shared/Services/SchematicExporter.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/LessonProgressStore.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/GitHubAuth.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/AutoErrorReporter.cs"] = 4,
        ["App/Kmila/Kmila.Shared/Services/ConceptProgressStore.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/VhdlBlockEmitter.cs"] = 5,
        ["App/Kmila/Kmila.Shared/Services/ProjectTemplateService.cs"] = 4,
        ["App/Kmila/Kmila.Shared/Services/LessonCatalog.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/StimulusBuilder.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/ReplayState.cs"] = 7,
        ["App/Kmila/Kmila.Shared/Services/GateAnimationChecker.cs"] = 17,
        ["App/Kmila/Kmila.Shared/Services/SourceCatalogService.cs"] = 3,
        ["App/Kmila/Kmila.Shared/Services/ProjectBundleService.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/VhdlBlockBuilder.cs"] = 67,
        ["App/Kmila/Kmila.Shared/Services/ClockPortPolicy.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/FileTypes.cs"] = 3,   // ui2-b UI2-F1: extensions of the files Kmila watches
        ["App/Kmila/Kmila.Shared/Services/UserAssetStore.cs"] = 8,
        ["App/Kmila/Kmila.Shared/Services/Ui/ProblemsList.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/Board/IBoardHost.cs"] = 2,   // ui2-b UI2-G: the board tools' run-mode keywords (timer, fastest, free), not HDL names
        ["App/Kmila/Kmila.Shared/Services/Ui/FpgaChoice.cs"] = 4,   // ui2-b: FPGA files by path and file name (a file system that ignores case)
        ["App/Kmila/Kmila.Shared/Services/Vcd/VcdReader.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/Vcd/WaveformComparer.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/VersionControl/ProjectVersionControl.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/Examples/ExampleProjectFactory.cs"] = 3,
        ["App/Kmila/Kmila.Shared/Services/Api/SimulationApiHandlers.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/Api/PortMoments.cs"] = 1,   // moved from HeadlessSimulator (v3.3.2 E)
        ["App/Kmila/Kmila.Shared/Services/Files/ProjectDiskSync.cs"] = 1,   // ui2-b UI2-F1: project file paths ignored while Kmila writes them
        ["App/Kmila/Kmila.Shared/Services/Practice/PracticeSessionExportService.cs"] = 1,
        ["App/Kmila/Kmila.Shared/Services/Practice/PracticeCatalog.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Services/Practice/PracticeEvaluator.cs"] = 2,   // ui2-b P20: ports by IrNames; left: an enumeration literal, a marker in the source
        ["App/Kmila/Kmila.Shared/Models/WaveformData.cs"] = 2,   // ui2-b UI2-C P14: JSON property names of a stored transition
        ["App/Kmila/Kmila.Shared/Models/EditorPaneState.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Models/ExecutionTimeline.cs"] = 2,
        ["App/Kmila/Kmila.Shared/Models/LearnMap.cs"] = 8,
        ["App/Kmila/Kmila.Shared/Models/AppSettings.cs"] = 3,
        ["App/Kmila/Kmila.Shared/Models/LessonIndexItem.cs"] = 2,
        // TestKit: clock names in a shape line, VHDL type marks of the VHDL harness generator.
        ["App/Kmila/Kmila.TestKit/Shape/DesignShape.cs"] = 1,
        ["App/Kmila/Kmila.TestKit/Harness/VhdlHarnessGenerator.cs"] = 4,
        // CLI: options, extensions, file names, value text of assertions, the VHDL highlighter, OutputWriter (ui2-b changed it).
        ["App/Kmila/Kmila.CLI/Program.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Tui/WaveModel.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Tui/TuiApp.cs"] = 5,
        ["App/Kmila/Kmila.CLI/Tui/AnsiTerminal.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Tui/VhdlHighlighter.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Simulation/OutputWriter.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Simulation/AssertionChecker.cs"] = 5,
        ["App/Kmila/Kmila.CLI/Simulation/FpgaResolver.cs"] = 2,
        ["App/Kmila/Kmila.CLI/Simulation/PracticeContent.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Simulation/SourceStaging.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Simulation/DurationParser.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Cli/ArgParser.cs"] = 2,
        ["App/Kmila/Kmila.CLI/Commands/SynthCommand.cs"] = 2,
        ["App/Kmila/Kmila.CLI/Commands/PracticeCommand.cs"] = 2,
        ["App/Kmila/Kmila.CLI/Commands/SimCommand.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Simulation/StimulusParser.cs"] = 1,   // moved from SimCommand (v3.3.2 E)
        ["App/Kmila/Kmila.CLI/Commands/FitCommand.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Commands/CompletionCommand.cs"] = 1,
        ["App/Kmila/Kmila.CLI/Commands/FlowCommand.cs"] = 2,
        ["App/Kmila/Kmila.CLI/I18n/Strings.cs"] = 1,
    };

    /// <summary>
    /// The language-neutral code the Tests checkout holds: everything but a front-end's own analyzer (<c>Interpreter/Vhdl</c>).
    /// SimulatorBench is a repository of its own that the CI of Tests does not clone; its sites were moved in v3.3.2 A.
    /// </summary>
    private static readonly string[] Scanned =
    [
        "Core/Engine", "Core/Ir", "Interpreter/Synthesis", "App/Kmila/Kmila.Frontend", "App/Kmila/Kmila.Shared/Services",
        "App/Kmila/Kmila.Shared/Models", "App/Kmila/Kmila.TestKit", "App/Kmila/Kmila.CLI",
    ];

    // A use in code (comment lines do not count).
    private static readonly Regex Use = new(@"OrdinalIgnoreCase|ToLowerInvariant\(|ToUpperInvariant\(", RegexOptions.Compiled);

    [Fact]
    public void NeutralCodeComparesNamesByTheLanguagesRule()
    {
        string root = RepositoryRoot();
        var grown = new List<string>();
        foreach (var dir in Scanned)
        {
            string full = Path.Combine(root, dir);
            if (!Directory.Exists(full))
            {
                grown.Add($"{dir}: the folder does not exist in this checkout (the scan needs every repository side by side)");
                continue;
            }
            foreach (var file in Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (rel.Contains("/obj/") || rel.Contains("/bin/") || rel.Contains("/Cases/") || rel.Contains("/results/")) continue;
                int count = File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Count(l => Use.IsMatch(l));
                int allowed = Allowed.GetValueOrDefault(rel);
                if (count > allowed)
                    grown.Add($"{rel}: {count} case-insensitive comparisons (allowed {allowed}): compare HDL names with the design's IrNames "
                              + "(IrDesign.Names, HdlLanguage.Names); a text rule that is not a name goes in the list with its reason");
            }
        }
        Assert.True(grown.Count == 0, "case-insensitive comparisons in language-neutral code where the list does not allow them (G45):\n" + string.Join('\n', grown));
    }

    /// <summary>The folder that holds the repositories side by side (Core, Interpreter, App/Kmila, Tests).</summary>
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "App", "Kmila", "Kmila.Frontend")) && Directory.Exists(Path.Combine(dir.FullName, "Core", "Ir")))
                return dir.FullName;
        throw new DirectoryNotFoundException(
            $"no folder above {AppContext.BaseDirectory} holds App/Kmila/Kmila.Frontend and Core/Ir: the test reads the sources of the checkout and needs both");
    }
}
