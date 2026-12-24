using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.3 N6: a hierarchy ends where GHDL's does. Ten levels of instances elaborate (before: eight, the rest stayed
/// unresolved), an actual of a generic map is read in the parent's scope (<c>generic map (n =&gt; n - 1)</c> of an entity
/// that instantiates itself), and an instantiation that comes back with the same generics, which never ends (GHDL 6 exits
/// with no message), is a warning at its architecture instead of a line on stderr. The expected headers are GHDL 6's
/// (<c>ghdl --elab-run … --vcd</c>) for the fixtures in <c>Fixtures/V333</c>, without identifiers and library scopes.
/// </summary>
public sealed class DeepHierarchyTests
{
    private static async Task<HeadlessRunResult> RunAsync(string fixture, string top)
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { [fixture] = File.ReadAllText(TestDesigns.FixturePath("V333", fixture)) }, top, 1);
        Assert.True(run.EngineError is null, $"{fixture}: the run must not fail: {run.EngineError}");
        return run;
    }

    /// <summary>The header's scopes and variables (<c>type width name</c>), one per line, without identifiers.</summary>
    private static List<string> Header(string vcd) =>
        [.. vcd.Split('\n').Select(l => l.Trim()).TakeWhile(l => !l.StartsWith("$enddefinitions", StringComparison.Ordinal))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(f => f.Length > 0 && f[0] is "$scope" or "$upscope" or "$var")
            .Select(f => f[0] switch { "$scope" => $"scope {f[2]}", "$upscope" => "upscope", _ => $"{f[1]} {f[2]} {f[4]}" })];

    private static void AssertHeader(string[] ghdl, HeadlessRunResult run, string top, string what)
    {
        var got = Header(run.History.ExportToVcd(top));
        Assert.True(ghdl.SequenceEqual(got),
            $"{what}: the header must be GHDL's (identifiers and library scopes aside).\nGHDL:\n  {string.Join("\n  ", ghdl)}\nKmila:\n  {string.Join("\n  ", got)}");
    }

    [Fact]
    public async Task Ten_levels_of_instances_are_all_elaborated()
    {
        var ghdl = new List<string> { "scope tbc", "scope top", "reg 1 s0" };
        for (int i = 1; i <= 9; i++) ghdl.AddRange([$"scope u{i - 1}", $"reg 1 s{i}"]);
        ghdl.AddRange(Enumerable.Repeat("upscope", 11));
        AssertHeader([.. ghdl], await RunAsync("deep_chain.vhd", "tbc"), "tbc", "e0 → e9, one instance each");
    }

    [Fact]
    public async Task A_generic_actual_is_read_in_the_parents_scope()
    {
        var ghdl = new List<string> { "scope tbd", "scope top", "reg 1 s" };
        for (int i = 0; i < 10; i++) ghdl.AddRange(["scope more", "scope u", "reg 1 s"]);
        ghdl.AddRange(Enumerable.Repeat("upscope", 22));
        AssertHeader([.. ghdl], await RunAsync("deep_generic.vhd", "tbd"), "tbd", "d instantiates d with n => n - 1 until n = 0");
    }

    [Fact]
    public async Task An_instantiation_that_never_ends_is_a_warning_at_its_architecture()
    {
        var run = await RunAsync("deep_cycle.vhd", "tbd");
        var notice = run.Notices.FirstOrDefault(d => d.Code == "ELAB-DEPTH");
        Assert.True(notice is not null && notice.Line == 6 && notice.Message.Contains("\"top.more.u\"", StringComparison.Ordinal)
                    && notice.Message.Contains("same generics", StringComparison.Ordinal),
            "d instantiates d with n => n: a warning ELAB-DEPTH at line 6 (its architecture's body) must name the instance top.more.u " +
            $"and say it comes back with the same generics; the run has:\n  {string.Join("\n  ", run.Notices.Select(d => $"{d.Code} {d.Line}: {d.Message}"))}");
    }
}
