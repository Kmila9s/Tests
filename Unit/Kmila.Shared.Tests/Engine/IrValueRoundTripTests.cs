using System.Globalization;
using Interpreter.Ir;
using Kmila.Shared.Tests.Support;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Runners;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 B: every value a real run records (each sample of the full history, delta cycles
/// included) converts to an <see cref="IrValue"/> with the type of its signal and writes back to
/// the same text the trace writes — the condition for the engine to keep its values packed without
/// changing a VCD or a trace. Runs over the fixture cases; set <c>KMILA_ROUNDTRIP_CASES</c> to
/// another case root (the bench's <c>Cases</c>) to check that corpus too.
/// Each failure names the case, the signal, the instant and both texts (rule 25).
/// </summary>
public class IrValueRoundTripTests
{
    private static string Root => Environment.GetEnvironmentVariable("KMILA_ROUNDTRIP_CASES") is { Length: > 0 } root ? root : HdlVariantCases.Root;

    [Fact]
    public async Task Every_recorded_value_reads_back_to_its_text()
    {
        var kmila = new InProcessKmilaRunner();
        var problems = new List<string>();
        int samples = 0, packed = 0, cases = 0;
        var kinds = new Dictionary<IrValueKind, int>();
        var unpacked = new Dictionary<string, (int Count, string Example)>();
        foreach (var c in CaseLoader.FindAll(Root).Where(c => c.Spec.SkipReason == null))
            foreach (var language in c.Variants.Languages)
            {
                var v = c.Variants.For(language)!;
                var run = await kmila.RunAsync(CaseSimulation.Read(v.SourcePaths), CaseSimulation.Request(c.Spec, v));
                cases++;
                foreach (var (signal, history) in run.History.RawHistory)
                    foreach (var (time, value) in history)
                    {
                        samples++;
                        var ir = IrValues.Of(value, signal.Type, signal.EnumLiterals);
                        kinds[ir.Kind] = kinds.GetValueOrDefault(ir.Kind) + 1;
                        if (ir.Kind != IrValueKind.Text) packed++;
                        else
                        {
                            string key = $"{signal.Type}/{value?.GetType().Name ?? "null"}";
                            var (count, example) = unpacked.GetValueOrDefault(key);
                            unpacked[key] = (count + 1, example ?? $"{signal.Name}='{value}'");
                        }
                        string expected = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                        if (ir.ToString() != expected && problems.Count < 20)
                            problems.Add($"{c.Spec.Id}/{language.Id}: {signal.Name} ({signal.Type}) at {time.Fs} fs delta {time.Delta}: " +
                                         $"boxed {value?.GetType().Name ?? "null"} '{expected}' → {ir.Kind} '{ir}'");
                    }
            }
        Assert.True(cases > 0, $"no case found under {Root}");
        Assert.True(problems.Count == 0,
            $"{problems.Count} value(s) of {samples} do not read back (first ones):\n" + string.Join('\n', problems));
        // What is packed and what is still text, for the record of the stage.
        Console.WriteLine($"[roundtrip] {cases} case(s), {samples} samples, {packed} packed: " +
                          string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}")) +
                          (unpacked.Count == 0 ? "" : "; kept as text (type/boxed: count, example): " +
                              string.Join("; ", unpacked.OrderByDescending(u => u.Value.Count).Select(u => $"{u.Key}: {u.Value.Count}, {u.Value.Example}"))));
    }
}
