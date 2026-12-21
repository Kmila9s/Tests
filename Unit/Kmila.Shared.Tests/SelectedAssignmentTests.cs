using Parser.Models;
using Interpreter.Vhdl.Readers;
using static Parser.Models.Constants;

namespace Kmila.Shared.Tests;

// STATUS §1 (2026-07-05) — with…select alternative-list gap. `when 0|1|7`
// against a bit-string selector value ("0001") used to fall through to
// the `others` branch because CleanValue string-equaled "0001" against
// "1". These tests pin the numeric-normalisation path.
public class SelectedAssignmentTests
{
    private static Variable Sig(string name, string value, int size = 8)
    {
        // std_logic_vector signal with a binary string value.
        var v = new Variable(name, value, DATATYPES.STD_LOGIC_VECTOR, size);
        return v;
    }

    private static SelectedAssignment BuildAssignment(string selector, string target,
        Interpreter.Vhdl.Analysis.AnalysisScope vars, params (string value, string[] whens)[] branches)
    {
        var a = new SelectedAssignment(vars, selector, target);
        foreach (var (value, whens) in branches)
        {
            var c = new SelectionChoice { ValueExpression = value };
            foreach (var w in whens)
            {
                if (w == "others") c.IsOthers = true;
                else c.Choices.Add(w);
            }
            a.Choices.Add(c);
        }
        return a;
    }

    [Fact]
    public void WithSelect_IntegerAlternativeVsBitStringSelector_Matches()
    {
        // sel = "0001" (bit-string 4-wide) — used to miss `when 1`.
        var sel = Sig("sel", "0001", 4);
        var y = Sig("y", "0000", 4);
        var vars = new Interpreter.Vhdl.Analysis.AnalysisScope(new Interpreter.Vhdl.Analysis.DesignContext(), [sel, y]);   // a load of its own (v3.2.7 C3)
        var a = BuildAssignment("sel", "y", vars,
            ("\"1111\"", new[] { "0" }),
            ("\"0001\"", new[] { "1" }),
            ("\"0000\"", new[] { "others" }));

        Interpreter.Vhdl.Lowering.VhdlAssignments.Lower(a).Run(Interpreter.Ir.Values.EvalContext.Elaboration(vars.Design), scheduler: null);

        // "1" branch should have matched sel="0001" (both = 1).
        Assert.Equal("0001", y.Value);
    }

    [Fact]
    public void WithSelect_AlternativeList_MatchesAnyMember()
    {
        // sel = "0111" — must match the {"0000","0001","0111"} alternative list. The
        // choices have the selector's type (integer choices on a vector selector are a
        // type error in VHDL; v3.1.6 reads "0111" as a vector, never as decimal or bits by guess).
        var sel = Sig("sel", "0111", 4);
        var y = Sig("y", "0000", 4);
        var vars = new Interpreter.Vhdl.Analysis.AnalysisScope(new Interpreter.Vhdl.Analysis.DesignContext(), [sel, y]);   // a load of its own (v3.2.7 C3)
        var a = BuildAssignment("sel", "y", vars,
            ("\"1010\"", new[] { "\"0000\"", "\"0001\"", "\"0111\"" }),
            ("\"0000\"", new[] { "others" }));

        Interpreter.Vhdl.Lowering.VhdlAssignments.Lower(a).Run(Interpreter.Ir.Values.EvalContext.Elaboration(vars.Design), scheduler: null);

        Assert.Equal("1010", y.Value);
    }

    [Fact]
    public void WithSelect_NoMatch_FallsThroughToOthers()
    {
        var sel = Sig("sel", "1111", 4);   // = 15
        var y = Sig("y", "0000", 4);
        var vars = new Interpreter.Vhdl.Analysis.AnalysisScope(new Interpreter.Vhdl.Analysis.DesignContext(), [sel, y]);   // a load of its own (v3.2.7 C3)
        var a = BuildAssignment("sel", "y", vars,
            ("\"1010\"", new[] { "0", "1", "7" }),
            ("\"0011\"", new[] { "others" }));

        Interpreter.Vhdl.Lowering.VhdlAssignments.Lower(a).Run(Interpreter.Ir.Values.EvalContext.Elaboration(vars.Design), scheduler: null);

        Assert.Equal("0011", y.Value);
    }

    [Fact]
    public void WithSelect_BitStringVsBitString_StillMatches()
    {
        // Original path — both sides are bit-strings — must still work.
        var sel = Sig("sel", "01", 2);
        var y = Sig("y", "0", 1);
        var vars = new Interpreter.Vhdl.Analysis.AnalysisScope(new Interpreter.Vhdl.Analysis.DesignContext(), [sel, y]);   // a load of its own (v3.2.7 C3)
        var a = BuildAssignment("sel", "y", vars,
            ("'1'", new[] { "\"01\"" }),
            ("'0'", new[] { "others" }));

        Interpreter.Vhdl.Lowering.VhdlAssignments.Lower(a).Run(Interpreter.Ir.Values.EvalContext.Elaboration(vars.Design), scheduler: null);

        Assert.Equal("1", y.Value);
    }
}
