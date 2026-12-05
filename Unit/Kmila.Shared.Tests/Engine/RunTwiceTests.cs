using Interpreter.Services;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 D1a: running the same compiled design again starts from the values it was declared
/// with, not from the last run's final values ("Run again" without recompiling): two runs of one
/// <see cref="Interpreter.Ir.IrDesign"/> give the same VCD. Each failure shows both dumps.
/// v3.2.5 D1: each run has its own store — also a Visual Run and a run from the editor's
/// <see cref="ProgramBuilder"/> (one build, two runs).
/// </summary>
public class RunTwiceTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity run_twice is
          port (clk : in std_logic; done_o : out std_logic; count_o : out integer);
        end entity;
        architecture rtl of run_twice is
          signal done : std_logic := '0';
          signal count : integer := 3;
        begin
          process (clk)
            variable steps : integer := 0;
          begin
            if rising_edge(clk) then
              steps := steps + 1;
              count <= count + 1;
              if steps = 2 then
                done <= '1';
              end if;
            end if;
          end process;
          done_o <= done;
          count_o <= count;
        end architecture;
        """;

    private static async Task<string> RunAsync(Interpreter.Ir.IrDesign design)
    {
        var config = StimulusBuilder.BuildConfig(design, portMoments: null, totalNs: 100, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run failed: {runner.Error}");
        var vcd = runner.Engine!.History.ExportToVcd("run_twice");
        // The $date block is the only part that may differ between two runs.
        return string.Join('\n', vcd.Split('\n').SkipWhile(l => !l.StartsWith("$timescale", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_second_run_of_the_same_design_starts_from_the_declared_values()
    {
        var design = TestDesigns.LoadTop(Design, "run_twice");
        string first = await RunAsync(design);
        string second = await RunAsync(design);
        Assert.True(first == second,
            $"the second run of the same design differs from the first (it started from the first run's final values?)\n--- first ---\n{first}\n--- second ---\n{second}");
        int instants = System.Text.RegularExpressions.Regex.Matches(first, @"^#\d+", System.Text.RegularExpressions.RegexOptions.Multiline).Count;
        Assert.True(instants > 1, $"the run should change values after time 0 (instants dumped: {instants}):\n{first}");
    }

    /// <summary>count goes 3, 4, 5, 6, 7 one Visual Run frame (10 ns) apart, then the design stops the run.</summary>
    private const string SelfTimed = """
        use std.env.all;
        entity vr_twice is
          port (count_o : out integer);
        end entity;
        architecture sim of vr_twice is
          signal count : integer := 3;
        begin
          process
          begin
            for i in 1 to 4 loop
              count <= count + 1;
              wait for 10 ns;
            end loop;
            stop;
          end process;
          count_o <= count;
        end architecture;
        """;

    /// <summary>The frames of a Visual Run of <paramref name="design"/> until the design stops it: "tick=count_o" each.</summary>
    private static async Task<string> VisualRunAsync(Interpreter.Ir.IrDesign design)
    {
        using var run = new VisualRunCoordinator(design) { Speed = VisualSpeed.Free };
        string? error = null;
        run.OnError += m => error = m;
        await run.StartAsync();
        var loop = run.WaitForStopAsync();
        bool stopped = await Task.WhenAny(loop, Task.Delay(TimeSpan.FromSeconds(20))) == loop;
        if (!stopped) run.Stop();
        Assert.True(stopped && error is null, $"the Visual Run should end by itself without error; stopped={stopped}, error=\"{error ?? "null"}\", frame {run.CurrentTick}");
        var frames = new List<string>();
        for (ulong tick = run.Frames.OldestTick; tick <= run.Frames.NewestTick; tick++)
            if (run.Frames.TryGetByTick(tick) is { } f)
                frames.Add($"{tick}={f.PortValues.GetValueOrDefault("count_o", "?")}");
        return string.Join(' ', frames);
    }

    [Fact]
    public async Task A_second_visual_run_of_the_same_design_starts_from_the_declared_values()
    {
        var design = TestDesigns.LoadTop(SelfTimed, "vr_twice");
        string first = await VisualRunAsync(design);
        string second = await VisualRunAsync(design);
        Assert.True(first == second && first.Contains("=7", StringComparison.Ordinal),
            $"two Visual Runs of the same design should show the same frames, counting from 3 up to 7\nfirst:  {first}\nsecond: {second}");
    }

    /// <summary>
    /// v3.2.5 D3: the UI reads the ports from a snapshot the loop publishes (never the engine from
    /// another thread), also before the first frame — here a breakpoint at tick 0 holds the run there.
    /// </summary>
    [Fact]
    public async Task Visual_run_shows_the_initial_values_before_the_first_frame()
    {
        using var run = new VisualRunCoordinator(TestDesigns.LoadTop(SelfTimed, "vr_twice")) { Speed = VisualSpeed.Free };
        run.TickBreakpoints.Add(0);
        var hit = new TaskCompletionSource<ulong>();
        run.OnBreakpointHit += t => hit.TrySetResult(t);
        await run.StartAsync();
        bool paused = await Task.WhenAny(hit.Task, Task.Delay(TimeSpan.FromSeconds(20))) == hit.Task;
        string value = run.LatestPortValue("count_o");
        long frames = run.Frames.Count;
        run.Stop();
        await run.WaitForStopAsync();
        Assert.True(paused && frames == 0 && value.Length > 0,
            $"held at tick 0 before any frame, count_o should show its initial value; paused={paused}, frames={frames}, count_o=\"{value}\"");
    }

    [Fact]
    public async Task A_second_run_from_the_editor_build_starts_from_the_declared_values()
    {
        var project = Path.Combine(Path.GetTempPath(), $"kmila_runtwice_{Guid.NewGuid():N}");
        Directory.CreateDirectory(project);
        try
        {
            File.WriteAllText(Path.Combine(project, "run_twice.vhd"), Design);
            using var builder = new ProgramBuilder();
            var file = new ProjectFile { FileName = "run_twice.vhd", Project = new Project { BasePath = project } };
            Assert.True(await builder.BuildAsync(file), "the project should build");
            async Task<string> RunAsync()
            {
                await builder.RunSimulationAsync(portMoments: null, totalNs: 100, fastRun: true);
                Assert.True(builder.LastRunError is null, $"the run failed: {builder.LastRunError}");
                var vcd = builder.SimulationHistory!.ExportToVcd("run_twice");
                return string.Join('\n', vcd.Split('\n').SkipWhile(l => !l.StartsWith("$timescale", StringComparison.Ordinal)));
            }
            string first = await RunAsync();
            string second = await RunAsync();
            Assert.True(first == second,
                $"the editor's second run (same build) differs from the first\n--- first ---\n{first}\n--- second ---\n{second}");
        }
        finally
        {
            try { Directory.Delete(project, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary folder is harmless */ }
        }
    }
}
