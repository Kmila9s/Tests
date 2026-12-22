namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.2 D: what a run prints from inside a hierarchy, as GHDL 6 prints it (the models of KmilaHardware hw-e6 found these;
/// repros in <c>Documentacion/handoffs/repros_gaps_2026-11-16/v332/d_hw</c>). The waveforms of the same causes (H1, H2, H5)
/// are fixtures with GHDL's golden (<c>gaps/d-*</c>).
/// </summary>
public sealed class HierarchyMessagesTests
{
    private const string Hstring = """
        library ieee; use ieee.std_logic_1164.all;
        entity h3 is end;
        architecture a of h3 is
        begin
          process
            type byte_array is array (0 to 3) of std_logic_vector(7 downto 0);
            variable q : byte_array := (x"4B", x"01", x"02", x"03");
            variable i : natural := 1;
          begin
            report "first 0x" & to_hstring(q(0)) & ", then 0x" & to_hstring(q((i + 2) mod 4));
            wait;
          end process;
        end;
        """;

    private const string Leaf = """
        entity h4_leaf is end;
        architecture a of h4_leaf is
        begin
          process
          begin
            wait for 1 ns;
            report "inside the leaf";
            wait;
          end process;
        end;
        """;

    private const string LeafTop = """
        entity h4 is end;
        architecture a of h4 is
        begin
          u : entity work.h4_leaf;
        end;
        """;

    private const string Unbound = """
        library ieee; use ieee.std_logic_1164.all;
        entity ub is end;
        architecture x of ub is
          component nobody is port (a : in std_logic); end component;
          signal s : std_logic := '0';
        begin
          u : nobody port map (a => s);
        end;
        """;

    private static string Reports(Kmila.Shared.Services.Api.HeadlessRunResult run) =>
        string.Join("\n", run.Log.Where(l => l.StartsWith("[report]", StringComparison.Ordinal)));

    /// <summary>H3: <c>to_hstring</c> of an element of an array of vectors, also with a computed index.</summary>
    [Fact]
    public async Task A_report_renders_to_hstring_of_an_array_element()
    {
        var run = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["h3.vhdl"] = Hstring }, "h3", 5);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        // GHDL 6: h3_report_to_hstring.vhdl:11:5:@0ms:(report note): first 0x4B, then 0x03
        Assert.True(Reports(run).Contains("h3.vhdl:10:@0ms:(report note): first 0x4B, then 0x03", StringComparison.Ordinal),
            $"GHDL prints \"first 0x4B, then 0x03\" at line 10; Kmila printed:\n{Reports(run)}");
    }

    /// <summary>H4 and H5: a report of an instance without a port map runs, at its own file and line.</summary>
    [Fact]
    public async Task A_report_of_an_instance_names_its_own_file_and_line()
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["h4_leaf.vhdl"] = Leaf, ["h4.vhdl"] = LeafTop }, "h4", 5, order: ["h4_leaf.vhdl", "h4.vhdl"]);
        Assert.True(run.EngineError is null, $"the run must not fail: {run.EngineError}");
        // GHDL 6: h4_leaf.vhdl:8:5:@1ns:(report note): inside the leaf
        Assert.True(Reports(run).Contains("h4_leaf.vhdl:7:@1ns:(report note): inside the leaf", StringComparison.Ordinal),
            $"the instance u (no port map) must run and its report name h4_leaf.vhdl:7, as GHDL; Kmila printed:\n{Reports(run)}\nlog:\n{string.Join("\n", run.Log)}");
    }

    /// <summary>Rule 25: an instance whose unit was not loaded does not run, and the run says so where GHDL does (-Wbinding).</summary>
    [Fact]
    public async Task An_instance_of_a_unit_not_loaded_is_reported_as_GHDL_does()
    {
        var run = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["ub.vhdl"] = Unbound }, "ub", 5);
        Assert.True(run.EngineError is null, $"the run goes on (GHDL warns and runs): {run.EngineError}");
        var notice = run.Notices.FirstOrDefault(n => n.Code == "GHDL-UNBOUND");
        // GHDL 6: unbound.vhdl:7:3:warning: instance "u" of component "nobody" is not bound [-Wbinding]
        Assert.True(notice is { Line: 7, StartColumn: 3 } && notice.Message.Contains("instance \"u\" of component \"nobody\" is not bound", StringComparison.Ordinal),
            $"expected the warning GHDL-UNBOUND at 7:3 (instance \"u\" of component \"nobody\" is not bound); the run's notices:\n{string.Join("\n", run.Notices.Select(n => n.Format("ub.vhdl")))}");
    }
}
