using Parser.Models;
using Interpreter.Vhdl.Analysis;

namespace Interpreter.Tests;

/// <summary>
/// Regression coverage for the typo-in-port-type strictness in
/// <see cref="VariableSyntetizer"/>. Mirrors the negative fixtures the
/// standalone Parser module runs from its <c>Program.cs</c>, but exercises
/// the path the App actually takes (Entity.Syntetize → VariableSyntetizer),
/// which previously silently swallowed unknown port types and let
/// <c>STDLOGIC</c> / <c>STD_LGIC</c> through.
/// </summary>
public static class PortStrictnessTests
{
    /// <summary>
    /// Runs every port-strictness test in sequence, printing pass/fail for each.
    /// </summary>
    /// <returns>The number of tests that failed.</returns>
    public static int RunAllTests()
    {
        int failed = 0;
        Console.WriteLine("=== Port Strictness Tests ===");

        var tests = new (string Name, Func<bool> Run)[]
        {
            ("STDLOGIC (missing underscore) runs as std_logic, GHDL-rejected with suggestion", Test_StdLogicTypo),
            ("STD_LGIC (missing letter) runs as std_logic, GHDL-rejected with suggestion",     Test_StdLgicTypo),
            ("Real user-defined types still pass through",                Test_UserDefinedTypePasses),
            ("Diagnostic column lands on the typo, not on whitespace",    Test_DiagnosticColumnIsCharOffset),
        };

        foreach (var (name, run) in tests)
        {
            try
            {
                bool ok = run();
                Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}");
                if (!ok) failed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [FAIL] {name} — exception: {ex.GetType().Name}: {ex.Message}");
                failed++;
            }
        }

        Console.WriteLine($"Results: {tests.Length - failed} passed, {failed} failed");
        return failed;
    }

    private static bool Test_StdLogicTypo() => ExpectNoticeWithSuggestion(
        EntityLines("foo", "clk : in STDLOGIC"),
        expectedHint: "std_logic");

    private static bool Test_StdLgicTypo() => ExpectNoticeWithSuggestion(
        EntityLines("foo", "clk : in STD_LGIC"),
        expectedHint: "std_logic");

    private static bool Test_UserDefinedTypePasses()
    {
        // A type name that's far from any canonical name (Levenshtein > 2)
        // must pass through unchallenged — strictness is for typos, not for
        // rejecting custom types the simulator can't yet model.
        try
        {
            var entity = new Entity(new Interpreter.Vhdl.Analysis.DesignContext());
            entity.Syntetize(EntityLines("foo", "data : in my_custom_bus_t"));
            return true; // parsed without throwing — desired behaviour
        }
        catch (ParserException) { /* rejected: the case reports it as a failure */ return false; }
    }

    private static bool Test_DiagnosticColumnIsCharOffset()
    {
        // Mimics the user's repro: a leading-indented port-list line where
        // STDLOGIC is the 4th token but sits at character column 18+.
        // Without the source-aware overload, Diagnostic would point at
        // character column 4 (whitespace) and the Monaco squiggle would
        // appear on "bit2" instead of "STDLOGIC".
        const string source =
            "entity foo is\n" +
            "  port (\n" +
            "    bit2   : out STDLOGIC\n" +
            "  );\n" +
            "end foo;";

        try
        {
            var lines = source.Split('\n');
            var entityLines = new List<(int sourceLine, string text)>();
            for (int i = 0; i < lines.Length; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0) continue;
                entityLines.Add((i, t));
            }

            var design = new Interpreter.Vhdl.Analysis.DesignContext();   // a load of its own (v3.2.7 C3)
            var e = new Entity(design);
            e.Syntetize(entityLines);
            // Rule 26 (v3.2.5 I4g): it runs as std_logic and the notice is placed on the typo.
            var entry = design.Diagnostics.Entries.Single(n => n.Code == "GHDL-UNKNOWN-TYPE");
            var diag = entry.ToDiagnostic().OnText(entry.Subject, source);
            // Line "    bit2   : out STDLOGIC": STDLOGIC starts at character
            // index 17 → 1-based column 18.
            const string offending = "    bit2   : out STDLOGIC";
            var expectedStart = offending.IndexOf("STDLOGIC", StringComparison.Ordinal) + 1;
            bool ok = diag.Line == 3 && diag.StartColumn == expectedStart && diag.EndColumn == expectedStart + "STDLOGIC".Length;
            if (!ok) Console.WriteLine($"    expected the notice at 3:{expectedStart}-{expectedStart + 8} (on STDLOGIC), got {diag.Line}:{diag.StartColumn}-{diag.EndColumn}");
            return ok;
        }
        catch (ParserException ex)
        {
            Console.WriteLine($"    rule 26: the port type typo must run, it was rejected: {ex.Message}");
            return false;
        }
    }

    // Rule 26 (v3.2.5 I4g): the port runs with the suggested type and the conformance notice
    // says GHDL's cause and the suggestion.
    private static bool ExpectNoticeWithSuggestion(
        IReadOnlyList<(int sourceLine, string text)> lines,
        string expectedHint)
    {
        var design = new Interpreter.Vhdl.Analysis.DesignContext();   // a load of its own (v3.2.7 C3)
        var entity = new Entity(design);
        entity.Syntetize(lines);   // a rejection propagates and fails the case with its message
        var notice = design.Diagnostics.Entries.FirstOrDefault(n => n.Code == "GHDL-UNKNOWN-TYPE");
        bool ok = notice is not null
                  && notice.Message.Contains($"did you mean '{expectedHint}'", StringComparison.OrdinalIgnoreCase)
                  && entity.Ports.Any(p => p.Type == Parser.Models.Constants.DATATYPES.STD_LOGIC);
        if (!ok) Console.WriteLine($"    expected a GHDL-UNKNOWN-TYPE notice suggesting '{expectedHint}' and a std_logic port; got: {notice?.Message ?? "no notice"}; ports: {string.Join(", ", entity.Ports.Select(p => $"{p.Name}:{p.Type}"))}");
        return ok;
    }

    private static IReadOnlyList<(int sourceLine, string text)> EntityLines(
        string name, string portDecl)
    {
        return new List<(int, string)>
        {
            (1, $"entity {name} is"),
            (2, "port ("),
            (3, $"  {portDecl}"),
            (4, ");"),
            (5, $"end {name};"),
        };
    }
}
