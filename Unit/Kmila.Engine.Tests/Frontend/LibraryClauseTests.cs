using Kmila.Frontend;
using LibraryCompiler.Services;
using Parser.Models;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// A <c>use</c> clause of a unit the library does not have (UI queue M1): the error is at the clause — file, line and
/// column, as GHDL 6.0.0's <c>M1_numerstd.vhd:3:10:error: unit "numerstd" not found in library "ieee"</c> — in the
/// App's library preparation (which stops the build) and in the analysis (a warning a run goes on with, rule 26; an
/// error for <c>kmila check</c>). The design is <c>Documentacion/handoffs/repros_ui/M1_numerstd.vhd</c> verbatim.
/// </summary>
public sealed class LibraryClauseTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kmila-lib-" + Guid.NewGuid().ToString("N"));

    public LibraryClauseTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
    }

    private const string Numerstd = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.NUMERSTD.all;

        entity m1 is
          port (a : in std_logic; y : out std_logic);
        end entity;

        architecture rtl of m1 is
        begin
          y <= a;
        end architecture;
        """;

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>The file analysed as the one source of a project, in a load of its own (scanned, then parsed).</summary>
    private static ParsedUnit AnalyzeAlone(string path) => Frontends.For(HdlLanguages.Vhdl).AnalyzeEach([path]).Single().Unit;

    [Fact]
    public async Task M1_preparing_the_libraries_stops_at_the_use_clause_of_an_unknown_ieee_unit()
    {
        var path = Write("M1_numerstd.vhd", Numerstd);
        var compiler = new LibraryCompiler.Services.LibraryCompiler(
            new LibraryCompilerOptions(OpenLibrarySource: (_, _) => Task.FromResult<Stream?>(null)));

        var ex = await Assert.ThrowsAsync<ParserException>(() => Frontends.For(HdlLanguages.Vhdl).PrepareLibrariesAsync(compiler, [path]));

        Assert.True(ex.File == path && ex.Line == 3 && ex.Column == 10,
            $"M1_numerstd.vhd: expected the error at {path}:3:10 (GHDL 6.0.0), got {ex.File}:{ex.Line}:{ex.Column} «{ex.Message}»");
        Assert.True(ex.Reason.Contains("unit \"numerstd\" not found in library \"ieee\"", StringComparison.Ordinal)
                    && ex.Reason.Contains("numeric_std", StringComparison.Ordinal),
            $"M1_numerstd.vhd: expected GHDL's reason and the nearest unit (numeric_std), got «{ex.Reason}»");
    }

    [Fact]
    public void M1_the_analysis_places_an_unknown_ieee_unit_as_a_form_GHDL_rejects()
    {
        var unit = AnalyzeAlone(Write("M1_numerstd.vhd", Numerstd));

        var found = unit.Diagnostics.Where(d => d.Code == "GHDL-UNKNOWN-UNIT").ToList();
        Assert.True(found.Count == 1 && found[0].Line == 3 && found[0].StartColumn == 10 && found[0].GhdlRejects
                    && found[0].Severity == DiagnosticSeverity.Warning,
            $"M1_numerstd.vhd: expected one GHDL-UNKNOWN-UNIT warning at 3:10 that GHDL rejects, got " +
            $"[{string.Join(" | ", unit.Diagnostics.Select(d => $"{d.Code} {d.Severity} {d.Line}:{d.StartColumn} {d.Message}"))}]");
    }

    [Fact]
    public void M1_a_unit_GHDLs_ieee_library_has_gives_no_notice()
    {
        // std_logic_misc is in GHDL's ieee library (Synopsys) though Kmila has no copy to compile: analysing it is no error.
        var unit = AnalyzeAlone(Write("misc.vhd", Numerstd.Replace("NUMERSTD", "std_logic_misc", StringComparison.Ordinal)));

        Assert.True(!unit.Diagnostics.Any(d => d.Code == "GHDL-UNKNOWN-UNIT"),
            $"misc.vhd: expected no GHDL-UNKNOWN-UNIT for ieee.std_logic_misc, got " +
            $"[{string.Join(" | ", unit.Diagnostics.Select(d => $"{d.Code} {d.Line}:{d.StartColumn} {d.Message}"))}]");
    }
}
