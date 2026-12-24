using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.3 N6: a value outside a scalar subtype's range is GHDL 6's «bound check failure», at the line and instant GHDL stops:
/// also for a part of an object (an array element, a record field), a real subtype and an enumeration subtype (before, only
/// a whole integer object was checked, and an enumeration subtype was dropped and its objects read as opaque 32-bit vectors).
/// The fixtures are in <c>Fixtures/V333/bounds</c> (repro <c>v333/n6_4_rangos</c>, with GHDL's output).
/// </summary>
public sealed class SubtypeBoundTests
{
    private static Task<HeadlessRunResult> RunAsync(string name) =>
        EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { [name + ".vhd"] = File.ReadAllText(TestDesigns.FixturePath("V333", "bounds", name + ".vhd")) }, name, 5);

    [Theory]
    [InlineData("elem", 8, "\"s(1)\" takes 0 to 9, assigned 12")]
    [InlineData("field", 9, "\"v.d\" takes 0 to 7, assigned 8")]
    [InlineData("realr", 8, "\"p\" takes 0.0 to 1.0, assigned 1.5")]
    [InlineData("enumr", 9, "\"c\" takes r to b, assigned w")]
    public async Task A_value_outside_the_subtype_stops_the_run_where_GHDL_does(string name, int line, string what)
    {
        var run = await RunAsync(name);
        string error = run.EngineError ?? "(the run did not fail)";
        Assert.True(error.Contains("bound check failure: " + what, StringComparison.Ordinal) && error.Contains($"{name}.vhd:{line}:", StringComparison.Ordinal),
            $"{name}.vhd: GHDL 6 stops with «bound check failure at {name}.vhd:{line}» at 1 ns; Kmila must say bound check failure: {what} at line {line}; it said: {error}");
    }

    [Fact]
    public async Task An_object_of_an_enumeration_subtype_holds_its_literals()
    {
        var run = await RunAsync("enumok");
        Assert.True(run.EngineError is null, $"enumok.vhd assigns b, inside r to b: the run must not fail: {run.EngineError}");
        string vcd = run.History.ExportToVcd("enumok");
        Assert.True(vcd.Contains("$var reg 2 ", StringComparison.Ordinal) && vcd.Contains("b10 ", StringComparison.Ordinal),
            $"c : rgb (subtype of color, four literals) is dumped as its enumeration is (2 bits) and holds b (position 2) at 1 ns:\n{vcd}");
    }
}
