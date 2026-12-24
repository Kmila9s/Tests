using Kmila.Frontend;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Vcd;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.3 N6, M16: the board's blocks (<c>kmila_hw</c>) as sources the host carries. <c>uart_probe</c> (<c>use work.kmila_hw.all</c>,
/// an instance of <c>kmila_uart</c>) with its testbench and without the two files simulates as with them, and as GHDL 6 with them
/// (<c>Fixtures/V333/kmila_hw</c>, copied from KmilaHardware with its version in <c>VERSION.md</c>). A project that copied the files
/// keeps its own; a message about an implicit file names where it comes from.
/// </summary>
public sealed class ImplicitSourceTests
{
    private const string Origin = "kmila_hw integrada, KmilaHardware 0.9.0";

    // The first 2 µs of GHDL's 11 µs (some 200 bytes through the loop): enough to tell the blocks ran, a fifth of the run.
    private const int WindowNs = 2_000;
    private static string Fixture(string name) => File.ReadAllText(TestDesigns.FixturePath("V333", "kmila_hw", name));

    private static readonly ImplicitSource[] Board =
    [
        new("kmila_hw.vhd", Fixture("kmila_hw.vhd"), Origin),
        new("kmila_hw_models.vhd", Fixture("kmila_hw_models.vhd"), Origin),
    ];

    private static Task<HeadlessRunResult> RunAsync(IEnumerable<string> files, IReadOnlyList<ImplicitSource> implicitSources, string what,
        bool allowError = false) =>
        RunAsync(files.ToDictionary(name => name, Fixture), "uart_probe_tb", implicitSources, what, allowError);

    private static async Task<HeadlessRunResult> RunAsync(IReadOnlyDictionary<string, string> files, string entry,
        IReadOnlyList<ImplicitSource> implicitSources, string what, bool allowError = false)
    {
        var store = new SandboxProjectStore();
        var project = store.Create("implicit-sources", retain: false);
        try
        {
            foreach (var (name, text) in files) project.WriteFile(name, text);
            var run = await HeadlessSimulator.RunProjectAsync(project.Path, new HeadlessRunOptions
            {
                EntryPoint = entry, TotalNs = WindowNs, SystemClockMhz = 50, ImplicitSources = implicitSources,
            });
            Assert.True(allowError || run.EngineError is null, $"{what}: the run must not fail: {run.EngineError}");
            return run;
        }
        finally { store.Delete(project.Id); }
    }

    private static void AssertLikeGhdl(HeadlessRunResult run, string what)
    {
        var golden = VcdReader.Parse(Fixture("expected.vcd"));
        var kmila = VcdReader.Parse(run.History.ExportToVcd("uart_probe_tb"));
        var options = CompareOptions.Strict(golden.ByPath.Keys, ignoreT0: false) with
        {
            SampleTimesFs = [.. Enumerable.Range(0, WindowNs + 1).Select(ns => ns * Interpreter.Ir.IrTime.FsPerNs)],
        };
        var diffs = WaveformComparer.Compare(golden, kmila, options);
        Assert.True(diffs.Count > 0 && diffs.All(d => d.Equal),
            $"{what}: every signal of GHDL's dump must hold the same values in Kmila's, each ns of the first {WindowNs} ns:\n{string.Join("\n", diffs.Where(d => !d.Equal).Select(d => d.Describe("GHDL", "Kmila")))}");
    }

    [Fact]
    public async Task The_board_blocks_need_no_copied_files()
    {
        var run = await RunAsync(["uart_probe.vhd", "uart_probe_tb.vhd"], Board, "without the files, kmila_hw carried by the host");
        AssertLikeGhdl(run, "without the files");
        Assert.True(run.Log.Any(l => l.Contains("kmila_hw.vhd of " + Origin, StringComparison.Ordinal)),
            $"the load says it analysed kmila_hw.vhd of {Origin}; its log:\n  {string.Join("\n  ", run.Log)}");
    }

    [Fact]
    public async Task A_project_that_copied_the_files_keeps_its_own()
    {
        var run = await RunAsync(["kmila_hw.vhd", "kmila_hw_models.vhd", "uart_probe.vhd", "uart_probe_tb.vhd"], Board, "with the files copied");
        AssertLikeGhdl(run, "with the files copied");
        Assert.True(run.Log.Count(l => l.StartsWith("[implicit] the project declares", StringComparison.Ordinal)) == 2,
            $"the project declares kmila_hw and the blocks itself: both of its files are used, not the host's; its log:\n  {string.Join("\n  ", run.Log)}");
    }

    [Fact]
    public async Task A_design_that_names_no_block_does_not_get_them()
    {
        const string counter = "library ieee;\nuse ieee.std_logic_1164.all;\nentity blink is end entity;\narchitecture a of blink is\n" +
                               "  signal clk : std_logic := '0';\nbegin\n  clk <= not clk after 5 ns;\nend architecture;\n";
        var run = await RunAsync(new Dictionary<string, string> { ["blink.vhd"] = counter }, "blink", Board, "a design without blocks");
        Assert.True(!run.Log.Any(l => l.StartsWith("[implicit]", StringComparison.Ordinal)),
            $"blink names no unit of kmila_hw: nothing of it is analysed; its log:\n  {string.Join("\n  ", run.Log)}");
    }

    [Fact]
    public async Task An_error_in_a_carried_source_names_its_origin()
    {
        ImplicitSource[] broken = [new("kmila_hw.vhd", "library ieee;\nuse ieee.std_logic_1164.all;\npackage kmila_hw is\n  constant : integer := 1;\nend package;\n", Origin), Board[1]];
        var run = await RunAsync(["uart_probe.vhd", "uart_probe_tb.vhd"], broken, "a broken kmila_hw", allowError: true);
        string said = string.Join("\n", [run.EngineError ?? "", .. run.Notices.Select(d => $"{d.File}:{d.Line}: {d.Message}"), .. run.Log]);
        Assert.True(said.Contains(Origin, StringComparison.Ordinal) && said.Contains("kmila_hw", StringComparison.Ordinal),
            $"what Kmila says about the broken kmila_hw names where it comes from ({Origin}); it said:\n{said}");
    }
}
