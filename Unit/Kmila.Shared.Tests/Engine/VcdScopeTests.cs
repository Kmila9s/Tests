using Kmila.Shared.Services.Vcd;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.2 C: Kmila's VCD has the hierarchy GHDL dumps — one scope per instance and generate copy, objects in declaration
/// order, <c>reg</c> with the declared range in the name — and an <c>inout</c> formal is its actual. The expected header is
/// the one GHDL 6 writes for <c>Fixtures/V332/scopes_nested.vhd</c> (<c>ghdl -r --vcd</c>), without its identifiers and its
/// scopes of library packages; the bench and the fixtures are checked the same way by <c>SimulatorBench vcdheader</c>.
/// </summary>
public sealed class VcdScopeTests
{
    private static async Task<string> NestedVcdAsync()
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["scopes_nested.vhd"] = File.ReadAllText(TestDesigns.FixturePath("V332", "scopes_nested.vhd")) },
            "scopes_top", 5);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        return run.History.ExportToVcd("scopes_top");
    }

    /// <summary>The header's scopes and variables (<c>type width name</c>), one per line, without identifiers.</summary>
    private static List<string> Header(string vcd) =>
        [.. vcd.Split('\n').Select(l => l.Trim()).TakeWhile(l => !l.StartsWith("$enddefinitions", StringComparison.Ordinal))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(f => f.Length > 0 && f[0] is "$scope" or "$upscope" or "$var")
            .Select(f => f[0] switch { "$scope" => $"scope {f[2]}", "$upscope" => "upscope", _ => $"{f[1]} {f[2]} {f[4]}" })];

    [Fact]
    public async Task The_dump_has_GHDLs_scopes_names_types_and_order()
    {
        string[] ghdl =
        [
            "scope scopes_top", "reg 2 a[1:0]", "reg 2 s[1:0]", "reg 1 shared_bus",
            "scope m0", "reg 2 a[1:0]", "reg 2 s[1:0]", "reg 1 bus_io", "reg 2 c[1:0]",
            "scope g(0)", "scope u", "reg 1 x", "reg 1 y", "reg 1 io", "reg 1 inner", "upscope", "upscope",
            "scope g(1)", "scope u", "reg 1 x", "reg 1 y", "reg 1 io", "reg 1 inner", "upscope", "upscope",
            "upscope", "upscope",
        ];
        var got = Header(await NestedVcdAsync());
        Assert.True(ghdl.SequenceEqual(got),
            $"the header must be GHDL's (identifiers and library scopes aside).\nGHDL:\n  {string.Join("\n  ", ghdl)}\nKmila:\n  {string.Join("\n  ", got)}");
    }

    [Fact]
    public async Task An_inout_formal_is_its_actual()
    {
        var doc = VcdReader.Parse(await NestedVcdAsync());
        var actual = doc.ByPath["shared_bus"];
        foreach (var formal in new[] { "m0.bus_io", "m0.g(0).u.io", "m0.g(1).u.io" })
            Assert.True(doc.ByPath.TryGetValue(formal, out var signal) && ReferenceEquals(signal, actual),
                $"{formal} is shared_bus (an inout formal is its actual): it must have shared_bus's identifier {actual.Id}; it has {(signal is null ? "no declaration" : signal.Id)}");
    }

    [Fact]
    public async Task A_part_of_a_signal_associated_with_an_inout_formal_is_dumped_under_the_formal_as_GHDL_does()
    {
        var dir = Path.Combine(TestDesigns.FixturePath("Cases", "gaps"), "c14-inout-part-actual", "variants", "vhdl");
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["c14.vhdl"] = File.ReadAllText(Path.Combine(dir, "reference", "c14.vhdl")) }, "c14", 5);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        var golden = VcdReader.Parse(File.ReadAllText(Path.Combine(dir, "expected.vcd")));
        var kmila = VcdReader.Parse(run.History.ExportToVcd("c14"));
        var diffs = WaveformComparer.Compare(golden, kmila, CompareOptions.Strict(["u1.bus4", "u2.bus4", "data"], ignoreT0: false));
        Assert.True(diffs.All(d => d.Equal),
            $"each formal holds the bits of its part of data, as in GHDL:\n{string.Join("\n", diffs.Select(d => d.Describe("GHDL", "Kmila")))}");
        Assert.True(kmila.Declarations.Any(d => d.Name == "bus4[3:0]" && d.Type == "reg" && d.Width == 4),
            "the formal is declared with its own range, as GHDL writes it: reg 4 bus4[3:0]");
    }

    [Fact]
    public async Task A_dump_of_some_signals_by_path_keeps_only_them_and_their_scopes()
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["scopes_nested.vhd"] = File.ReadAllText(TestDesigns.FixturePath("V332", "scopes_nested.vhd")) },
            "scopes_top", 5);
        var got = Header(run.History.ExportToVcd("scopes_top", ["m0.c", "M0__G__1__U__INNER"]));
        string[] want = ["scope scopes_top", "scope m0", "reg 2 c[1:0]", "scope g(1)", "scope u", "reg 1 inner", "upscope", "upscope", "upscope", "upscope"];
        Assert.True(want.SequenceEqual(got),
            $"filtered by a path and by a flat name (case ignored, as VHDL), the dump keeps those two and the scopes that hold them.\nwant:\n  {string.Join("\n  ", want)}\ngot:\n  {string.Join("\n  ", got)}");
    }
}
