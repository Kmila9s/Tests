using Interpreter.Ir;
using Interpreter.Services;
using Kmila.Engine.Tests;
using Xunit;

namespace Interpreter.Tests;

/// <summary>
/// v3.2.4 B: the end of the run requested by the design (<c>std.env.stop</c>/<c>finish</c>,
/// <c>severity failure</c>) is a result of the engine, not an exception. The step stops where
/// it was requested, <see cref="DeltaCycleEngine.EndRequest"/> says how and when, the instant
/// of the end leaves the history (GHDL never dumps it, G123) and every later step does nothing.
/// The waveforms themselves are compared against GHDL by the fixture cases
/// (<c>Kmila.Shared.Tests/Fixtures/Cases/gaps/end-*</c>, <c>g123-*</c>).
/// </summary>
public class SimulationEndTests
{
    /// <summary>
    /// n counts 1, 2, 3… every ns; m follows n one delta later; the run ends in the delta that
    /// sees m = 3 (at 2 ns), with <paramref name="ending"/> as the ending statement.
    /// </summary>
    private static string Design(string ending) => $"""
        use std.env.all;
        entity ends is
        end entity;
        architecture sim of ends is
          signal n : integer := 0;
          signal m : integer := 0;
        begin
          process
          begin
            for i in 1 to 5 loop
              n <= i;
              wait for 1 ns;
            end loop;
            wait;
          end process;

          m <= n;

          process
          begin
            wait until m = 3;
            {ending}
          end process;
        end architecture;
        """;

    private const ulong Ns = 1_000_000;

    /// <summary>The design lowered and initialized, its signals by name, run up to <paramref name="lastFs"/> instant by instant.</summary>
    private static async Task<(DeltaCycleEngine Engine, Func<string, IrSignal> Signal)> RunTo(string vhdl, ulong lastFs)
    {
        var unit = EngineFixture.AnalyzeSource(vhdl);
        unit.ThrowIfFailed();
        var design = unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
        var engine = new DeltaCycleEngine();
        engine.Initialize(design);
        for (ulong t = 0; t <= lastFs; t += Ns)
        {
            engine.AdvanceTime(t);
            await engine.RunTimeStepAsync();
        }
        return (engine, name => design.Objects.Single(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData("stop;", false, "simulation stopped")]
    [InlineData("finish;", false, "simulation finished")]
    [InlineData("report \"m reached 3\" severity failure;", true, "m reached 3")]
    public async Task The_end_is_reported_with_its_instant_and_kind(string ending, bool failed, string message)
    {
        var run = await RunTo(Design(ending), 2 * Ns);
        using var engine = run.Engine;
        var end = engine.EndRequest;
        Assert.True(end is not null, $"'{ending}' in the delta that sees m = 3 (2 ns) must end the run; EndRequest is null");
        Assert.True((end!.Failed, end.Message, end.AtFs) == (failed, message, 2 * Ns),
            $"'{ending}': expected (failed {failed}, \"{message}\", at {2 * Ns} fs); got (failed {end.Failed}, \"{end.Message}\", at {end.AtFs} fs)");
        string? error = end.FailureMessage?.Format("end.vhdl");
        Assert.True(failed ? error == "end.vhdl:22:@2ns:(report failure): m reached 3" : error is null,
            $"'{ending}': the error must say where, when and what, as GHDL (\"end.vhdl:22:@2ns:(report failure): m reached 3\") only for a failure; got {error ?? "null"}");
    }

    [Fact]
    public async Task The_instant_of_the_end_leaves_the_history_and_later_steps_do_nothing()
    {
        var run = await RunTo(Design("stop;"), 2 * Ns);
        using var engine = run.Engine;
        var signal = run.Signal;
        var end = engine.EndRequest;
        Assert.True(end is not null, "stop at 2 ns must end the run; EndRequest is null");

        // G123: GHDL dumps an instant once its deltas are done, so nothing of 2 ns is kept —
        // n = 3 (delta 1) and m = 3 (delta 2) both committed before the stop.
        foreach (var name in new[] { "n", "m" })
        {
            var at2 = engine.History.RawHistory[signal(name)].Where(s => s.Time.Fs == 2 * Ns).ToList();
            Assert.True(at2.Count == 0,
                $"{name}: no sample of the instant of the end (2 ns) may remain; found {string.Join(", ", at2.Select(s => $"{s.Value} at delta {s.Time.Delta}"))}");
        }

        // A later step is a no-op: the counter would write n = 4 at 3 ns.
        var n = signal("n");
        object? before = engine.Read(n);
        int samples = engine.History.TotalSamples;
        engine.AdvanceTime(3 * Ns);
        await engine.RunTimeStepAsync();
        Assert.True(ReferenceEquals(end, engine.EndRequest), $"a step after the end must keep its EndRequest; it became {engine.EndRequest}");
        Assert.True(Equals(before, engine.Read(n)) && samples == engine.History.TotalSamples,
            $"a step after the end must do nothing: n was {before}, now {engine.Read(n)}; samples were {samples}, now {engine.History.TotalSamples}");
    }
}
