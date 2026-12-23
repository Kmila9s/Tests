using Kmila.Mcp;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-F2: Kmila as an MCP server for agents (<c>kmila-mcp</c>, stdio). The tools give what the CLI gives (check,
/// sim, fit) as data, fail with a located reason (rule 25), and the server's standard output carries only the
/// protocol (the engine's chatter goes to standard error).
/// </summary>
public sealed class McpServerTests : IDisposable
{
    private const string Counter = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity counter is
            port (
                clk   : in  std_logic;
                n_rst : in  std_logic;
                cout  : out std_logic_vector(7 downto 0)
            );
        end counter;
        architecture rtl of counter is
            signal cnt : unsigned(7 downto 0) := (others => '0');
        begin
            process(clk, n_rst)
            begin
                if n_rst = '0' then
                    cnt <= (others => '0');
                elsif rising_edge(clk) then
                    cnt <= cnt + 1;
                end if;
            end process;
            cout <= std_logic_vector(cnt);
        end rtl;
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"kmila_mcp_{Guid.NewGuid():N}");
    private readonly string _counter;

    public McpServerTests()
    {
        Directory.CreateDirectory(_dir);
        _counter = Path.Combine(_dir, "counter.vhd");
        File.WriteAllText(_counter, Counter);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[McpServerTests] temp folder {_dir} left behind: {ex.Message}"); }
    }

    [Fact]
    public async Task Check_reports_a_located_error_as_kmila_check_does()
    {
        var broken = Path.Combine(_dir, "broken.vhd");
        File.WriteAllText(broken, "entity broken is\n  port ( a : in bit\nend;\n");
        var result = await DesignTools.Check([broken]);
        Assert.True(result is { Ok: false, Errors: 1 } && result.Diagnostics is [{ Line: 3, Column: 1, Code: "GHDL-MISSING-PARENTHESIS" }],
            $"expected one GHDL-MISSING-PARENTHESIS error at 3:1; got {string.Join(" | ", result.Diagnostics.Select(d => d.Text))}");
        Assert.StartsWith("broken.vhd:3:1: error [GHDL-MISSING-PARENTHESIS]", result.Diagnostics[0].Text);
    }

    [Fact]
    public async Task Simulate_drives_clocks_and_stimuli_and_checks_assertions()
    {
        var run = await SimulationTools.Simulate(_counter, duration: "200ns", clocks: ["clk:10ns"],
            stimuli: ["n_rst@0ns=0", "n_rst@25ns=1"], assertions: ["cout@100ns=0x8", "cout@100ns=0x7"]);
        Assert.True(run.EngineError is null, $"the run should end cleanly: {run.EngineError}");
        Assert.True(run.Assertions is [{ Passed: true }, { Passed: false, Actual: "0x08" }],
            $"cout is 8 at 100 ns (released at 25 ns, a rising edge every 10 ns): {string.Join(", ", run.Assertions)}");
        Assert.False(run.Ok, "a failed assertion makes the run not ok");
    }

    [Fact]
    public async Task Signal_values_read_a_window_of_the_same_run()
    {
        var values = await SimulationTools.SignalValuesOf("cout", _counter, from: "20ns", to: "60ns", duration: "200ns",
            clocks: ["clk:10ns"], stimuli: ["n_rst@0ns=0", "n_rst@25ns=1"]);
        Assert.True(values.ValueAtStart == "0x00" && values.Changes.Select(c => (c.TimeNs, c.Value)).SequenceEqual(
                [(25d, "0x01"), (35d, "0x02"), (45d, "0x03"), (55d, "0x04")]),
            $"expected 0x00 at 20 ns then 1–4 at 25/35/45/55 ns; got {values.ValueAtStart} then {string.Join(", ", values.Changes)}");
    }

    [Fact]
    public async Task Resources_count_the_counters_flip_flops()
    {
        var res = await DesignTools.Resources(_counter);
        var ff = res.Rows.SingleOrDefault(r => r.Resource == "FlipFlops");
        Assert.True(res.Entity == "counter" && ff is { Used: 8 }, $"an 8-bit counter takes 8 flip-flops; got {string.Join(", ", res.Rows)}");
    }

    [Fact]
    public async Task Errors_say_what_is_wrong_and_what_there_is()
    {
        var missing = await Assert.ThrowsAsync<McpException>(() => DesignTools.Check([Path.Combine(_dir, "nope.vhd")]));
        Assert.Contains("file not found", missing.Message);
        Assert.Contains("nope.vhd", missing.Message);

        var signal = await Assert.ThrowsAsync<McpException>(() => SimulationTools.SignalValuesOf("count", _counter, duration: "50ns"));
        Assert.True(signal.Message.Contains("no signal 'count'") && signal.Message.Contains("cout"),
            $"an unknown signal should be named with the ones the run has; got: {signal.Message}");

        var fpga = await Assert.ThrowsAsync<McpException>(() => DesignTools.Resources(_counter, fpga: "nosuch"));
        Assert.Contains("kmila_list_fpgas", fpga.Message);
    }

    [Fact]
    public async Task Over_stdio_the_server_lists_its_tools_and_answers()
    {
        string server = Path.Combine(AppContext.BaseDirectory, "kmila-mcp.dll");
        Assert.True(File.Exists(server), $"the server is built next to the tests: {server}");
        var stderr = new List<string>();
        await using var client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "kmila",
            Command = "dotnet",
            Arguments = [server],
            WorkingDirectory = _dir,
            StandardErrorLines = line => { lock (stderr) stderr.Add(line); },
        }));
        var tools = (await client.ListToolsAsync()).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
        List<string> expected = ["kmila_check", "kmila_list_designs", "kmila_list_fpgas", "kmila_resources", "kmila_signal_values", "kmila_simulate"];
#if KMILA_HAS_HARDWARE
        // UI2-G2 (P21): with KmilaHardware beside the App, the server also has the board's tools.
        expected.AddRange(["kmila_board_connect", "kmila_board_disconnect", "kmila_board_find", "kmila_board_list", "kmila_fpga_library",
            "kmila_fpga_load", "kmila_fpga_run", "kmila_fpga_status", "kmila_fpga_stop", "kmila_fpga_watch", "kmila_pinmap_check"]);
#endif
        Assert.Equal(expected.Order(StringComparer.Ordinal), tools);

        // A run writes engine chatter: it must reach standard error, never the protocol stream.
        var call = await client.CallToolAsync("kmila_simulate", new Dictionary<string, object?>
        {
            ["topFile"] = "counter.vhd", ["duration"] = "100ns", ["clocks"] = new[] { "clk:10ns" },
        });
        var text = string.Concat(call.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Assert.True(call.IsError != true && text.Contains("\"entity\":\"counter\""),
            $"the run over stdio should answer with its summary; got IsError={call.IsError}: {text}\nserver stderr:\n{string.Join('\n', stderr)}");
    }
}
