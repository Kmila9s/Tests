using Interpreter.Ir;
using Kmila.Frontend;
using Kmila.Shared.Services.Vcd;
using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

/// <summary>
/// G45 (v3.3.2): the readers outside a front-end compare names by the language's rule (<see cref="IrNames"/>). VHDL ignores
/// case, so everything it ran before runs the same; a case-sensitive language (SystemVerilog, v3.3.4) keeps <c>a</c> and
/// <c>A</c> apart where the code fixed case-insensitive comparisons before (they collapsed, or a dictionary threw).
/// </summary>
public class IdentifierRuleTests
{
    // Two one-bit signals whose names differ only by case, each with its own waveform.
    private const string TwoCases = """
        $timescale 1 fs $end
        $scope module top $end
        $var reg 1 ! a $end
        $var reg 1 " A $end
        $upscope $end
        $enddefinitions $end
        #0
        0!
        1"
        #10
        1!
        0"
        """;

    [Fact]
    public void A_case_sensitive_input_map_keeps_ports_that_differ_by_case_apart()
    {
        var map = new InputStateMap(IrNames.CaseSensitive);
        map.Set("a", "1");
        map.Set("A", "0");
        Assert.True(map.Get("a") == "1" && map.Get("A") == "0" && map.Snapshot().Count == 2,
            $"case-sensitive: a and A are two ports; got a={map.Get("a")}, A={map.Get("A")}, {map.Snapshot().Count} entries");

        var vhdl = new InputStateMap(HdlLanguages.Vhdl.Names);
        vhdl.Set("a", "1");
        vhdl.Set("A", "0");
        Assert.True(vhdl.Get("a") == "0" && vhdl.Snapshot().Count == 1,
            $"VHDL ignores case: A is the port a, so its last write wins; got a={vhdl.Get("a")}, {vhdl.Snapshot().Count} entries");
    }

    [Fact]
    public void A_case_sensitive_dump_reads_and_compares_two_signals_where_vhdl_reads_one()
    {
        var sensitive = VcdReader.Parse(TwoCases, IrNames.CaseSensitive);
        Assert.True(sensitive.ByName.Count == 2 && sensitive.TopLevelNames.Count == 2,
            $"case-sensitive: a and A are two signals; got {sensitive.ByName.Count} by name, top level [{string.Join(", ", sensitive.TopLevelNames)}]");
        var diffs = WaveformComparer.Compare(sensitive, VcdReader.Parse(TwoCases, IrNames.CaseSensitive), new CompareOptions());
        Assert.True(diffs.Count == 2 && diffs.All(d => d.Equal),
            $"case-sensitive: the dump compared with itself gives two equal signals; got {string.Join("; ", diffs.Select(d => $"{d.Signal} equal={d.Equal}"))}");

        var vhdl = VcdReader.Parse(TwoCases);
        Assert.True(vhdl.ByName.Count == 1 && vhdl.TopLevelNames.Count == 1,
            $"a dump of unknown language ignores case, as before G45: a and A are one name; got {vhdl.ByName.Count} by name");
    }

    [Fact]
    public void The_rule_of_a_load_is_case_sensitive_as_soon_as_one_language_is()
    {
        var sv = HdlLanguages.Vhdl with { Id = "test-sv", CaseSensitiveIdentifiers = true };
        Assert.Same(IrNames.CaseInsensitive, HdlLanguages.NamesOf([HdlLanguages.Vhdl]));
        Assert.Same(IrNames.CaseSensitive, HdlLanguages.NamesOf([HdlLanguages.Vhdl, sv]));
        Assert.Same(IrNames.CaseSensitive, sv.Names);
    }

    [Fact]
    public void A_character_literal_compares_exactly_and_an_identifier_by_the_rule()
    {
        var vhdl = IrNames.CaseInsensitive;
        Assert.True(vhdl.SameLiteral("IDLE", "idle"), "VHDL: the enumeration literal IDLE is idle");
        Assert.False(vhdl.SameLiteral("'a'", "'A'"), "a character literal is a value: 'a' is not 'A', even in VHDL");
        Assert.False(IrNames.CaseSensitive.SameLiteral("IDLE", "idle"), "case-sensitive: IDLE is not idle");
        Assert.Equal(vhdl.Key("Foo"), vhdl.Key("FOO"));
        Assert.NotEqual(IrNames.CaseSensitive.Key("Foo"), IrNames.CaseSensitive.Key("foo"));
    }
}
