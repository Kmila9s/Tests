using Parser.Models;

namespace Kmila.Shared.Tests;

// Regression coverage for the Debugger line-scanner's architecture/entity end
// handling (2026-10-20 follow-up). Three previously-wrong behaviors:
//   * a mismatched explicit `end architecture <label>;` was silently accepted
//     (the label was ignored) — then a clear error; since v3.2.5 I (rule 26) it
//     runs and the validator reports GHDL's «misspelling» at the end line;
//   * a valid bare `end;` was wrongly rejected ("no entity parsed");
//   * a valid end line with a trailing `-- comment` was not recognized (the
//     ';' the scanner keys on was hidden by the comment).
// Drives the real build-path parser (Debugger.Repositories.Parser.ParseFile).
public class ScannerEndHandlingTests
{
    private static Kmila.Frontend.ParsedUnit ParseSource(string vhdl) => TestDesigns.Parse(vhdl);

    private const string Ent =
        "library IEEE;\nuse IEEE.STD_LOGIC_1164.ALL;\n" +
        "entity dut is\n    port (a : in std_logic; y : out std_logic);\nend entity dut;\n";

    [Fact]
    public void MismatchedExplicitEndLabel_RunsAndIsReportedAsGhdlRejected()
    {
        var vhdl = Ent +
            "architecture Behavioral of dut is\nbegin\n    y <= a;\n" +
            "end architecture Behavoral;\n";   // misspelled label, line 9
        var unit = ParseSource(vhdl);
        Assert.Contains(unit.Entities, e => e.Architecture != null);
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("dut.vhdl")));
        Assert.True(unit.Diagnostics.Any(d => d.GhdlRejects && d.Line == 9 && d.Message.Contains("misspelling, \"Behavioral\" expected")
                                              && d.AsValidated().Severity == DiagnosticSeverity.Error),
            $"expected GHDL's «misspelling, \"Behavioral\" expected» at line 9 as a conformance error; the unit has:\n{shown}");
    }

    [Fact]
    public void BareEnd_IsAccepted()
    {
        var vhdl =
            "library IEEE;\nuse IEEE.STD_LOGIC_1164.ALL;\n" +
            "entity dut is\n    port (a : in std_logic; y : out std_logic);\nend;\n" +
            "architecture rtl of dut is\nbegin\n    y <= a;\nend;\n";
        var parser = ParseSource(vhdl);
        Assert.Contains(parser.Entities, e => e.Architecture != null);
    }

    [Fact]
    public void TrailingCommentOnEndLine_IsAccepted()
    {
        var vhdl = Ent +
            "architecture Behavioral of dut is\nbegin\n    y <= a;\n" +
            "end architecture Behavioral;  -- closes the architecture\n";
        var parser = ParseSource(vhdl);
        Assert.Contains(parser.Entities, e => e.Architecture != null);
    }

    [Fact]
    public void OneLineEntity_IsAccepted()
    {
        // Covers the item-7 fix: a one-line `entity … ; end entity …;` used to
        // report "no entity parsed". The architecture is kept multi-line here —
        // one-line *architectures* are a separate, still-open scanner gap.
        var vhdl =
            "library IEEE; use IEEE.STD_LOGIC_1164.ALL;\n" +
            "entity ol is port (a : in std_logic; y : out std_logic); end entity ol;\n" +
            "architecture rtl of ol is\nbegin\n    y <= a;\nend architecture rtl;\n";
        var parser = ParseSource(vhdl);
        Assert.Contains(parser.Entities, e => e.Architecture != null);
    }

    [Fact]
    public void OneLineArchitecture_IsAccepted()
    {
        // The whole architecture (declaration, body and closing 'end') on one
        // line used to leave the entity without an architecture.
        var vhdl =
            "library IEEE; use IEEE.STD_LOGIC_1164.ALL;\n" +
            "entity ol is port (a : in std_logic; y : out std_logic); end entity ol;\n" +
            "architecture rtl of ol is begin y <= a; end architecture rtl;\n";
        var parser = ParseSource(vhdl);
        Assert.Contains(parser.Entities, e => e.Architecture != null);
    }
}
