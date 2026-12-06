using Interpreter.Services;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// v3.2.2 (Fase 2, compile once): once a design is elaborated and the engine is
// initialised, simulating it compiles no VHDL text — every expression, time
// expression, case choice and report message was compiled before the run.
// ParseProfile.CompileCount counts each compilation; the run's share must be 0.
//
// Pending is a ratchet: designs that still compile while simulating. It only
// shrinks — a design that stops compiling fails here until it is removed.
// ─────────────────────────────────────────────────────────────────────────────
public class NoCompileDuringSimulationTests
{
    // Empty since v3.2.5 D7: one body per subprogram, compiled before the run (before, a body per shape
    // of the unconstrained formals was compiled on the first call with that shape).
    private static readonly HashSet<string> Pending = [];

    public static TheoryData<string> Designs() =>
        [.. Directory.GetFiles(TestDesigns.FixturePath("CompileOnce"), "*.vhdl")
            .Select(Path.GetFileNameWithoutExtension).Order()];

    [Theory]
    [MemberData(nameof(Designs))]
    public async Task SimulatingCompilesNothing(string name)
    {
        long compiles = await CompilesDuringRunAsync(name, totalNs: 20);
        if (Pending.Contains(name))
            Assert.True(compiles > 0, $"{name} no longer compiles while simulating: remove it from Pending");
        else
            Assert.True(compiles == 0, $"{name}: {compiles} compilation(s) while simulating");
    }

    // Elaborates the design, then counts the compilations between the engine being
    // ready (initialised) and the end of the run.
    private static async Task<long> CompilesDuringRunAsync(string name, long totalNs)
    {
        var design = TestDesigns.LoadTop(TestDesigns.Fixture("CompileOnce", name + ".vhdl"), name);
        var config = StimulusBuilder.BuildConfig(design, portMoments: null, totalNs: totalNs, systemClockMhz: 50);
        long atReady = -1;
        using var runner = new SimulationRunner();
        runner.OnEngineReady += _ => atReady = Parser.Services.ParseProfile.CompileCount;
        await runner.RunAsync(config);
        Assert.Null(runner.Error);
        Assert.True(atReady >= 0, "the engine never became ready");
        // The run counts in its design's load (v3.2.7 C1): read the count there, as OnEngineReady did.
        using var load = config.Design.Context.Enter();
        long total = Parser.Services.ParseProfile.CompileCount;
        Assert.True(total > 0, $"{name}: the count read in the design's load is 0, but its load compiled its expressions: the count is read in the wrong context and the guard proves nothing");
        return total - atReady;
    }
}
