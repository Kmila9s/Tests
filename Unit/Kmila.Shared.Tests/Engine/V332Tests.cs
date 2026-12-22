namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.2 gaps whose effect is printed: each design is the repro of <c>Documentacion/handoffs/repros_gaps_2026-11-16/v332/</c>
/// verbatim, and the expected text is GHDL 6.0.0's.
/// </summary>
public class V332Tests
{
    // G5 (C8 general): a named integer subtype, declared in the architecture or in a package, has its range: an object of it
    // without := starts at its 'left, and 'left/'right/'low/'high read it. Before, the name was dropped: the object was an
    // opaque 32-bit vector («UUUU…») and the attributes an internal error («Stack empty»).
    [Theory]
    [InlineData("int_subtype_local", "left=3 low=3 high=15")]
    [InlineData("int_subtype_pkg", "left=3 low=3 high=15")]
    [InlineData("int_subtype_downto", "left=15 right=3 low=3")]
    public async Task G5_a_named_integer_subtype_has_its_range(string design, string expected)
    {
        var run = await EngineHarness.RunAsync(TestDesigns.Fixture("V332", design + ".vhdl"), design, 5);
        var printed = run.Log.Where(l => l.StartsWith("[report] ", StringComparison.Ordinal)).Select(l => l["[report] ".Length..]).ToList();
        Assert.True(printed.Count == 1 && printed[0].EndsWith(expected, StringComparison.Ordinal),
            $"{design}: expected one line ending «{expected}» (GHDL 6.0.0), got {printed.Count}: [{string.Join(" | ", printed)}]; log:\n{string.Join("\n", run.Log)}");
    }
}
