using Interpreter.Services;
using Kmila.Shared.Services;
using Parser.Models;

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
}
