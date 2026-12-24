using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Trace;
using Parser.Models;
using Interpreter.Engine;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// Long-run Phase 2 (stages C+D): history the in-memory cap evicts is spilled to a
// per-run on-disk trace and served back to the waveform as an archive.
//
// The contract these tests pin:
//   - SignalHistory.OnEvicting hands over EXACTLY the evicted samples, in order;
//     evicted ++ retained == the uncapped history (no gap, no overlap).
//   - The archive of a capped run equals, transition for transition, what the
//     in-memory builder produces from an UNCAPPED run of the same design.
//   - Reading through the archive (GetWindow / ValueAt) renders identically to the
//     in-memory path.
//   - Short runs never touch disk; disposing a session deletes its file.
// ─────────────────────────────────────────────────────────────────────────────
public class LongRunTraceStoreTests
{
    private sealed record RunResult(SignalHistory History, WaveformData Waveform, TraceSession? Trace);

    // Runs the stress fixture for `clockEdges` rising edges with the given history
    // cap (0 = unbounded) and, optionally, a trace session attached the way
    // ProgramBuilder does it. Returns the (post-run) history + waveform.
    private static async Task<RunResult> RunAsync(int clockEdges, int historyCap, TraceStorage? storage,
        Action<Interpreter.Ir.IrSignal, IReadOnlyList<(Interpreter.Engine.Models.SimTime, Interpreter.Ir.IrValue, int)>>? extraSpill = null)
    {
        var design = TestDesigns.SelfRetriggeringClock();
        var config = StimulusBuilder.BuildConfig(design, portMoments: null,
            totalNs: (long)clockEdges * 20L, systemClockMhz: 50);

        var trace = storage?.StartSession();
        var runner = new SimulationRunner();
        try
        {
            runner.OnEngineReady += eng =>
            {
                eng.History.MaxSamplesPerSignal = historyCap;
                trace?.Attach(eng.History);
                if (extraSpill != null)
                {
                    var inner = eng.History.OnEvicting;
                    eng.History.OnEvicting = (v, b) => { inner?.Invoke(v, b); extraSpill(v, b); };
                }
            };
            await runner.RunAsync(config);
            var history = runner.Engine!.History;
            if (trace != null) await trace.CompleteAsync();
            var wf = WaveformData.FromSignalHistory(history);
            trace?.AttachArchives(wf);
            return new RunResult(history, wf, trace);
        }
        finally
        {
            runner.Dispose(); // does not clear the history
        }
    }

    private static TraceStorage NewStorage(out string dir)
    {
        dir = Path.Combine(Path.GetTempPath(), $"kmila_traces_{Guid.NewGuid():N}");
        return new TraceStorage(dir);
    }

    // 1 — the hook hands over exactly what is evicted, in order.
    [Fact]
    public async Task OnEvicting_SpillPlusRetained_EqualsUncappedHistory()
    {
        var spilled = new Dictionary<string, List<(Interpreter.Engine.Models.SimTime T, string V)>>();
        var capped = await RunAsync(12000, historyCap: 5000, storage: null, extraSpill: (v, batch) =>
        {
            if (!spilled.TryGetValue(v.Name, out var l)) spilled[v.Name] = l = new();
            foreach (var (t, val, _) in batch) l.Add((t, val.ToString()));
        });
        var full = await RunAsync(12000, historyCap: 0, storage: null);

        Assert.NotEmpty(spilled); // the run must actually exceed the cap
        foreach (var sig in full.History.GetTrackedSignals())
        {
            var expected = full.History.GetSignalHistoryDetailed(sig)
                .Select(e => (e.Time, e.Value.ToString())).ToList();
            var cappedSig = capped.History.GetTrackedSignals().Single(s => s.Name == sig.Name);
            var actual = (spilled.TryGetValue(sig.Name, out var s) ? s : new())
                .Concat(capped.History.GetSignalHistoryDetailed(cappedSig)
                    .Select(e => (e.Time, e.Value.ToString()))).ToList();
            Assert.Equal(expected, actual);
        }
    }

    // 1b — no hook: eviction behaves exactly as before (bounded, nothing else).
    [Fact]
    public async Task NoHook_CapStillBoundsHistory()
    {
        var r = await RunAsync(12000, historyCap: 5000, storage: null);
        Assert.Null(r.History.OnEvicting);
        Assert.All(r.History.GetTrackedSignals(),
            s => Assert.True(r.History.GetSignalHistoryDetailed(s).Count <= 5000, "expected (r.History.GetSignalHistoryDetailed(s).Count <= 5000) to hold in LongRunTraceStoreTests"));
    }

    // 2 — archive of a capped run == in-memory build of the uncapped run.
    [Fact]
    public async Task Archive_EqualsUncappedWaveform_TransitionForTransition()
    {
        var storage = NewStorage(out var dir);
        var capped = await RunAsync(12000, historyCap: 5000, storage);
        try
        {
            var full = await RunAsync(12000, historyCap: 0, storage: null);
            Assert.True(capped.Trace!.IsComplete, "trace should be complete after a capped run");
            Assert.True(File.Exists(capped.Trace.FilePath), "expected (File.Exists(capped.Trace.FilePath)) to hold in LongRunTraceStoreTests");

            foreach (var refSig in full.Waveform.Signals)
            {
                var sig = capped.Waveform.Signals.Single(s => s.Name == refSig.Name);
                Assert.NotNull(sig.Archive);
                var archived = sig.AllTransitions().ToList();
                Assert.Equal(refSig.Transitions.Count, archived.Count);
                Assert.Equal(refSig.Transitions, archived);
            }
        }
        finally
        {
            capped.Trace?.Dispose();
            try { Directory.Delete(dir, true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
        }
    }

    // 3 — reading through the archive renders exactly like the in-memory path.
    [Fact]
    public async Task Archive_ViewQueries_MatchInMemory()
    {
        var storage = NewStorage(out var dir);
        var capped = await RunAsync(12000, historyCap: 5000, storage);
        try
        {
            var full = await RunAsync(12000, historyCap: 0, storage: null);
            long endNs = full.Waveform.TotalNs;
            var rnd = new Random(1234);
            foreach (var refSig in full.Waveform.Signals)
            {
                var sig = capped.Waveform.Signals.Single(s => s.Name == refSig.Name);
                for (int k = 0; k < 40; k++)
                {
                    long ns = (long)(rnd.NextDouble() * endNs);
                    Assert.Equal(refSig.ValueAtFs(WaveformData.EndOfNs(ns)), sig.ValueAtFs(WaveformData.EndOfNs(ns)));
                }
                // Windows that start before the in-memory window (archive path), at
                // several zoom levels incl. fully zoomed out (decimation).
                foreach (int width in new[] { 50, 400, 100000 })
                {
                    long a = 0, b = endNs;
                    AssertSameWindow(refSig.GetWindowFs(WaveformData.EndOfNs(a), WaveformData.EndOfNs(b), width), sig.GetWindowFs(WaveformData.EndOfNs(a), WaveformData.EndOfNs(b), width));
                    long mid = endNs / 3;
                    long midFs = WaveformData.EndOfNs(mid), toFs = WaveformData.EndOfNs(mid + endNs / 50);
                    AssertSameWindow(refSig.GetWindowFs(midFs, toFs, width), sig.GetWindowFs(midFs, toFs, width));
                }
            }
        }
        finally
        {
            capped.Trace?.Dispose();
            try { Directory.Delete(dir, true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
        }
    }

    private static void AssertSameWindow(WaveformWindow expected, WaveformWindow actual)
    {
        Assert.Equal(expected.HaveEntry, actual.HaveEntry);
        Assert.Equal(expected.Entry, actual.Entry);
        Assert.Equal(expected.Points.ToList(), actual.Points.ToList());
    }

    // 4 — the streaming decimator matches GetWindow on arbitrary data.
    [Fact]
    public void ArchiveWindow_MatchesInMemoryWindow_OnRandomData()
    {
        var rnd = new Random(42);
        for (int trial = 0; trial < 30; trial++)
        {
            var list = new List<WaveformTransition>();
            long t = rnd.Next(0, 50);
            int n = rnd.Next(1, 3000);
            for (int i = 0; i < n; i++)
            {
                t += rnd.Next(1, 40);
                double? v = rnd.Next(10) == 0 ? null : rnd.Next(0, 16);
                list.Add(WaveformTransition.AtFs(WaveformData.StartOfNs(t), v, v?.ToString()));
            }
            var mem = new WaveformSignal { Name = "s", Transitions = list };
            var arc = new WaveformSignal { Name = "s", Archive = new ListArchive(list) };
            foreach (int width in new[] { 0, 1, 7, 64, 500, 5000 })
            {
                long a = rnd.Next(-20, (int)Math.Min(int.MaxValue, t));
                long b = a + rnd.Next(1, (int)Math.Max(2, t));
                AssertSameWindow(mem.GetWindowFs(WaveformData.EndOfNs(a), WaveformData.EndOfNs(b), width), arc.GetWindowFs(WaveformData.EndOfNs(a), WaveformData.EndOfNs(b), width));
            }
        }
    }

    private sealed class ListArchive : ITransitionArchive
    {
        private readonly List<WaveformTransition> _l;
        public ListArchive(List<WaveformTransition> l) { _l = l; }
        public long Count => _l.Count;
        public WaveformTransition? LastAtOrBeforeFs(long fs)
        {
            WaveformTransition? r = null;
            foreach (var x in _l) { if (x.TimeFs <= fs) r = x; else break; }
            return r;
        }
        public IEnumerable<WaveformTransition> ReadRangeFs(long fromFs, long toFs)
            => _l.Where(x => x.TimeFs >= fromFs && x.TimeFs <= toFs);
    }

    // 5 — short runs never touch disk; dispose deletes the file.
    [Fact]
    public async Task ShortRun_CreatesNoFile_AndDisposeDeletes()
    {
        var storage = NewStorage(out var dir);
        try
        {
            var shortRun = await RunAsync(200, historyCap: 5000, storage);
            Assert.False(shortRun.Trace!.HasSpilled, "expected (shortRun.Trace!.HasSpilled) to be false in LongRunTraceStoreTests");
            Assert.False(shortRun.Trace.IsComplete, "expected (shortRun.Trace.IsComplete) to be false in LongRunTraceStoreTests");
            Assert.All(shortRun.Waveform.Signals, s => Assert.Null(s.Archive));
            Assert.Empty(Directory.EnumerateFiles(dir));

            var longRun = await RunAsync(12000, historyCap: 5000, storage);
            Assert.True(File.Exists(longRun.Trace!.FilePath), "expected (File.Exists(longRun.Trace!.FilePath)) to hold in LongRunTraceStoreTests");
            longRun.Trace.Dispose();
            Assert.False(File.Exists(longRun.Trace.FilePath), "expected (File.Exists(longRun.Trace.FilePath)) to be false in LongRunTraceStoreTests");
            Assert.All(longRun.Waveform.Signals, s => Assert.Null(s.ValueAtFs(WaveformData.EndOfNs(-1)).Value));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
        }
    }
}
