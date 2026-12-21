using Interpreter.Ir;
using Kmila.Shared.Models;
using Parser.Models;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Models;
using static Parser.Models.Constants;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// v3.2.3 (Fase 2): time is exact in femtoseconds and the engine's one time key
// is SimTime (instant, delta). It replaces tick*1000+delta, where a commit at
// delta 1000 aliased the next tick and a run topped out at ~9.2 s with a 1 fs
// tick. Waveform snapshots stored before (ticks of TickFs fs, or of TimescaleNs
// ns before v3.2.0) still load.
// ─────────────────────────────────────────────────────────────────────────────
public class TimeKeyTests
{
    private const ulong Ns = 1_000_000;

    [Fact]
    public void Moments_order_by_instant_then_delta_however_many_deltas()
    {
        Assert.True(new SimTime(Ns, 1000) < new SimTime(Ns + 1, 0), "expected (new SimTime(Ns, 1000) < new SimTime(Ns + 1, 0)) to hold in TimeKeyTests");
        Assert.True(new SimTime(Ns, 2) > new SimTime(Ns, 1), "expected (new SimTime(Ns, 2) > new SimTime(Ns, 1)) to hold in TimeKeyTests");
        Assert.True(SimTime.Settled(Ns) > new SimTime(Ns, 5000), "expected (SimTime.Settled(Ns) > new SimTime(Ns, 5000)) to hold in TimeKeyTests");
        Assert.True(SimTime.Settled(Ns) < new SimTime(2 * Ns, 0), "expected (SimTime.Settled(Ns) < new SimTime(2 * Ns, 0)) to hold in TimeKeyTests");
    }

    [Fact]
    public void A_commit_at_delta_1000_stays_in_its_instant()
    {
        var s = new IrSignal { Name = "s", Kind = IrObjectKind.Signal, Type = IrTypeKind.Logic, Width = 1 };
        var history = new SignalHistory();
        history.RegisterSignal(s, IrValues.Of("0", IrTypeKind.Logic));
        history.RecordChange(s, new SimTime(10 * Ns, 1000), IrValues.Of("1", IrTypeKind.Logic));
        history.RecordChange(s, new SimTime(11 * Ns, 0), IrValues.Of("0", IrTypeKind.Logic));

        Assert.Equal("1", history.GetValueAtTime(s, SimTime.Settled(10 * Ns))?.ToString());
        Assert.Equal("0", history.GetValueAtTime(s, SimTime.Settled(11 * Ns))?.ToString());
    }

    [Fact]
    public void A_run_longer_than_ten_seconds_keeps_exact_instants()
    {
        // tick*1000+delta in a long overflowed past ~9.2 s of femtoseconds.
        ulong twentySeconds = 20_000_000UL * 1_000_000_000UL;
        var s = new IrSignal { Name = "s", Kind = IrObjectKind.Signal, Type = IrTypeKind.Logic, Width = 1 };
        var history = new SignalHistory();
        history.RegisterSignal(s, IrValues.Of("0", IrTypeKind.Logic));
        history.RecordChange(s, new SimTime(twentySeconds + 1, 0), IrValues.Of("1", IrTypeKind.Logic));

        Assert.Equal("0", history.GetValueAtTime(s, SimTime.Settled(twentySeconds))?.ToString());
        Assert.Equal("1", history.GetValueAtTime(s, SimTime.Settled(twentySeconds + 1))?.ToString());
    }

    [Theory]
    [InlineData("{\"TotalTicks\":21,\"TickFs\":10000000,\"Signals\":[]}", 210UL * 1_000_000)]   // v3.2.0–v3.2.2: ticks of TickFs fs
    [InlineData("{\"TotalTicks\":21,\"TimescaleNs\":10,\"Signals\":[]}", 210UL * 1_000_000)]   // before v3.2.0: ticks of TimescaleNs ns
    [InlineData("{\"TotalFs\":5000000,\"Signals\":[]}", 5UL * 1_000_000)]                     // v3.2.3
    public void Snapshots_stored_before_load_with_their_length_in_fs(string json, ulong totalFs)
    {
        var wf = WaveformData.FromJson(json);
        Assert.NotNull(wf);
        Assert.Equal(totalFs, wf!.TotalFs);
        Assert.Equal(totalFs, WaveformData.FromJson(wf.ToJson())!.TotalFs);
        Assert.DoesNotContain("TickFs", wf.ToJson());
    }
}
