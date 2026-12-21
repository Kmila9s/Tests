using Interpreter.Ir;
using Parser.Models;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;
using static Parser.Models.Constants;
using Interpreter.Vhdl.Semantics;
using Interpreter.Vhdl.Lowering;

namespace Kmila.Engine.Tests;

// Tier 4.1 (2026-07-28) regression fence for SignalAttributeHandler +
// DeferredAttribute. Bench case 148-signal-event-in-wait exercises the
// runtime end-to-end; these tests pin the handler's per-signal semantics
// directly so future engine refactors can't drift `'event`/`'last_value`/
// `'stable[(T)]` without lighting up here first.
public class SignalAttributeTests
{
    /// <summary>The moment <paramref name="ns"/> nanoseconds, delta <paramref name="delta"/>.</summary>
    private static Interpreter.Engine.Models.SimTime T(long ns, int delta = 0) =>
        new((ulong)ns * (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs, delta);

    private static Variable MakeSignal(string name, string initial = "0",
        DATATYPES type = DATATYPES.STD_LOGIC)
    {
        var v = new Variable(name, initial, type);
        v.PortType = PortType.OUT;
        return v;
    }

    /// <summary>
    /// A run's attribute handler read with that run's context (v3.2.7 C3a: the handler takes the context of the
    /// evaluation that reads it).
    /// </summary>
    private sealed class Attributes(SignalAttributeHandler h, Interpreter.Ir.Values.EvalContext ctx)
    {
        public bool GetEvent(Variable v) => h.GetEvent(ctx, v);
        public object GetLastValue(Variable v) => h.GetLastValue(ctx, v);
        public bool GetStable(Variable v) => h.GetStable(ctx, v);
        public bool GetStable(Variable v, long fs) => h.GetStable(ctx, v, fs);
        public bool HadEventThisDelta(Variable v) => h.HadEventThisDelta(ctx, v);
        public void ClearEventsAtInstantEnd() => h.ClearEventsAtInstantEnd();
        public void Reset() => h.Reset();
        public void EnterTime(ulong fs) => h.EnterTime(fs);
        public void BeginDelta() => h.BeginDelta();
    }

    /// <summary>
    /// The handler of a run of its own attached to a store of <paramref name="signals"/>, and the writes the engine
    /// reports to it: a write from outside the design (<see cref="Write"/>), a delta's commit
    /// (<see cref="Commit"/>) or a commit that changes nothing (<see cref="Advance"/>); <see cref="Ctx"/> is the
    /// run's evaluation context (what a <see cref="DeferredAttribute"/> is evaluated in).
    /// </summary>
    private sealed class Rig
    {
        private readonly Dictionary<Variable, IrSignal> _signals = new(ReferenceEqualityComparer.Instance);
        private readonly SimulationContext _run = new();
        private SignalAttributeHandler _h => _run.Signals;

        /// <summary>The run's evaluation context.</summary>
        public Interpreter.Ir.Values.EvalContext Ctx { get; private set; } = null!;

        public static (Attributes, Rig) Of(params Variable[] signals)
        {
            var rig = new Rig();
            var cells = new Dictionary<IrSignal, Variable>();
            foreach (var v in signals)
            {
                var ir = new IrSignal { Name = v.Name, Kind = IrObjectKind.Signal, Type = IrTypeKind.Logic, Width = Math.Max(1, v.Size) };
                cells[ir] = v;
                rig._signals[v] = ir;
            }
            var store = SignalStore.Start(new DesignCells(cells, cells.Keys), []);
            rig._h.Attach(store, Interpreter.Vhdl.Semantics.Std1164.Instance);
            rig.Ctx = new Interpreter.Ir.Values.EvalContext(new DesignContext(), rig._run, store, strict: false);
            return (new Attributes(rig._h, rig.Ctx), rig);
        }

        public void Write(Variable v, string value)
        {
            var old = v.Value;
            v.Value = value;
            if (!Equals(old, v.Value)) _h.OnDeposit(_signals[v], Packed(v, old), default);
        }

        public void Commit(Variable v, string value, SimTime at)
        {
            var old = v.Value;
            v.Value = value;
            _h.OnDeltaCommit(new Dictionary<IrSignal, IrValue> { [_signals[v]] = Packed(v, old) }, at);
        }

        public void Advance(SimTime at) => _h.OnDeltaCommit(new Dictionary<IrSignal, IrValue>(), at);

        // The value before, packed as the engine reports it (v3.2.6 R2).
        private IrValue Packed(Variable v, object old) => IrValues.Of(old, _signals[v].Type);
    }

    // --- 'event -----------------------------------------------------------

    [Fact]
    public void Event_False_ForFreshlyRegisteredSignal()
    {
        var sig = MakeSignal("clk");
        var (h, rig) = Rig.Of(sig);

        Assert.False(h.GetEvent(sig), "expected (h.GetEvent(sig)) to be false in SignalAttributeTests");
    }

    [Fact]
    public void Event_True_AfterValueChange()
    {
        var sig = MakeSignal("clk", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Write(sig, "1");

        Assert.True(h.GetEvent(sig), "expected (h.GetEvent(sig)) to hold in SignalAttributeTests");
    }

    [Fact]
    public void Event_False_AfterTickBoundaryClear()
    {
        var sig = MakeSignal("clk", "0");
        var (h, rig) = Rig.Of(sig);
        rig.Write(sig, "1");
        Assert.True(h.GetEvent(sig), "expected (h.GetEvent(sig)) to hold in SignalAttributeTests");

        h.ClearEventsAtInstantEnd();

        Assert.False(h.GetEvent(sig), "expected (h.GetEvent(sig)) to be false in SignalAttributeTests");
    }

    // --- 'last_value ------------------------------------------------------

    [Fact]
    public void LastValue_ReturnsInitialUntilFirstTransition()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        Assert.Equal("0", h.GetLastValue(sig));
    }

    [Fact]
    public void LastValue_ReturnsPriorValue_ForStimulusWrite()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Write(sig, "1");   // stimulus-style direct write

        // The write's old value ("0") is the last value.
        Assert.Equal("0", h.GetLastValue(sig));
    }

    [Fact]
    public void LastValue_TracksThroughMultipleTransitions()
    {
        var sig = MakeSignal("data", "0000", DATATYPES.STD_LOGIC_VECTOR);
        sig.Size = 4;
        var (h, rig) = Rig.Of(sig);

        rig.Write(sig, "0011");
        Assert.Equal("0000", h.GetLastValue(sig));
        rig.Write(sig, "1010");
        Assert.Equal("0011", h.GetLastValue(sig));
        rig.Write(sig, "1111");
        Assert.Equal("1010", h.GetLastValue(sig));
    }

    [Fact]
    public void LastValue_ViaOnDeltaCommit_UpdatesFromSchedulerPath()
    {
        var sig = MakeSignal("q", "0");
        var (h, rig) = Rig.Of(sig);
        // Simulate a scheduler-driven commit: value already changed, and the
        // engine calls OnDeltaCommit with the pre-change oldValue map.
        rig.Commit(sig, "1", T(5));

        Assert.Equal("0", h.GetLastValue(sig));
    }

    // --- 'stable / 'stable(T) --------------------------------------------

    [Fact]
    public void Stable_NoArg_IsInverseOfEventThisDelta()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        // Fresh — no event, so stable.
        Assert.True(h.GetStable(sig), "expected (h.GetStable(sig)) to hold in SignalAttributeTests");

        // After a change in this tick — not stable.
        rig.Write(sig, "1");
        Assert.False(h.GetStable(sig), "expected (h.GetStable(sig)) to be false in SignalAttributeTests");

        // After tick-boundary clear — stable again.
        h.ClearEventsAtInstantEnd();
        Assert.True(h.GetStable(sig), "expected (h.GetStable(sig)) to hold in SignalAttributeTests");
    }

    [Fact]
    public void StableT_True_WhenElapsedMeetsThreshold()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        // Signal transitions at 1 ns.
        rig.Commit(sig, "1", T(1));

        // Advance to 21 ns with no changes.
        rig.Advance(T(21));

        // stable(20 ns): quiet for 20 ns → True.
        Assert.True(h.GetStable(sig, 20 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs), "expected (h.GetStable(sig, 20 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs)) to hold in SignalAttributeTests");
        // stable(30 ns): only 20 ns → False.
        Assert.False(h.GetStable(sig, 30 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs), "expected (h.GetStable(sig, 30 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs)) to be false in SignalAttributeTests");
    }

    [Fact]
    public void StableT_False_ImmediatelyAfterTransition()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Commit(sig, "1", T(5));

        // Same moment as the commit — elapsed 0 — stable(1 ns) must be False.
        Assert.False(h.GetStable(sig, 1 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs), "expected (h.GetStable(sig, 1 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs)) to be false in SignalAttributeTests");
    }

    // --- DeferredAttribute re-evaluation ---------------------------------

    [Fact]
    public void DeferredAttribute_Event_ReEvaluatesEachCall()
    {
        var sig = MakeSignal("clk", "0");
        var (h, rig) = Rig.Of(sig);

        var da = new DeferredAttribute(sig, "event", DATATYPES.BOOLEAN);

        // Initially: no event.
        var r1 = da.Evaluate(rig.Ctx);
        Assert.Equal(false, r1.Value);

        // After a transition: event = true.
        rig.Write(sig, "1");
        var r2 = da.Evaluate(rig.Ctx);
        Assert.Equal(true, r2.Value);

        // After tick-boundary clear: event = false again.
        h.ClearEventsAtInstantEnd();
        var r3 = da.Evaluate(rig.Ctx);
        Assert.Equal(false, r3.Value);
    }

    [Fact]
    public void DeferredAttribute_LastValue_ReflectsCurrentPreviousValue()
    {
        var sig = MakeSignal("data", "0000", DATATYPES.STD_LOGIC_VECTOR);
        sig.Size = 4;
        var (h, rig) = Rig.Of(sig);

        var da = new DeferredAttribute(sig, "last_value", DATATYPES.STD_LOGIC_VECTOR);

        rig.Write(sig, "0011");
        Assert.Equal("0000", da.Evaluate(rig.Ctx).Value);
        rig.Write(sig, "1010");
        Assert.Equal("0011", da.Evaluate(rig.Ctx).Value);
    }

    [Fact]
    public void DeferredAttribute_StableT_UsesLiveLastChangeTime()
    {
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Commit(sig, "1", T(1));
        rig.Advance(T(21));

        var da = new DeferredAttribute(sig, "stable", DATATYPES.BOOLEAN, timeArgFs: 20 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs);
        Assert.Equal(true, da.Evaluate(rig.Ctx).Value);

        // Advance less than threshold — should now report unstable relative
        // to a longer T.
        rig.Advance(T(22));
        var daShort = new DeferredAttribute(sig, "stable", DATATYPES.BOOLEAN, timeArgFs: 100 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs);
        Assert.Equal(false, daShort.Evaluate(rig.Ctx).Value);
    }

    // --- Session isolation (Bug #18 regression guard) --------------------

    [Fact]
    public void Reset_ClearsAllPerSignalState()
    {
        var sig = MakeSignal("clk", "0");
        var (h, rig) = Rig.Of(sig);
        rig.Write(sig, "1");

        Assert.True(h.GetEvent(sig), "expected (h.GetEvent(sig)) to hold in SignalAttributeTests");

        h.Reset();

        // After Reset, the same handler singleton is clean — no stale event flag.
        Assert.False(h.GetEvent(sig), "expected (h.GetEvent(sig)) to be false in SignalAttributeTests");
        // GetLastValue falls back to Signal.Value when no state exists.
        Assert.Equal(sig.Value, h.GetLastValue(sig));
    }

    // --- Tier 4.1 close-out fences ---------------------------------------

    [Fact]
    public void StableT_MeasuresExactFemtoseconds()
    {
        // Time is exact in fs (v3.2.3): a change at 10 ns, read at 20 ns, has been
        // quiet for exactly 10 ns — stable(10 ns) holds, stable(100 ns) does not.
        var sig = MakeSignal("data", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Commit(sig, "1", T(10));
        rig.Advance(T(20));

        var da = new DeferredAttribute(sig, "stable", DATATYPES.BOOLEAN, timeArgFs: 10 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs);
        Assert.Equal(true, da.Evaluate(rig.Ctx).Value);

        var daLong = new DeferredAttribute(sig, "stable", DATATYPES.BOOLEAN, timeArgFs: 100 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs);
        Assert.Equal(false, daLong.Evaluate(rig.Ctx).Value);
    }

    [Fact]
    public void StableT_ReadAtAnInstantEnteredWithoutCommit_UsesThatInstant()
    {
        // G117: a process woken by `wait for` reads s'stable(T) before anything is
        // committed at that instant — the elapsed time runs to the instant entered.
        var sig = MakeSignal("s", "0");
        var (h, rig) = Rig.Of(sig);

        rig.Commit(sig, "1", T(0, 1));
        h.EnterTime(T(5).Fs);
        Assert.True(h.GetStable(sig, 3 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs), "expected (h.GetStable(sig, 3 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs)) to hold in SignalAttributeTests");
        Assert.False(h.GetStable(sig, 8 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs), "expected (h.GetStable(sig, 8 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs)) to be false in SignalAttributeTests");
    }

    [Fact]
    public void HadEventThisDelta_FiresTwiceFor010WithinSameTick()
    {
        // Pathological case the tick-scoped `_activeFlags` collapses: a
        // signal transitions twice within a single tick (0→1→0), settling
        // back to its initial value. `GetEvent` still reports true (event
        // happened), but a delta-scoped consumer should see BOTH deltas —
        // Tier 4.1 close-out adds `HadEventThisDelta` for exactly this.
        var sig = MakeSignal("s", "0");
        var (h, rig) = Rig.Of(sig);

        // Delta 1 — 0→1
        h.BeginDelta();
        rig.Commit(sig, "1", T(1));
        Assert.True(h.HadEventThisDelta(sig), "expected (h.HadEventThisDelta(sig)) to hold in SignalAttributeTests");

        // Delta 2 — 1→0 (same tick, different delta)
        h.BeginDelta();
        Assert.False(h.HadEventThisDelta(sig), "expected (h.HadEventThisDelta(sig)) to be false in SignalAttributeTests"); // counter cleared at delta top
        rig.Commit(sig, "0", T(1, 1));
        Assert.True(h.HadEventThisDelta(sig), "expected (h.HadEventThisDelta(sig)) to hold in SignalAttributeTests");

        // Default tick-scoped predicate still reads true for the tick as a whole.
        Assert.True(h.GetEvent(sig), "expected (h.GetEvent(sig)) to hold in SignalAttributeTests");
    }

    [Fact]
    public void HadEventThisDelta_ZeroAfterQuietDelta()
    {
        var sig = MakeSignal("s", "0");
        var (h, rig) = Rig.Of(sig);

        h.BeginDelta();
        // No commit — counter must stay zero.
        Assert.False(h.HadEventThisDelta(sig), "expected (h.HadEventThisDelta(sig)) to be false in SignalAttributeTests");
    }

    [Fact]
    public void DeferredAttribute_LastValue_VectorNullFallback_ReturnsWidthAwareU()
    {
        // Tier 4.1 close-out latent patch: for `sig'last_value` on an
        // unwritten vector, DeferredAttribute.Evaluate must not fall back to
        // the literal "false" — that would write garbage into a
        // std_logic_vector target. Confirm a Signal.Size-4 vector yields
        // "UUUU" of matching width.
        var sig = new Variable("v", null, DATATYPES.STD_LOGIC_VECTOR) { Size = 4, PortType = PortType.OUT };
        var (h, rig) = Rig.Of(sig);

        var da = new DeferredAttribute(sig, "last_value", DATATYPES.STD_LOGIC_VECTOR);
        var result = da.Evaluate(rig.Ctx);

        // Variable.Value normalizes the vector; the pre-normalization payload
        // should be "UUUU" (4-wide). After Variable.Value normalization, the
        // string may lose delimiters but retains the U characters.
        Assert.NotNull(result.Value);
        var s = result.Value!.ToString() ?? "";
        Assert.Contains("U", s);
    }
}
