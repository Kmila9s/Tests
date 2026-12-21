using Kmila.Engine.Tests;
using Kmila.Frontend;
using Parser.Models;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;
using static Parser.Models.Constants;

namespace Interpreter.Tests;

/// <summary>
/// Unit tests for the DeltaCycleEngine to verify proper VHDL delta cycle semantics.
/// </summary>
public class DeltaCycleEngineTests
{
    /// <summary>
    /// An engine initialised with the design <paramref name="vhdl"/> (through the front-end and
    /// its IR), and a lookup of the objects that hold its signals' values.
    /// </summary>
    private static (DeltaCycleEngine Engine, Func<string, Reading> Cell, Func<string, Interpreter.Ir.IrSignal> Signal) Engine(string vhdl)
    {
        var unit = EngineFixture.AnalyzeSource(vhdl);
        unit.ThrowIfFailed();
        var ir = unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
        var engine = new DeltaCycleEngine();
        engine.Initialize(ir);
        Interpreter.Ir.IrSignal Signal(string name) => ir.Objects.Single(o => o.Name == name);
        return (engine, name => new Reading(() => engine.Read(Signal(name))), Signal);
    }

    /// <summary>A signal's current value read from the engine (v3.2.5 D9: the parsed objects hold no run's values).</summary>
    private sealed record Reading(Func<Interpreter.Ir.IrValue> Read)
    {
        public object Value => Read().ToString();
    }

    /// <summary>A logic value (one character) or vector for a hand-built history.</summary>
    private static Interpreter.Ir.IrValue V(string bits) =>
        Interpreter.Ir.IrValues.Of(bits, bits.Length == 1 ? Interpreter.Ir.IrTypeKind.Logic : Interpreter.Ir.IrTypeKind.LogicVector);

    /// <summary>A signal of the IR for a hand-built history.</summary>
    private static Interpreter.Ir.IrSignal Sig(string name, int width) =>
        new() { Name = name, Kind = Interpreter.Ir.IrObjectKind.Signal, Type = width > 1 ? Interpreter.Ir.IrTypeKind.LogicVector : Interpreter.Ir.IrTypeKind.Logic, Width = width };

    /// <summary>
    /// Concurrent <c>a &lt;= b; b &lt;= a;</c> is a combinational loop: each
    /// delta both signals change and re-trigger each other, so the design never
    /// settles. GHDL stops it at tick 0 ("simulation stopped @0ms by
    /// --stop-delta=5000"); Kmila must likewise report the delta-cycle limit
    /// instead of pretending the pair swapped once. (A one-shot swap only
    /// happens inside a clocked process — covered by the fixture case
    /// Kmila.Shared.Tests/Fixtures/Cases/delta/delta-swap, against GHDL.)
    /// </summary>
    public static async Task<bool> TestDeltaSwapBehavior()
    {
        Console.WriteLine("=== Test: Concurrent swap is a combinational loop ===");

        var (engine, cells, irOf) = Engine("""
            library ieee; use ieee.std_logic_1164.all;
            entity swap is end entity;
            architecture a of swap is
              signal a : std_logic := '0';
              signal b : std_logic := '1';
            begin
              a <= b;
              b <= a;
            end architecture;
            """);
        var (signalA, signalB) = (cells("a"), cells("b"));

        try
        {
            await engine.RunTimeStepAsync();
            Console.WriteLine($"FAIL: loop settled at a={signalA.Value}, b={signalB.Value}; GHDL never settles");
            return false;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Delta cycle limit"))
        {
            Console.WriteLine($"PASS: combinational loop detected ({ex.Message})");
            return true;
        }
    }

    /// <summary>
    /// Concurrent rotation <c>a &lt;= b; b &lt;= c; c &lt;= a;</c> with three
    /// distinct values never settles (every delta all three change), like the
    /// two-signal swap. GHDL stops it at tick 0 by --stop-delta; Kmila must
    /// report the delta-cycle limit.
    /// </summary>
    public static async Task<bool> TestDeltaChainAssignment()
    {
        Console.WriteLine("\n=== Test: Concurrent rotation is a combinational loop ===");

        var (engine, cells, irOf) = Engine("""
            library ieee; use ieee.std_logic_1164.all;
            entity rotate is end entity;
            architecture a of rotate is
              signal a : std_logic_vector(1 downto 0) := "00";
              signal b : std_logic_vector(1 downto 0) := "01";
              signal c : std_logic_vector(1 downto 0) := "10";
            begin
              a <= b;
              b <= c;
              c <= a;
            end architecture;
            """);
        var (signalA, signalB, signalC) = (cells("a"), cells("b"), cells("c"));

        try
        {
            await engine.RunTimeStepAsync();
            Console.WriteLine($"FAIL: loop settled at a={signalA.Value}, b={signalB.Value}, c={signalC.Value}; GHDL never settles");
            return false;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Delta cycle limit"))
        {
            Console.WriteLine($"PASS: combinational loop detected ({ex.Message})");
            return true;
        }
    }

    /// <summary>
    /// Tests that the signal scheduler properly schedules updates.
    /// </summary>
    public static bool TestSignalScheduler()
    {
        Console.WriteLine("\n=== Test: Signal Scheduler ===");

        SignalScheduler scheduler = new();

        Variable signal1 = new("sig1", "0", DATATYPES.STD_LOGIC) { PortType = PortType.INOUT };
        Variable signal2 = new("sig2", "0", DATATYPES.STD_LOGIC) { PortType = PortType.INOUT };
        // v3.3.1 D: the scheduler writes a run's cells; the values are read from the run.
        var (_, store, ir) = EngineFixture.Run(scheduler, new Interpreter.Vhdl.Analysis.DesignContext(), signal1, signal2);
        string Value(Variable v) => store.Read(ir[v]).ToString();

        // Schedule updates
        scheduler.Schedule(ir[signal1], "1");
        scheduler.Schedule(ir[signal2], "1");

        Console.WriteLine($"Before apply: sig1 = {Value(signal1)}, sig2 = {Value(signal2)}");
        Console.WriteLine($"Pending updates: {scheduler.PendingCount}");

        // Apply updates
        var changed = scheduler.ApplyCurrentUpdates();

        Console.WriteLine($"After apply: sig1 = {Value(signal1)}, sig2 = {Value(signal2)}");
        Console.WriteLine($"Changed signals: {changed.Count}");

        bool sig1Correct = Value(signal1) == "1";
        bool sig2Correct = Value(signal2) == "1";
        bool changedCorrect = changed.Count == 2;

        if (sig1Correct && sig2Correct && changedCorrect)
        {
            Console.WriteLine("PASS: Signal scheduler works correctly!");
            return true;
        }
        else
        {
            Console.WriteLine("FAIL: Signal scheduler test failed");
            return false;
        }
    }

    /// <summary>
    /// Tests that an assignment given a scheduler evaluates at once but schedules the write.
    /// </summary>
    public static bool TestScheduledOperation()
    {
        Console.WriteLine("\n=== Test: Scheduled Operation ===");

        SignalScheduler scheduler = new();

        Variable result = new("result", "0000", DATATYPES.STD_LOGIC_VECTOR) { PortType = PortType.OUT, Size = 4 };
        Variable input1 = new("input1", "0101", DATATYPES.STD_LOGIC_VECTOR) { PortType = PortType.IN, Size = 4 };

        var signals = EngineFixture.Scope(result, input1);

        // Create operation: result <= input1
        Operation op = new("result <= input1", signals);
        // v3.3.1 D: the scheduler writes a run's cells; the values are read from the run.
        var (ctx, store, ir) = EngineFixture.Run(scheduler, signals.Design, result, input1);
        string Value(Variable v) => store.Read(ir[v]).ToString();

        Console.WriteLine($"Before: result = {Value(result)}, input1 = {Value(input1)}");

        // The assignment through the scheduler
        Interpreter.Vhdl.Lowering.VhdlAssignments.Lower(op).Run(ctx, scheduler);

        Console.WriteLine($"After execute (before apply): result = {Value(result)}");
        Console.WriteLine($"Pending updates: {scheduler.PendingCount}");

        // Result should NOT have changed yet (still scheduled)
        bool notChangedYet = Value(result) == "0000";
        bool hasPending = scheduler.PendingCount == 1;

        // Now apply
        scheduler.ApplyCurrentUpdates();

        Console.WriteLine($"After apply: result = {Value(result)}");

        bool changedCorrectly = Value(result) == "0101";

        if (notChangedYet && hasPending && changedCorrectly)
        {
            Console.WriteLine("PASS: Scheduled operation works correctly!");
            return true;
        }
        else
        {
            Console.WriteLine($"FAIL: notChangedYet={notChangedYet}, hasPending={hasPending}, changedCorrectly={changedCorrectly}");
            return false;
        }
    }

    /// <summary>
    /// Tests signal history recording during delta cycle simulation.
    /// </summary>
    public static async Task<bool> TestSignalHistoryRecording()
    {
        Console.WriteLine("\n=== Test: Signal History Recording ===");

        // One settling assignment (a concurrent swap would be a combinational
        // loop that never settles — see TestDeltaSwapBehavior).
        var (engine, cells, irOf) = Engine("""
            library ieee; use ieee.std_logic_1164.all;
            entity follow is end entity;
            architecture a of follow is
              signal a : std_logic := '0';
              signal b : std_logic := '1';
            begin
              a <= b;
            end architecture;
            """);
        var (signalA, signalB) = (cells("a"), cells("b"));

        Console.WriteLine($"Initial values: a = {signalA.Value}, b = {signalB.Value}");
        Console.WriteLine($"Signals registered in history: {engine.History.SignalCount}");

        // Run one time step
        await engine.RunTimeStepAsync();

        Console.WriteLine($"After delta cycle: a = {signalA.Value}, b = {signalB.Value}");
        Console.WriteLine($"Total samples recorded: {engine.History.TotalSamples}");

        // Get history for signal a
        var historyA = engine.History.GetSignalHistory(irOf("a"));
        var historyB = engine.History.GetSignalHistory(irOf("b"));

        Console.WriteLine($"History for 'a': {historyA.Count} entries");
        foreach (var entry in historyA)
        {
            Console.WriteLine($"  t={entry.Time}: {entry.Value}");
        }

        Console.WriteLine($"History for 'b': {historyB.Count} entries");
        foreach (var entry in historyB)
        {
            Console.WriteLine($"  t={entry.Time}: {entry.Value}");
        }

        // Verify history was recorded
        bool hasInitialA = historyA.Any(h => h.Time == default && h.Value.ToString() == "0");
        bool hasFinalA = historyA.Any(h => h.Value.ToString() == "1");
        bool hasInitialB = historyB.Any(h => h.Time == default && h.Value.ToString() == "1");
        bool bUnchanged = historyB.All(h => h.Value.ToString() == "1");

        if (hasInitialA && hasFinalA && hasInitialB && bUnchanged)
        {
            Console.WriteLine("PASS: Signal history recorded correctly!");

            // Also test export functionality
            Console.WriteLine("\n--- Export to Text ---");
            Console.WriteLine(engine.History.ExportToText());

            return true;
        }
        else
        {
            Console.WriteLine($"FAIL: History not recorded correctly");
            Console.WriteLine($"  hasInitialA={hasInitialA}, hasFinalA={hasFinalA}");
            Console.WriteLine($"  hasInitialB={hasInitialB}, bUnchanged={bUnchanged}");
            return false;
        }
    }

    /// <summary>
    /// Tests signal history with multiple time steps.
    /// </summary>
    public static async Task<bool> TestSignalHistoryMultipleSteps()
    {
        await Task.CompletedTask;
        Console.WriteLine("\n=== Test: Signal History Multiple Steps ===");

        // Create a counter-like signal
        var counter = Sig("counter", 2);
        var enable = Sig("enable", 1);

        // We'll manually record values to simulate multiple time steps
        SignalHistory history = new();
        history.RegisterSignal(counter, V("00"));
        history.RegisterSignal(enable, V("1"));

        // Simulate multiple time steps
        history.RecordChange(counter, At(0), V("00"));
        history.RecordChange(counter, At(1), V("01"));  // t=1
        history.RecordChange(counter, At(2), V("10"));  // t=2
        history.RecordChange(counter, At(3), V("11"));  // t=3

        Console.WriteLine($"Total samples: {history.TotalSamples}");
        Console.WriteLine($"Time range: {history.GetTimeRange()}");

        var counterHistory = history.GetSignalHistory(counter);
        Console.WriteLine($"Counter history: {counterHistory.Count} entries");
        foreach (var entry in counterHistory)
        {
            Console.WriteLine($"  t={entry.Time}: {entry.Value}");
        }

        // Test value at specific time
        var valueAt1500 = history.GetValueAtTime(counter, new SimTime(At(1).Fs, 500));
        Console.WriteLine($"Value at t=1500: {valueAt1500} (expected: 01)");

        var valueAt2500 = history.GetValueAtTime(counter, new SimTime(At(2).Fs, 500));
        Console.WriteLine($"Value at t=2500: {valueAt2500} (expected: 10)");

        // Verify
        bool countCorrect = counterHistory.Count >= 4;
        bool value1500Correct = valueAt1500?.ToString() == "01";
        bool value2500Correct = valueAt2500?.ToString() == "10";

        if (countCorrect && value1500Correct && value2500Correct)
        {
            Console.WriteLine("PASS: Multiple time steps recorded correctly!");

            // Test CSV export
            Console.WriteLine("\n--- CSV Export ---");
            Console.WriteLine(history.ExportToCsv());

            return true;
        }
        else
        {
            Console.WriteLine($"FAIL: countCorrect={countCorrect}, value1500Correct={value1500Correct}, value2500Correct={value2500Correct}");
            return false;
        }
    }

    /// <summary>The instant <paramref name="ns"/> nanoseconds, delta 0.</summary>
    private static SimTime At(int ns) => new((ulong)ns * (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs, 0);

    /// <summary>
    /// Tests VCD export format for GTKWave compatibility.
    /// </summary>
    public static bool TestVcdExport()
    {
        Console.WriteLine("\n=== Test: VCD Export ===");

        // Create signals
        var clk = Sig("clk", 1);
        var counter = Sig("counter", 4);
        var enable = Sig("enable", 1);

        // Create history and register signals
        SignalHistory history = new();
        history.RegisterSignal(clk, V("0"));
        history.RegisterSignal(counter, V("0000"));
        history.RegisterSignal(enable, V("1"));

        // Simulate a simple clock and counter pattern
        // Time 0: clk=0, counter=0000, enable=1
        history.RecordChange(clk, At(0), V("0"));
        history.RecordChange(counter, At(0), V("0000"));
        history.RecordChange(enable, At(0), V("1"));

        // Time 1000: clk rises
        history.RecordChange(clk, At(1), V("1"));
        history.RecordChange(counter, At(1), V("0001"));

        // Time 2000: clk falls
        history.RecordChange(clk, At(2), V("0"));

        // Time 3000: clk rises
        history.RecordChange(clk, At(3), V("1"));
        history.RecordChange(counter, At(3), V("0010"));

        // Time 4000: clk falls
        history.RecordChange(clk, At(4), V("0"));

        // Time 5000: clk rises
        history.RecordChange(clk, At(5), V("1"));
        history.RecordChange(counter, At(5), V("0011"));

        // Export to VCD
        string vcd = history.ExportToVcd("TestModule");

        Console.WriteLine("--- VCD Output ---");
        Console.WriteLine(vcd);
        Console.WriteLine("------------------");

        // Verify VCD format
        bool hasDate = vcd.Contains("$date");
        bool hasVersion = vcd.Contains("$version");
        // Every instant is a whole picosecond, so the header is 1ps (SignalHistory.ExportToVcd).
        bool hasTimescale = vcd.Contains("$timescale") && vcd.Contains("1ps");
        bool hasVariables = vcd.Contains("$var") && vcd.Contains("clk") && vcd.Contains("counter");
        bool hasDumpvars = vcd.Contains("$dumpvars");
        bool hasTimeChanges = vcd.Contains("#1000") || vcd.Contains("#2000");

        Console.WriteLine($"Has $date: {hasDate}");
        Console.WriteLine($"Has $version: {hasVersion}");
        Console.WriteLine($"Has $timescale: {hasTimescale}");
        Console.WriteLine($"Has $var definitions: {hasVariables}");
        Console.WriteLine($"Has $dumpvars: {hasDumpvars}");
        Console.WriteLine($"Has time changes: {hasTimeChanges}");

        if (hasDate && hasVersion && hasTimescale && hasVariables && hasDumpvars && hasTimeChanges)
        {
            Console.WriteLine("PASS: VCD export format is correct!");
            return true;
        }
        else
        {
            Console.WriteLine("FAIL: VCD format validation failed");
            return false;
        }
    }

    /// <summary>
    /// A Visual Run keeps its engine readable after the run ends (the widgets show the
    /// last values) and disposes it again when the coordinator goes: disposing twice
    /// must be safe, and reading after the first dispose still answers (v3.2.3).
    /// </summary>
    public static async Task<bool> TestDisposeTwiceAndReadAfter()
    {
        Console.WriteLine("\n=== Test: Dispose twice, read after ===");

        var (engine, _, signal) = Engine("""
            library ieee; use ieee.std_logic_1164.all;
            entity hold is end entity;
            architecture a of hold is
              signal s : std_logic := '1';
            begin
            end architecture;
            """);
        await engine.RunTimeStepAsync();
        engine.Dispose();
        var after = engine.Read(signal("s")).ToString();
        engine.Dispose();

        bool ok = after == "1";
        Console.WriteLine(ok ? "PASS: disposed twice, value still readable" : $"FAIL: read {after} after dispose");
        return ok;
    }

    /// <summary>
    /// A breakpoint pauses the engine from its frame event. In a design whose only process
    /// suspends on its own <c>wait</c> statements the pause must still hold the run (it
    /// used to end the instant's delta loop and let the run finish), and Resume goes on
    /// with the instant's remaining deltas (v3.2.3).
    /// </summary>
    public static async Task<bool> TestPauseHoldsWaitDrivenDesign()
    {
        Console.WriteLine("\n=== Test: Pause holds a wait-driven design ===");

        var (engine, cells, _) = Engine("""
            library ieee; use ieee.std_logic_1164.all;
            entity hold is end entity;
            architecture a of hold is
              signal a, b : std_logic := '0';
            begin
              process
              begin
                a <= '1';
                wait for 0 ns;
                b <= '1';
                wait;
              end process;
            end architecture;
            """);
        engine.OnFrameEmitted += args =>
        {
            if (args.ChangedSignals.Any(s => s.Name == "a")) engine.Pause();
        };

        var step = engine.RunTimeStepAsync();
        await Task.Delay(200);
        bool held = !step.IsCompleted && cells("b").Value?.ToString() == "0";
        engine.Resume();
        bool finished = await Task.WhenAny(step, Task.Delay(5000)) == step;
        bool ok = held && finished && cells("b").Value?.ToString() == "1";
        Console.WriteLine(ok ? "PASS: paused after a's frame, b followed on Resume"
            : $"FAIL: held={held} finished={finished} b={cells("b").Value}");
        engine.Dispose();
        return ok;
    }

    /// <summary>
    /// Runs all tests and reports results.
    /// </summary>
    public static async Task<int> RunAllTests()
    {
        Console.WriteLine("========================================");
        Console.WriteLine("Delta Cycle Engine Tests");
        Console.WriteLine("========================================\n");

        int passed = 0;
        int failed = 0;

        // A test that throws counts as a failure; it must not abort the suite
        // and hide the results of the tests after it.
        static async Task<bool> Run(Func<Task<bool>> test)
        {
            try { return await test(); }
            catch (Exception ex) { Console.WriteLine($"FAIL: unhandled {ex.GetType().Name}: {ex.Message}"); return false; }
        }
        static Task<bool> RunSync(Func<bool> test) => Run(() => Task.FromResult(test()));

        // Test 1: Signal Scheduler
        if (await RunSync(TestSignalScheduler)) passed++; else failed++;

        // Test 2: Assignment through the scheduler
        if (await RunSync(TestScheduledOperation)) passed++; else failed++;

        // Test 3: Delta Swap
        if (await Run(TestDeltaSwapBehavior)) passed++; else failed++;

        // Test 4: Delta Chain
        if (await Run(TestDeltaChainAssignment)) passed++; else failed++;

        // Test 5: Signal History Recording
        if (await Run(TestSignalHistoryRecording)) passed++; else failed++;

        // Test 6: Signal History Multiple Steps
        if (await Run(TestSignalHistoryMultipleSteps)) passed++; else failed++;

        // Test 7: VCD Export
        if (await RunSync(TestVcdExport)) passed++; else failed++;

        // Test 8: Dispose is idempotent; values stay readable
        if (await Run(TestDisposeTwiceAndReadAfter)) passed++; else failed++;

        // Test 9: A breakpoint pause holds a wait-driven design
        if (await Run(TestPauseHoldsWaitDrivenDesign)) passed++; else failed++;

        // The GHDL comparisons (counter, delta swap, combinational, shift register)
        // are fixture cases in Kmila.Shared.Tests (Fixtures/Cases/delta), simulated by Kmila.

        Console.WriteLine("\n========================================");
        Console.WriteLine($"Results: {passed} passed, {failed} failed");
        Console.WriteLine("========================================");

        return failed;
    }
}
