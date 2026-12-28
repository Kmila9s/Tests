#if KMILA_HAS_HARDWARE
using Kmila.Board;
using Kmila.CLI.Simulation;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Board;
using Kmila.TestKit.Reference;
using Kmila.TestKit.Runners;
using Kmila.Shared.Services.Vcd;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-G2 (P21): the board in the App over KmilaHardware's library (the sibling repository, main). The maps and designs
/// are KmilaHardware's own (maps/, conformance/kvfpga/blocks/), read verbatim.
/// </summary>
public sealed class BoardServiceTests : IDisposable
{
    private static readonly string Hardware = FindHardware();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kmila-board-" + Guid.NewGuid().ToString("N"));
    private readonly BoardService _board = new();

    public BoardServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _board.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { /* best effort: a temp folder the OS cleans */ }
    }

    private static string FindHardware()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "KmilaHardware");
            if (Directory.Exists(Path.Combine(candidate, "maps"))) return candidate;
        }
        throw new InvalidOperationException($"KmilaHardware (the sibling repository) was not found above {AppContext.BaseDirectory}.");
    }

    private string WriteLibrary() =>
        string.Join("|", _board.Library().Select(f =>
        {
            string path = Path.Combine(_dir, f.FileName);
            File.WriteAllText(path, f.Text);
            return path;
        }));

    private BoardDesign UartProbe()
    {
        var library = WriteLibrary().Split('|');
        string top = Path.Combine(Hardware, "conformance", "kvfpga", "blocks", "uart_probe.vhd");
        using var loaded = DesignLoader.Load(top, library, "uart_probe", elaborate: false);  // the unit as written: its instances
        return BoardDesign.Of(loaded.Top.Name, loaded.Top.Design);
    }

    [Fact]
    public void The_catalog_has_the_verified_esp32()
    {
        var esp32 = _board.Boards().FirstOrDefault(b => b.Id == "esp32-devkitc");
        Assert.True(esp32 is { Verified: true, Pins.Count: > 0 },
            $"the catalog copied next to Kmila.Board should have esp32-devkitc, verified, with its pins; boards: {string.Join(", ", _board.Boards().Select(b => b.Id))}");
    }

    [Fact]
    public void The_library_is_the_package_and_its_models()
    {
        var files = _board.Library();
        Assert.True(files.Select(f => f.FileName).SequenceEqual(["kmila_hw.vhd", "kmila_hw_models.vhd"]),
            $"the blocks library should be kmila_hw.vhd then kmila_hw_models.vhd; got {string.Join(", ", files.Select(f => f.FileName))}");
        Assert.True(files.All(f => f.Text.Contains("kmila_uart", StringComparison.Ordinal)),
            "both files should declare kmila_uart (the package as a component, the models as an entity)");
    }

    [Fact]
    public void The_uart_probe_map_fits_the_design_kmila_elaborates()
    {
        string map = Path.Combine(Hardware, "maps", "uart-probe-fpga-esp32.json");
        var check = _board.CheckMap(map, UartProbe());
        Assert.True(check.Ok, $"{map} should drive esp32-devkitc with uart_probe as Kmila elaborates it; problems:\n{string.Join("\n", check.Problems)}");
        Assert.Equal("esp32-devkitc", check.Board);
    }

    [Fact]
    public void A_block_on_a_pin_the_board_does_not_allow_is_a_problem_that_names_it()
    {
        string map = Path.Combine(_dir, "bad.json");
        File.WriteAllText(map, """
            { "board": "esp32-devkitc", "bindings": [], "clock": { "port": "clk", "source": "timer", "hz": 1000 },
              "blocks": { "u_uart": { "tx": "GPIO6", "rx": "GPIO4" } } }
            """);
        var check = _board.CheckMap(map, UartProbe());
        Assert.True(check.Problems.Any(p => p.Contains("GPIO6", StringComparison.Ordinal) && p.Contains("u_uart", StringComparison.Ordinal)),
            $"a UART tx on GPIO6 (the flash's pin) should be refused naming the pin and the block; problems:\n{string.Join("\n", check.Problems)}");
    }

    [Fact]
    public void An_unreadable_map_is_one_problem_with_its_path()
    {
        string map = Path.Combine(_dir, "broken.json");
        File.WriteAllText(map, "{ \"board\": ");
        var check = _board.CheckMap(map, new BoardDesign("t", [], []));
        Assert.True(check is { Board: null, Problems.Count: 1 } && check.Problems[0].Contains(map, StringComparison.Ordinal),
            $"a broken map should give one problem naming {map}; got board={check.Board}, problems:\n{string.Join("\n", check.Problems)}");
    }

    [Fact]
    public async Task Without_a_board_the_fpga_calls_say_to_connect_one()
    {
        var e = await Assert.ThrowsAsync<BoardHostException>(() => _board.StatusAsync());
        Assert.True(e.Message.Contains("No board is connected", StringComparison.Ordinal),
            $"the status without a connection should say to connect a board; got: {e.Message}");
        Assert.Null(_board.Connection);
    }

    [Fact]
    public void A_file_that_is_not_a_kbit_is_refused_by_the_core_with_its_name()
    {
        var e = Assert.Throws<BoardHostException>(() => _board.WatchableSignals([1, 2, 3, 4], "nada.kbit"));
        Assert.True(e.Message.Contains("nada.kbit", StringComparison.Ordinal),
            $"reading bytes that are not a .kbit should be refused naming the file; got: {e.Message}");
    }

    [Fact]
    public async Task Uart_probe_with_the_blocks_models_simulates_in_Kmila_as_in_GHDL()
    {
        // P21.1: the board's blocks added to a project as units of work (kmila_hw.vhd + kmila_hw_models.vhd) simulate in
        // Kmila; the author's bench (conformance/kvfpga/blocks/tb) verbatim, every top-level signal compared with GHDL's.
        var ghdl = new GhdlReferenceSimulator();
        var (installed, version) = await ghdl.VersionAsync();
        Assert.True(installed, $"GHDL is required by this test (the reference simulator; Tests/run-all.sh needs GHDL 6): {version}");
        string blocks = Path.Combine(Hardware, "conformance", "kvfpga", "blocks");
        string[] sources = [.. WriteLibrary().Split('|'), Path.Combine(blocks, "uart_probe.vhd"), Path.Combine(blocks, "tb", "uart_probe_tb.vhd")];

        var golden = await ghdl.RunAsync(new ReferenceRequest(sources, "uart_probe_tb", 11_000));
        Assert.True(golden.Ok && golden.Vcd is not null, $"GHDL should run uart_probe_tb with the models; exit={golden.ExitCode}\n{golden.LogTail}");

        var kmila = await new InProcessKmilaRunner().SimulateAsync(
            [.. sources.Select(p => new SourceFile(Path.GetFileName(p), File.ReadAllText(p)))],
            new SimulateRequest { EntryPoint = "uart_probe_tb", Duration = 11_000, TimeScale = "ns", Strict = true });
        Assert.True(kmila.Error is null, $"Kmila should simulate uart_probe_tb with the models; error: {kmila.Error}");

        var gold = VcdReader.Parse(golden.Vcd!);
        var diff = WaveformComparer.Compare(gold, VcdReader.Parse(kmila.Vcd), CompareOptions.Strict(gold.TopLevelNames, ignoreT0: false));
        var different = diff.Where(d => !d.Equal).ToList();
        Assert.True(different.Count == 0,
            $"uart_probe_tb's signals should be equal in Kmila and GHDL; {different.Count} differ:\n{string.Join("\n", different.Select(d => d.ToString()))}");
    }
}
#endif
