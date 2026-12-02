using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Tests.Errors;

/// <summary>
/// G34/G35 (v3.1.0): an engine abort mid-run is reported to every head
/// instead of looking like a successful, empty waveform.
/// </summary>
public class EngineErrorReportingTests
{
    // A zero-delay combinational loop: GHDL stops it too (delta limit). It is a
    // genuine run-time error, so it stays one after every later engine fix.
    private const string Oscillator = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity osc is
          port (a : in std_logic; y : out std_logic);
        end entity osc;
        architecture rtl of osc is
          signal s : std_logic := '0';
        begin
          s <= not s;
          y <= s and a;
        end architecture rtl;
        """;

    /// <summary>Runs <paramref name="vhdl"/> through the simulate API in a throw-away sandbox under the temp folder.</summary>
    private static async Task<SimulateResponse> SimulateAsync(string vhdl)
    {
        var root = Directory.CreateTempSubdirectory("kmila-api-").FullName;
        try
        {
            var store = new SandboxProjectStore(root);
            var project = store.Create("engine-error", retain: false);
            project.WriteFile("design.vhdl", vhdl);
            return await new HeadlessSimulator(store).RunAsync(new SimulateRequest
            {
                ProjectId = project.Id, Duration = 20, TimeScale = "NS",
            });
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task An_aborted_run_returns_the_engine_error_with_the_partial_waveform()
    {
        var response = await SimulateAsync(Oscillator);
        Assert.Contains("Delta cycle limit", response.Error);
        Assert.Contains(response.Log, l => l.StartsWith("[engine]"));
        Assert.StartsWith("$date", response.Vcd);
    }

    [Fact]
    public async Task A_delta_loop_names_the_signals_that_keep_changing_and_when()
    {
        var response = await SimulateAsync(Oscillator);
        Assert.True(response.Error?.Contains("still change every delta") == true && response.Error.Contains(":(error):") && response.Error.Contains("design.vhdl"),
            $"s <= not s: the delta-limit error should say which signals keep changing (s) and when; got: {response.Error}");
    }

    [Fact]
    public async Task A_completed_run_has_no_error()
    {
        var response = await SimulateAsync(TestDesigns.AndGate);
        Assert.Null(response.Error);
    }

    [Fact]
    public async Task A_design_with_nothing_to_run_is_a_422_with_its_line()
    {
        var root = Directory.CreateTempSubdirectory("kmila-api-").FullName;
        try
        {
            var store = new SandboxProjectStore(root);
            var project = store.Create("syntax-error", retain: false);
            // Rule 26 (v3.2.5 I5): text with no meaning no longer stops a run (x <= a with no x runs
            // and reports it); a design with nothing to run still does: an architecture of no entity.
            project.WriteFile("design.vhdl", "library ieee;\nuse ieee.std_logic_1164.all;\n\n\n\narchitecture rtl of missing is\nbegin\nend architecture;\n");
            var response = await SimulationApiHandlers.SimulateAsync(new SimulateRequest { ProjectId = project.Id, Duration = 10, TimeScale = "NS" },
                new HeadlessSimulator(store), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            var error = System.Text.Json.JsonSerializer.Deserialize<ApiError>(response.Body);
            Assert.True(response.StatusCode == 422 && error is { Error: "design_error", Line: 6 },
                $"an architecture of no entity (line 6): expected 422 design_error at line 6 (as kmila check), got {response.StatusCode} {error?.Error} line {error?.Line}: {error?.Detail}");
            Assert.True(error!.Detail!.Contains("entity \"missing\" not found"), $"the detail should say what is wrong; got {error.Detail}");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_missing_project_names_the_id_it_looked_for()
    {
        var root = Directory.CreateTempSubdirectory("kmila-api-").FullName;
        try
        {
            var response = SimulationApiHandlers.DeleteProject("no-such-id", new SandboxProjectStore(root));
            var error = System.Text.Json.JsonSerializer.Deserialize<ApiError>(response.Body);
            Assert.True(response.StatusCode == 404 && error?.Detail?.Contains("no-such-id") == true,
                $"expected 404 naming the id \"no-such-id\"; got {response.StatusCode}: {error?.Detail}");
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
