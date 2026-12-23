using Interpreter.Ir;
using Kmila.CLI.Simulation;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Harness;
using Kmila.TestKit.Reference;

namespace Kmila.Shared.Tests.TestKit;

/// <summary>
/// v3.3.2 F: the harness of a DUT whose ports are an enumeration, a record or an array of a package of the design. It makes
/// the type visible with the package's use clause, writes each value as a literal of the port's type, and observes what
/// GHDL does not dump (an enumeration by its position, a record field by field, an array element by element). GHDL 6 runs
/// the harness and Kmila runs the same one; their observer signals must be equal. The DUTs are
/// <c>Fixtures/V332/harness_*.vhd</c>, verbatim (the DUT is never touched, only the generated harness).
/// </summary>
public class TypedHarnessTests
{
    private const long TotalNs = 100;
    private static readonly string[] Package = ["harness_types_pkg.vhd"];

    // A 10 ns clock as port moments (0 at 0 ns, rising at 5, 15, …).
    private static IEnumerable<string> Clock() => Enumerable.Range(0, (int)(TotalNs / 5)).Select(i => $"clk@{i * 5}={(i % 2 == 0 ? 0 : 1)}");

    [Fact]
    public async Task An_enumerated_input_and_output_of_a_package() =>
        await RunBothAndCompare("harness_fsm", ["harness_fsm.vhd"],
            [.. Clock(), "rst@0=1", "rst@12=0", "cmd@0=stop", "cmd@22=go", "cmd@52=stop"]);

    [Fact]
    public async Task A_record_input_and_output_of_a_package()
    {
        // The record's characters, built from its leaves (valid, len, kind, ok, n) at two instants.
        var design = TestDesigns.Load(Kmila.Frontend.HdlLanguages.Vhdl,
            [.. new[] { "harness_types_pkg.vhd", "harness_rec.vhd" }.Select(f => (f, File.ReadAllText(Fx(f))))], "harness_rec");
        design.ThrowIfFailed();
        var leaves = design.Ir!.Ports.Single(p => p.Name == "din").DeclaredType.RecordLeaves!;
        string Bits(params string[] values) => string.Concat(leaves.Zip(values, (l, v) => v.PadLeft(l.Width, '0')));
        // valid, len, kind (index), ok, n — each as the leaf's bits.
        string first = Bits("1", "0011", "1", "1", "101"), second = Bits("0", "1110", "10", "0", "1111");
        await RunBothAndCompare("harness_rec", ["harness_rec.vhd"], [.. Clock(), $"din@0={first}", $"din@32={second}"]);
    }

    [Fact]
    public async Task An_array_of_vectors_output_of_a_package() =>
        await RunBothAndCompare("harness_arr", ["harness_arr.vhd"],
            [.. Clock(), "sel@0=00", "d@0=10100101", "sel@22=10", "d@22=00001111", "sel@42=11", "d@42=11110000"]);

    private static string Fx(string name) => TestDesigns.FixturePath("V332", name);

    private static async Task RunBothAndCompare(string top, string[] dut, string[] moments)
    {
        var ghdl = new GhdlReferenceSimulator();
        var (installed, version) = await ghdl.VersionAsync();
        Assert.True(installed, $"GHDL is required by this test (Tests/run-all.sh needs GHDL 6): {version}");
        string[] sources = [.. Package, .. dut];
        var generator = new VhdlHarnessGenerator();

        // Kmila runs the DUT with the stimulus: the harness replays the configuration it executed.
        var run = await Run(sources, null, top, moments);
        string harness = generator.Generate(HarnessSpec.From(run.Config));

        var dir = Directory.CreateTempSubdirectory("kmila-typed-harness-").FullName;
        try
        {
            var files = sources.Select(f => { string to = Path.Combine(dir, f); File.Copy(Fx(f), to); return to; }).ToList();
            string bench = Path.Combine(dir, generator.TopName + ".vhd");
            File.WriteAllText(bench, harness);
            var golden = await ghdl.RunAsync(new ReferenceRequest([.. files, bench], generator.TopName, TotalNs));
            Assert.True(golden.Ok, $"GHDL must run the harness of {top}; exit={golden.ExitCode}\nlog: {golden.LogTail}\nharness:\n{harness}");

            var expected = VcdReader.Parse(golden.Vcd!);
            var observers = expected.Signals.Select(s => s.Name).Where(n => n.StartsWith(VhdlHarnessGenerator.ObserverPrefix, StringComparison.Ordinal)).Distinct().ToList();
            Assert.True(observers.Count > 0, $"GHDL's dump of the harness of {top} must have its observer signals; it has {string.Join(", ", expected.Signals.Select(s => s.Name))}\nharness:\n{harness}");

            // Kmila runs the same harness, verbatim.
            var mirrored = await Run(sources, (generator.TopName + ".vhd", harness), generator.TopName, []);
            var actual = VcdReader.Parse(mirrored.History.ExportToVcd(generator.TopName));
            var diff = WaveformComparer.Compare(expected, actual, CompareOptions.Strict(observers, ignoreT0: false));
            Assert.True(diff.All(d => d.Equal),
                $"Kmila and GHDL must agree on the observers of {top}:\n{string.Join("\n", diff.Where(d => !d.Equal).Select(d => d.Describe("GHDL", "Kmila")))}\nharness:\n{harness}");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static async Task<HeadlessRunResult> Run(string[] fixtures, (string Name, string Text)? extra, string entry, string[] moments)
    {
        var store = new SandboxProjectStore();
        var project = store.Create("typed-harness", retain: false);
        try
        {
            foreach (var f in fixtures) project.WriteFile(f, File.ReadAllText(Fx(f)));
            if (extra is { } e) project.WriteFile(e.Name, e.Text);
            var run = await HeadlessSimulator.RunProjectAsync(project.Path, new HeadlessRunOptions
            {
                EntryPoint = entry,
                TotalNs = TotalNs,
                PortMoments = moments.Length == 0 ? null : StimulusParser.BuildStimuli(moments, IrNames.CaseInsensitive),
                Strict = true,
            });
            Assert.True(run.EngineError is null, $"Kmila must run {entry}: {run.EngineError}\nnotices: {string.Join("; ", run.Notices.Select(n => n.Format(entry)))}");
            return run;
        }
        finally { store.Delete(project.Id); }
    }
}
