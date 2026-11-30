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
    // unconstrained: a body is compiled per shape of its unconstrained formals on the first call
    // with that shape (v3.2.2); v3.2.5 E compiles one body per subprogram and empties this.
    private static readonly HashSet<string> Pending = ["unconstrained"];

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
        return Parser.Services.ParseProfile.CompileCount - atReady;
    }
}
