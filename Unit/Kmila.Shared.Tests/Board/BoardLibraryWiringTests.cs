using System.Reflection;
using Kmila.Frontend;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Board;
using Kmila.Shared.Services.Vcd;
using Kmila.CLI.Services;

namespace Kmila.Shared.Tests.Board;

/// <summary>
/// P26 (v3.3.3 N6, M16 in the App): where the host registers a board, its blocks library goes with the App's loads as
/// implicit sources. <c>uart_probe</c> (<c>use work.kmila_hw.all</c>, an instance of <c>kmila_uart</c>) and its testbench,
/// without the two files, run through the editor's build (<see cref="ProgramBuilder"/>) and the HTTP API's
/// (<see cref="HeadlessSimulator"/>): with a board the UART loops its bytes back and <c>good</c> counts them; without one
/// nothing implicit is analysed. The engine's own behaviour (like GHDL, a project's copy wins) is ImplicitSourceTests'.
/// M18 in the App (2026-12-25): without a board, the same loads and <c>kmila check</c> say how to get <c>kmila_hw</c>
/// (<see cref="BoardUnitHints"/>); the engine's side is UnknownWorkUnitTests'.
/// </summary>
public sealed class BoardLibraryWiringTests
{
    private const string Origin = "the board's built-in kmila_hw, KmilaHardware (test)";
    private const long RunNs = 2_000;
    private static readonly string[] Design = ["uart_probe.vhd", "uart_probe_tb.vhd"];

    // The fixture's text (TestDesigns.Fixture reads it).
    private static string Fixture(string name) => TestDesigns.Fixture("V333", "kmila_hw", name);

    /// <summary>A board host that only has the library (the rest is not needed to load a design).</summary>
    public class LibraryOnlyBoard : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(IBoardHost.ImplicitSources) => (IReadOnlyList<ImplicitSource>)
            [
                new("kmila_hw.vhd", Fixture("kmila_hw.vhd"), Origin),
                new("kmila_hw_models.vhd", Fixture("kmila_hw_models.vhd"), Origin),
            ],
            _ => throw new NotSupportedException($"the test board only has its library; {method?.Name} was called"),
        };

        public static IBoardHost Create() => DispatchProxy.Create<IBoardHost, LibraryOnlyBoard>();
    }

    private static string NewProject()
    {
        string dir = Path.Combine(Path.GetTempPath(), "kmila-p26-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        foreach (var f in Design) File.WriteAllText(Path.Combine(dir, f), Fixture(f));
        return dir;
    }

    private static long LastGood(string vcd, string what)
    {
        var doc = VcdReader.Parse(vcd);
        var good = doc.Signals.FirstOrDefault(s => s.Path is "uart_probe_tb.good" or "uart_probe_tb/good" || s.DisplayPath.EndsWith("uart_probe_tb.good", StringComparison.Ordinal))
            ?? doc.Signals.FirstOrDefault(s => s.Name.StartsWith("good", StringComparison.Ordinal))
            ?? throw new Xunit.Sdk.XunitException($"{what}: the run's VCD has no 'good' of uart_probe_tb; it has {string.Join(", ", doc.Signals.Select(s => s.DisplayPath))}");
        string last = good.Transitions.Count == 0 ? "" : good.Transitions[^1].Value;
        return last.Length > 0 && last.All(c => c is '0' or '1') ? Convert.ToInt64(last, 2) : 0;
    }

    private static async Task<(string Vcd, string? Error)> BuildAsync(IBoardHost? board)
    {
        string dir = NewProject();
        try
        {
            using var builder = new ProgramBuilder(board: board);
            string? buildError = null;
            builder.OnBuildError += (msg, det) => buildError ??= string.IsNullOrEmpty(det) ? msg : $"{msg}: {det}";
            await builder.RunTestbenchAsync(dir, "uart_probe_tb.vhd", RunNs, 100);
            string? error = buildError ?? builder.LastRunError;
            return (builder.SimulationHistory?.ExportToVcd("uart_probe_tb") ?? "", error);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task The_editor_build_runs_a_board_design_without_the_copied_files()
    {
        var (vcd, error) = await BuildAsync(LibraryOnlyBoard.Create());
        Assert.True(error is null, $"with the board's library the testbench must build and run; it failed: {error}");
        long good = LastGood(vcd, "with the board");
        Assert.True(good > 0, $"with the board's library kmila_uart loops its bytes back, so good counts some in {RunNs} ns; it ended at {good}");
    }

    [Fact]
    public async Task Without_a_board_the_editor_build_gets_nothing_implicit()
    {
        var (vcd, _) = await BuildAsync(null);
        long good = vcd.Length == 0 ? 0 : LastGood(vcd, "without a board");
        Assert.True(good == 0, $"without a board kmila_uart is not loaded, so nothing loops back and good stays 0; it ended at {good}");
    }

    private static async Task<HeadlessRunResult> ApiRunAsync(IBoardHost? board, string entry = "uart_probe_tb")
    {
        var store = new SandboxProjectStore();
        var project = store.Create("p26", retain: false);
        try
        {
            foreach (var f in Design) project.WriteFile(f, Fixture(f));
            var sim = new HeadlessSimulator(store, board);
            return await sim.RunRequestAsync(new SimulateRequest { ProjectId = project.Id, EntryPoint = entry, Duration = (int)RunNs, SystemClockMhz = 100 });
        }
        finally { store.Delete(project.Id); }
    }

    [Fact]
    public async Task The_HTTP_API_carries_the_board_library_and_names_its_origin()
    {
        var run = await ApiRunAsync(LibraryOnlyBoard.Create());
        Assert.True(run.EngineError is null, $"with the board's library the API run must not fail: {run.EngineError}");
        Assert.True(run.Log.Any(l => l == $"[implicit] kmila_hw.vhd of {Origin}: analysed in work"),
            $"the load says it analysed kmila_hw.vhd of {Origin}; its log:\n  {string.Join("\n  ", run.Log)}");
        long good = LastGood(run.History.ExportToVcd("uart_probe_tb"), "API with the board");
        Assert.True(good > 0, $"through the API with the board, good counts the looped bytes; it ended at {good}");
    }

    [Fact]
    public async Task Without_a_board_the_HTTP_API_analyses_nothing_implicit()
    {
        var run = await ApiRunAsync(null);
        Assert.True(!run.Log.Any(l => l.StartsWith("[implicit]", StringComparison.Ordinal)),
            $"without a board no implicit source is analysed; its log:\n  {string.Join("\n  ", run.Log)}");
    }

    private static string FixturePath(string name) => TestDesigns.FixturePath("V333", "kmila_hw", name);

    private static string Shown(CheckReport report) =>
        string.Join("\n", report.Files.SelectMany(f => f.Diagnostics.Select(d => $"  {Path.GetFileName(f.File)}:{d.Line}:{d.StartColumn} [{d.Code} {d.Severity}] {d.Message}")));

    [Fact]
    public void Without_a_board_kmila_check_says_how_to_get_kmila_hw_at_its_use()
    {
        var report = CheckService.Check([FixturePath("uart_probe.vhd")], BoardUnitHints.For(null));
        var use = report.Files.SelectMany(f => f.Diagnostics).FirstOrDefault(d => d.Code == "GHDL-UNKNOWN-UNIT" && d.Subject == "kmila_hw");
        Assert.True(use is { Line: 6, StartColumn: 10 } && use.Message.EndsWith(". " + BoardUnitHints.MissingPackageAdvice, StringComparison.Ordinal),
            $"without a board, the use of kmila_hw (uart_probe.vhd:6:10) is GHDL's unknown unit followed by how to get it; the check reported:\n{Shown(report)}");
    }

    [Fact]
    public void With_a_board_there_is_nothing_to_advise_and_kmila_check_accepts_the_design()
    {
        var board = LibraryOnlyBoard.Create();
        Assert.True(BoardUnitHints.For(board).Count == 0,
            $"with a board its library goes with every load, so there is no advice; got {string.Join(", ", BoardUnitHints.For(board).Keys)}");
        var report = CheckService.Check([FixturePath("uart_probe.vhd")], BoardUnitHints.For(board), board);
        Assert.True(!report.Files.SelectMany(f => f.Diagnostics).Any(d => d.Severity == Parser.Models.DiagnosticSeverity.Error),
            $"with the board's library GHDL 6 accepts uart_probe.vhd (UnknownWorkUnitTests); the check reported:\n{Shown(report)}");
    }

    [Fact]
    public async Task Without_a_board_the_HTTP_API_run_goes_on_and_warns_how_to_get_kmila_hw()
    {
        // The run's notices are its entry unit's, so the entry is uart_probe, whose file has the use.
        var run = await ApiRunAsync(null, "uart_probe");
        var use = run.Notices.FirstOrDefault(d => d.Subject == "kmila_hw");
        Assert.True(use is { Severity: Parser.Models.DiagnosticSeverity.Warning } && use.Message.EndsWith(". " + BoardUnitHints.MissingPackageAdvice, StringComparison.Ordinal),
            $"without a board the run goes on (rule 26) with a warning at the use of kmila_hw that says how to get it; error: {run.EngineError ?? "none"}; notices:\n  "
            + string.Join("\n  ", run.Notices.Select(d => $"{d.Line}:{d.StartColumn} [{d.Code} {d.Severity}] {d.Message}")));
    }

    /// <summary>
    /// The Visual view's load (<see cref="ProgramBuilder.LoadAsync"/>) is the build's: the board's library goes with it, and the
    /// host's library services are asked for what the project imports, as for a build. It changes nothing of the builder.
    /// </summary>
    [Fact]
    public async Task The_visual_load_carries_the_board_and_the_project_libraries_and_leaves_the_builder_as_it_was()
    {
        string dir = NewProject();
        try
        {
            var asked = new AskedLibraries();
            using var builder = new ProgramBuilder(new HdlLibraries(asked), board: LibraryOnlyBoard.Create());
            var design = await builder.LoadAsync(dir, Path.Combine(dir, "uart_probe.vhd"));
            design.ThrowIfFailed();
            var errors = design.Diagnostics.Where(d => d.Severity == Parser.Models.DiagnosticSeverity.Error || d.Code == "GHDL-UNKNOWN-UNIT").ToList();
            Assert.True(design.TopUnit?.Name == "uart_probe" && errors.Count == 0,
                $"with a board, uart_probe loads with kmila_hw found; got top {design.TopUnit?.Name ?? "none"} and {string.Join("; ", errors.Select(d => d.Format("uart_probe.vhd")))}");
            Assert.True(asked.Sources is { } s && Design.All(f => s.Any(p => Path.GetFileName(p) == f)),
                $"the host's libraries are prepared for every source of the project ({string.Join(", ", Design)}); asked for {(asked.Sources is null ? "none" : string.Join(", ", asked.Sources.Select(Path.GetFileName)))}");
            Assert.True(builder.Design is null && builder.Hierarchy is null && !builder.IsBuilding,
                $"a load for the Visual view is not a build; the builder has design {builder.Design?.TopUnit?.Name ?? "none"}, building {builder.IsBuilding}");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    /// <summary>A library service that compiles nothing and remembers what it was asked for.</summary>
    private sealed class AskedLibraries : IHdlLibraryService
    {
        public IReadOnlyList<string>? Sources { get; private set; }
        public HdlLanguage Language => HdlLanguages.Vhdl;
        public Task<PreparedLibraries?> PrepareAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken = default)
        {
            Sources = sources;
            return Task.FromResult<PreparedLibraries?>(null);
        }
    }
}
