using Xunit;
using Interpreter.Vhdl.Models;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// The single comparison of a <c>case</c>/<c>case?</c>/<c>with … select</c> choice against its selector
/// (<see cref="CaseChoice"/>). Since v3.2.8 S1 a compiled choice and a selector are prepared once
/// (text without quotes and, when numeric, its integer) instead of being cleaned and parsed for each
/// choice tried: the prepared rule must give exactly what the text rule gave.
/// </summary>
public class CaseChoiceTests
{
    public static TheoryData<string, string, bool, bool, bool> Rows => new()
    {
        // choice, selector, matching (case?), numeric (expression selector), expected
        { "\"0101\"", "0101", false, false, true },
        { "'1'", "1", false, false, true },
        { "IDLE", "idle", false, false, true },          // enumeration literals: case-insensitive
        { "10", "0010", false, false, false },           // text selector: no numeric reading
        { "1", "0001", false, true, true },              // expression selector: "0001" is 1
        { "x\"A\"", "10", false, true, true },           // a hex literal reads as its integer
        { "0xA", "10", false, true, true },
        { "\"1-0\"", "110", true, false, true },         // case?: '-' is a don't-care
        { "\"1-0\"", "111", true, false, false },
        { "\"1-0\"", "11", true, false, false },         // case?: lengths differ
        { " 7 ", "7", false, true, true },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void Prepared_values_compare_like_the_text_rule(string choice, string selector, bool matching, bool numeric, bool expected)
    {
        bool text = CaseChoice.Matches(choice, selector, matching, numeric);
        bool prepared = CaseChoice.Matches(CaseChoice.Prepared.Of(choice), CaseChoice.Prepared.Of(selector), matching, numeric);
        Assert.True(text == expected,
            $"CaseChoice.Matches(choice \"{choice}\", selector \"{selector}\", matching={matching}, numeric={numeric}) gave {text}, expected {expected}.");
        Assert.True(prepared == text,
            $"the prepared comparison of choice \"{choice}\" with selector \"{selector}\" (matching={matching}, numeric={numeric}) gave {prepared}, but the text rule gives {text}.");
    }

    [Fact]
    public void Prepared_value_keeps_the_text_without_quotes_and_its_integer()
    {
        var p = CaseChoice.Prepared.Of(" \"0011\" ");
        Assert.True(p.Text == "0011" && p.Number == 11,
            $"Prepared.Of(\" \\\"0011\\\" \") gave Text=\"{p.Text}\", Number={p.Number?.ToString() ?? "null"}; expected Text=\"0011\", Number=11 (decimal first, G65).");
        var e = CaseChoice.Prepared.Of("S_IDLE");
        Assert.True(e.Text == "S_IDLE" && e.Number is null,
            $"Prepared.Of(\"S_IDLE\") gave Text=\"{e.Text}\", Number={e.Number?.ToString() ?? "null"}; expected the literal and no integer.");
    }
}
