using Kmila.CLI.Services;
using Kmila.Frontend;
using Parser.Models;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.3, engine queue M18: a <c>use work.x</c> whose unit no file of the load declares is GHDL's «unit "x" not found in library
/// "work"», at the clause's line and column, an error for <c>kmila check</c> and a warning for a run, which goes on without it
/// (rule 26). A host adds what to do about a unit it knows (<see cref="UnitHints"/>: the board's <c>kmila_hw</c> in a head without
/// the board). Expected results: GHDL 6.0.0, in <c>Fixtures/V333/M18/README.md</c>.
/// </summary>
public class UnknownWorkUnitTests
{
    private const string Advice = "kmila_hw is the board's block library: copy it with Board > Copy the blocks to the project";

    private static string Fx(string name) => TestDesigns.FixturePath("V333", "M18", name);

    private static string Hw(string name) => TestDesigns.FixturePath("V333", "kmila_hw", name);

    private static string Shown(CheckReport r) =>
        string.Join("\n", r.Files.SelectMany(f => f.Diagnostics.Select(d => $"{d.Format(Path.GetFileName(f.File))} (subject: {d.Subject ?? "none"})")));

    private static List<(string File, Diagnostic D)> Errors(CheckReport r) =>
        [.. r.Files.SelectMany(f => f.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => (Path.GetFileName(d.File ?? f.File), d)))];

    [Theory]
    [InlineData(new[] { "uses_missing.vhd" }, "uses_missing.vhd", 3, 10, "unit \"missing_pkg\" not found in library \"work\"", "add the file that declares it")]
    [InlineData(new[] { "my_pkg.vhd", "uses_misspelled.vhd" }, "uses_misspelled.vhd", 3, 10, "unit \"my_pkgg\" not found in library \"work\"", "did you mean `use work.my_pkg`?")]
    public void The_check_rejects_a_use_of_a_unit_no_file_declares_as_GHDL(string[] names, string file, int line, int column, string ghdl, string whatToDo)
    {
        var report = CheckService.Check([.. names.Select(Fx)]);
        var errors = Errors(report);
        Assert.True(errors.Count == 1 && errors[0].File == file && errors[0].D.Line == line && errors[0].D.StartColumn == column
                    && errors[0].D.Code == "GHDL-UNKNOWN-UNIT" && errors[0].D.Message.StartsWith(ghdl, StringComparison.Ordinal)
                    && errors[0].D.Message.Contains(whatToDo, StringComparison.Ordinal),
            $"expected one GHDL-UNKNOWN-UNIT error at {file}:{line}:{column} starting «{ghdl}» (GHDL 6.0.0) and saying «{whatToDo}», got {errors.Count}:\n{Shown(report)}");
    }

    [Theory]
    [InlineData("my_pkg.vhd uses_my_pkg.vhd")]
    [InlineData("uses_work_all.vhd")]
    public void A_use_GHDL_accepts_gives_no_error(string files)
    {
        var names = files.Split(' ');
        var report = CheckService.Check([.. names.Select(Fx)]);
        Assert.True(Errors(report).Count == 0, $"GHDL 6.0.0 accepts {string.Join(" ", names)}; Kmila's check reported:\n{Shown(report)}");
    }

    [Fact]
    public void The_board_design_without_kmila_hw_is_rejected_at_its_use_and_accepted_with_it()
    {
        var alone = CheckService.Check([Hw("uart_probe.vhd")]);
        var errors = Errors(alone);
        Assert.True(errors.Count == 1 && errors[0].File == "uart_probe.vhd" && errors[0].D.Line == 6 && errors[0].D.StartColumn == 10
                    && errors[0].D.Subject == "kmila_hw",
            $"alone, uart_probe.vhd must have one error at 6:10 about kmila_hw (GHDL 6.0.0: unit \"kmila_hw\" not found in library \"work\"), got:\n{Shown(alone)}");

        var with = CheckService.Check([Hw("kmila_hw.vhd"), Hw("kmila_hw_models.vhd"), Hw("uart_probe.vhd")]);
        Assert.True(Errors(with).Count == 0, $"with kmila_hw.vhd and kmila_hw_models.vhd GHDL 6.0.0 accepts uart_probe.vhd; Kmila's check reported:\n{Shown(with)}");
    }

    [Fact]
    public void The_host_advice_is_added_to_the_use_and_to_the_instance_of_a_unit_it_knows()
    {
        var hints = new Dictionary<string, string> { ["KMILA_HW"] = Advice, ["kmila_uart"] = "kmila_uart is a block of kmila_hw" };
        var report = CheckService.Check([Hw("uart_probe.vhd")], hints);
        var all = report.Files.SelectMany(f => f.Diagnostics).ToList();
        var use = all.SingleOrDefault(d => d.Code == "GHDL-UNKNOWN-UNIT");
        var instance = all.SingleOrDefault(d => d.Code == "GHDL-UNBOUND");
        Assert.True(use is not null && use.Message.EndsWith(". " + Advice, StringComparison.Ordinal),
            $"the use of kmila_hw must end with the host's advice (matched ignoring case), got:\n{Shown(report)}");
        Assert.True(instance is not null && instance.Subject == "kmila_uart" && instance.Message.EndsWith(". kmila_uart is a block of kmila_hw", StringComparison.Ordinal),
            $"the unbound instance of kmila_uart must end with the host's advice for kmila_uart, got:\n{Shown(report)}");
    }

    [Fact]
    public void A_run_warns_with_the_host_advice_and_goes_on_without_the_unit()
    {
        var files = new[] { Hw("uart_probe.vhd") };
        var design = Frontends.ForSources(files).LoadDesign(new DesignRequest
        {
            Files = files, Entry = "uart_probe", Elaborate = true, UnitHints = new Dictionary<string, string> { ["kmila_hw"] = Advice },
        });
        var shown = string.Join("\n", design.Diagnostics.Select(d => d.Format("uart_probe.vhd")));
        Assert.True(design.Error is null, $"a run goes on without the unit (rule 26), but the load failed: {design.Error}\n{shown}");
        var use = design.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-UNKNOWN-UNIT");
        Assert.True(use is { Severity: DiagnosticSeverity.Warning, GhdlRejects: true, Line: 6 } && use.Message.EndsWith(". " + Advice, StringComparison.Ordinal),
            $"the run must warn at uart_probe.vhd:6 (an error only for the check) with the host's advice, got:\n{shown}");
    }

    [Fact]
    public void Analysing_with_the_sources_the_host_carries_finds_their_units()
    {
        // M19: AnalyzeEach (kmila check with a board) analyses the implicit sources with the files, as LoadDesign does.
        ImplicitSource[] board =
        [
            new("kmila_hw.vhd", File.ReadAllText(Hw("kmila_hw.vhd")), "kmila_hw of the test"),
            new("kmila_hw_models.vhd", File.ReadAllText(Hw("kmila_hw_models.vhd")), "kmila_hw of the test"),
        ];
        var file = Hw("uart_probe.vhd");
        var (analysed, unit) = Frontends.ForSources([file]).AnalyzeEach([file], board).Single();
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("uart_probe.vhd")));
        Assert.True(analysed == file && unit.Error is null && !unit.Diagnostics.Any(d => d.Code is "GHDL-UNKNOWN-UNIT" or "SCAN-INCOMPLETE"),
            $"with kmila_hw carried by the host, uart_probe.vhd must analyse without «not found» nor scan warnings (only it returned), got {analysed}:\n{shown}");
    }

    [Fact]
    public void A_text_parsed_without_its_project_does_not_check_work()
    {
        // Its other files are unknown: the package may be in one of them (DesignLoad.DeclaredUnits is null).
        var unit = Frontends.ForPath(Fx("uses_my_pkg.vhd")).ParseSource(File.ReadAllText(Fx("uses_my_pkg.vhd")));
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("uses_my_pkg.vhd")));
        Assert.True(!unit.Diagnostics.Any(d => d.Code == "GHDL-UNKNOWN-UNIT"),
            $"a text parsed on its own must not report its work units as missing, got:\n{shown}");
    }
}
