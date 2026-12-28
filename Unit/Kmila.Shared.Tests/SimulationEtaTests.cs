using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

// Guards the run-time ETA (SimulationParameters.RemainingSeconds): it must gate
// early (no wild number in the first moments), estimate from the observed rate,
// hit 0 at completion, and clear when the run ends. Timing bounds are loose on
// purpose. The run's clock is a manual one (2026-12-25, user decision): the test
// advances it 400 ms instead of waiting 400 ms, so a loaded machine cannot stretch
// the elapsed time past the bounds (it failed once that way under load).
public class SimulationEtaTests
{
    /// <summary>A clock that moves only when the test advances it.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    [Fact]
    public void RemainingSeconds_GatesEarly_ThenEstimatesFromRate()
    {
        var clock = new ManualClock();
        var sim = new SimulationParameters(clock);
        sim.BeginRun(projectId: 1);
        sim.SetState(SimState.Running);

        // <1% done → not estimable yet.
        sim.SetProgress(0.4);
        Assert.Null(sim.RemainingSeconds);

        // ~20% after ~0.4s → rate ~50%/s → ~1.6s remaining. Loose bounds.
        clock.Advance(TimeSpan.FromMilliseconds(400));
        sim.SetProgress(20);
        Assert.NotNull(sim.RemainingSeconds);
        Assert.InRange(sim.RemainingSeconds!.Value, 0.4, 8.0);

        // Completion pins it to zero.
        sim.SetProgress(100);
        Assert.Equal(0, sim.RemainingSeconds);

        // Ending the run clears the estimate.
        sim.EndRun();
        Assert.Null(sim.RemainingSeconds);
    }

    [Fact]
    public void ElapsedSeconds_NullWhenIdle()
    {
        var sim = new SimulationParameters();
        Assert.Null(sim.ElapsedSeconds); // no run started
    }
}
