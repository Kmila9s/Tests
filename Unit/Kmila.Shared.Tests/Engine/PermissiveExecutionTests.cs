using Kmila.Shared.Services;
using Parser.Models;
using Interpreter.Engine;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 I (rule 26): a form GHDL rejects but whose intent is clear runs, with a diagnostic that
/// says what GHDL rejects and how Kmila ran it — a warning when simulating, an error for the
/// strict validator (<see cref="Diagnostic.AsValidated"/>, <c>kmila check</c>). Each failure shows
/// the diagnostics and the values.
/// </summary>
public class PermissiveExecutionTests
{
    // `if v = (others => '0')`: GHDL — «'others' choice not allowed for an aggregate in this context».
    private const string OthersInComparison = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity others_cmp is
          port (v : in std_logic_vector(3 downto 0); z : out std_logic);
        end entity;
        architecture rtl of others_cmp is
        begin
          process (v)
          begin
            if v = (others => '0') then z <= '1'; else z <= '0'; end if;
          end process;
        end architecture;
        """;

    [Fact]
    public void An_others_aggregate_compared_with_a_vector_runs_with_its_width_and_says_GHDL_rejects_it()
    {
        var design = TestDesigns.Load(OthersInComparison, "others_cmp");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("others_cmp.vhdl")));
        var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-OTHERS-CONTEXT");
        Assert.True(notice is { GhdlRejects: true, Severity: DiagnosticSeverity.Warning, Line: 10 },
            $"expected one GHDL-OTHERS-CONTEXT warning at line 10 marked GhdlRejects; the unit has:\n{shown}");
        Assert.True(notice!.Message.Contains("'others' choice not allowed", StringComparison.Ordinal) && notice.Message.Contains("4 bits", StringComparison.Ordinal),
            $"the notice must quote GHDL and say the width Kmila used: {notice.Message}");
        Assert.True(notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"the strict validator must report it as an error, got {notice.AsValidated().Severity}");
    }

    [Theory]
    [InlineData("0000", '1')]
    [InlineData("0100", '0')]
    public async Task The_comparison_with_an_others_aggregate_reads_every_bit_of_the_vector(string v, char z)
    {
        var top = TestDesigns.LoadTop(OthersInComparison, "others_cmp");
        var config = StimulusBuilder.BuildConfig(top,
            [new Models.PortMomentConfiguration { PortName = "v", Values = [new Models.PortMomentValue { Time = 0, TimeScale = "NS", Value = v }] }],
            totalNs: 10, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run failed: {runner.Error}");
        var zSignal = runner.Engine!.History.ExportToVcd("others_cmp");
        string last = zSignal.Split('\n').Last(l => l.Length > 1 && (l[0] is '0' or '1' or 'U' or 'X') && !l.StartsWith("b", StringComparison.Ordinal));
        Assert.True(last[0] == z, $"with v = {v}, z should end '{z}' (v = 0000 only when every bit is 0); the VCD ends with '{last}':\n{zSignal}");
    }

    // A function body with text that has no meaning (`after` inside an aggregate): the design runs,
    // the call reads 'U' and the error points at the body, not at the call.
    private const string BrokenBody = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity broken_body is
          port (a : in std_logic_vector(3 downto 0); y : out std_logic_vector(3 downto 0); k : out std_logic);
        end entity;
        architecture rtl of broken_body is
          subtype nibble is std_logic_vector(3 downto 0);
          function shifted(x : nibble) return nibble is
          begin
            return (x & (others => '0') after 1);
          end function;
        begin
          y <= shifted(a);
          k <= a(0);
        end architecture;
        """;

    [Fact]
    public async Task A_broken_function_body_does_not_stop_the_design_and_its_calls_read_U()
    {
        var design = TestDesigns.Load(BrokenBody, "broken_body");
        Assert.True(design.Error is null, $"rule 26: the design must load; it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("broken_body.vhdl")));
        var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == "BROKEN-BODY");
        Assert.True(notice is { GhdlRejects: true, Severity: DiagnosticSeverity.Error, Line: 10 },
            $"expected one BROKEN-BODY error at the body's line 10 (not at the call); the unit has:\n{shown}");

        var config = StimulusBuilder.BuildConfig(design.Ir!,
            [new Models.PortMomentConfiguration { PortName = "a", Values = [new Models.PortMomentValue { Time = 0, TimeScale = "NS", Value = "0101" }] }],
            totalNs: 10, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run must go on: {runner.Error}");
        string vcd = runner.Engine!.History.ExportToVcd("broken_body");
        Assert.True(vcd.Contains("bUUUU", StringComparison.Ordinal), $"y = shifted(a) must read UUUU (the broken call's unknown value):\n{vcd}");
    }

    // G144 (v3.2.6): `others` outside an aggregate choice — GHDL: «unexpected token 'others' in a primary».
    private const string OthersPrimary = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity others_primary is
          port (clk : in std_logic; matrix : out std_logic_vector(9 downto 0));
        end entity;
        architecture rtl of others_primary is
        begin
          matrix <= others(9 downto 0);
        end architecture;
        """;

    [Fact]
    public void Others_as_a_primary_loads_reads_U_and_is_an_error_for_the_strict_validator()
    {
        var design = TestDesigns.Load(OthersPrimary, "others_primary");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("others_primary.vhdl")));
        var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-OTHERS-PRIMARY");
        Assert.True(notice is { GhdlRejects: true, Line: 8 },
            $"expected one GHDL-OTHERS-PRIMARY notice at line 8 marked GhdlRejects; the unit has:\n{shown}");
        Assert.True(notice!.Message.Contains("unexpected token 'others' in a primary", StringComparison.Ordinal) && notice.Message.Contains("'U'", StringComparison.Ordinal),
            $"the notice must quote GHDL and say Kmila reads 'U': {notice.Message}");
        Assert.True(notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"the strict validator must report it as an error, got {notice.AsValidated().Severity}");
    }

    // G151 (v3.2.7 C6): an `others` aggregate as a standard function's argument has no index range —
    // GHDL 6.0.0: «8:15: 'others' choice not allowed for an aggregate in this context».
    private const string OthersNoShape = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity a1 is end entity;
        architecture sim of a1 is
          signal y : unsigned(7 downto 0);
        begin
          y <= resize((others => '0'), 8);
        end architecture;
        """;

    [Fact]
    public void An_others_aggregate_without_an_index_range_loads_and_is_an_error_for_the_strict_validator()
    {
        var design = TestDesigns.Load(OthersNoShape, "a1");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("a1.vhdl")));
        var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-OTHERS-NO-SHAPE");
        Assert.True(notice is { GhdlRejects: true, Line: 8 },
            $"expected one GHDL-OTHERS-NO-SHAPE notice at line 8 marked GhdlRejects (GHDL: 8:15); the unit has:\n{shown}");
        Assert.True(notice!.Message.Contains("LRM 9.3.3.3", StringComparison.Ordinal) && notice.Message.Contains("qualified aggregate", StringComparison.Ordinal),
            $"the notice must give the rule and what to write instead: {notice.Message}");
        Assert.True(notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"the strict validator must report it as an error, got {notice.AsValidated().Severity}");
    }

    [Fact]
    public async Task Others_as_a_primary_drives_U_on_every_bit()
    {
        var top = TestDesigns.LoadTop(OthersPrimary, "others_primary");
        var config = StimulusBuilder.BuildConfig(top, [], totalNs: 10, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run must not fail (rule 26), it failed: {runner.Error}");
        var vcd = runner.Engine!.History.ExportToVcd("others_primary");
        Assert.True(vcd.Contains("bUUUUUUUUUU ", StringComparison.Ordinal),
            $"matrix should be all 'U' (10 bits) when 'others' has no meaning; the VCD is:\n{vcd}");
    }

    // G140 (v3.2.6): GHDL — «an identifier cannot finish with '_'».
    private const string TrailingUnderscore = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity trailing_underscore is
          port (y : out integer);
        end entity;
        architecture rtl of trailing_underscore is
          signal sim_ : integer := 5;
        begin
          y <= sim_;
        end architecture;
        """;

    [Fact]
    public void An_identifier_that_ends_with_an_underscore_runs_and_is_an_error_for_the_strict_validator()
    {
        var design = TestDesigns.Load(TrailingUnderscore, "trailing_underscore");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("trailing_underscore.vhdl")));
        var lines = design.Unit.Diagnostics.Where(d => d.Code == "GHDL-IDENTIFIER-UNDERSCORE").Select(d => d.Line).Order().ToArray();
        Assert.True(lines.SequenceEqual([7, 9]),
            $"expected GHDL-IDENTIFIER-UNDERSCORE at lines 7 and 9 (declaration and use, as GHDL), got [{string.Join(", ", lines)}]; the unit has:\n{shown}");
        var notice = design.Unit.Diagnostics.First(d => d.Code == "GHDL-IDENTIFIER-UNDERSCORE");
        Assert.True(notice.GhdlRejects && notice.Message.Contains("an identifier cannot finish with '_'", StringComparison.Ordinal)
                    && notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"the notice must quote GHDL and be an error for the strict validator: {notice.Message} ({notice.AsValidated().Severity})");
    }

    // v3.2.7 C8: a package's names used without a use clause. GHDL 6.0.0: «no declaration for "k"» (31:10) and «… "inc"».
    private const string NotVisible = """
        library ieee;
        use ieee.std_logic_1164.all;
        package nv_pkg is
          constant K : integer := 5;
          function inc (x : integer) return integer;
        end package;
        package body nv_pkg is
          function inc (x : integer) return integer is
          begin
            return x + K;
          end function;
        end package body;
        library ieee;
        use ieee.std_logic_1164.all;
        entity novis is
        end entity;
        architecture sim of novis is
          signal a, b : integer := 0;
        begin
          process
          begin
            wait for 1 ns;
            a <= K;
            b <= inc(3);
            wait;
          end process;
        end architecture;
        """;

    [Fact]
    public async Task A_package_name_no_use_clause_makes_visible_runs_and_is_an_error_for_the_strict_validator()
    {
        var design = TestDesigns.Load(NotVisible, "novis");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("novis.vhdl")));
        foreach (var (name, line) in new[] { ("K", 23), ("inc", 24) })
        {
            var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-NOT-VISIBLE" && d.Line == line);
            Assert.True(notice is { GhdlRejects: true }, $"expected one GHDL-NOT-VISIBLE notice for \"{name}\" at line {line}; the unit has:\n{shown}");
            Assert.True(notice!.Message.Contains($"no declaration for \"{name}\"", StringComparison.Ordinal)
                        && notice.Message.Contains("use work.nv_pkg.all;", StringComparison.Ordinal),
                $"the notice must quote GHDL and give the fix: {notice.Message}");
            Assert.True(notice.AsValidated().Severity == DiagnosticSeverity.Error,
                $"the strict validator must report it as an error, got {notice.AsValidated().Severity}");
        }
        var top = TestDesigns.LoadTop(NotVisible, "novis");
        var config = StimulusBuilder.BuildConfig(top, [], totalNs: 5, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run must not fail (rule 26), it failed: {runner.Error}");
        var vcd = runner.Engine!.History.ExportToVcd("novis");
        Assert.True(vcd.Contains("b101 ", StringComparison.Ordinal) && vcd.Contains("b1000 ", StringComparison.Ordinal),
            $"a must read K = 5 and b must read inc(3) = 8, as in the package that declares them; the VCD is:\n{vcd}");
    }

    // v3.3.1 H (C8): a package's scalar subtype used without a use clause. The repro verbatim
    // (repros_gaps_2026-11-16/v327/c8_no_visible/novis.vhdl); GHDL 6.0.0: «no declaration for "small"» (28:18), "k" (31:10), "inc" (32:10).
    private const string NotVisibleSubtype = """
        -- C8: names of a package used without a use clause (GHDL: no declaration for ...).
        library ieee;
        use ieee.std_logic_1164.all;

        package nv_pkg is
          constant K : integer := 5;
          subtype small is integer range 0 to 15;
          function inc (x : integer) return integer;
        end package;

        package body nv_pkg is
          function inc (x : integer) return integer is
          begin
            return x + K;
          end function;
        end package body;

        library ieee;
        use ieee.std_logic_1164.all;

        entity novis is
        end entity;

        architecture sim of novis is
          signal a, b : integer := 0;
        begin
          process
            variable v : small := 0;
          begin
            wait for 1 ns;
            a <= K;
            b <= inc(3);
            v := 2;
            wait;
          end process;
        end architecture;
        """;

    [Fact]
    public async Task A_package_scalar_subtype_no_use_clause_makes_visible_is_reported_like_GHDL_and_runs()
    {
        var design = TestDesigns.Load(NotVisibleSubtype, "novis");
        Assert.True(design.Error is null, $"the design must load (rule 26), it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("novis.vhdl")));
        var lines = design.Unit.Diagnostics.Where(d => d.Code == "GHDL-NOT-VISIBLE").Select(d => d.Line).Order().ToList();
        Assert.True(lines.SequenceEqual([28, 31, 32]),
            $"expected GHDL-NOT-VISIBLE at lines 28 (small), 31 (K) and 32 (inc), as GHDL 6.0.0; got [{string.Join(", ", lines)}]; the unit has:\n{shown}");
        var small = design.Unit.Diagnostics.Single(d => d.Code == "GHDL-NOT-VISIBLE" && d.Line == 28);
        Assert.True(small.GhdlRejects && small.Message.Contains("no declaration for \"small\"", StringComparison.Ordinal)
                    && small.Message.Contains("use work.nv_pkg.all;", StringComparison.Ordinal)
                    && small.AsValidated().Severity == DiagnosticSeverity.Error,
            $"the notice for \"small\" must quote GHDL, give the fix and be an error for the strict validator: {small.Message} ({small.AsValidated().Severity})");
        var top = TestDesigns.LoadTop(NotVisibleSubtype, "novis");
        var config = StimulusBuilder.BuildConfig(top, [], totalNs: 5, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run must not fail (rule 26), it failed: {runner.Error}");
    }
}
