using Kmila.Shared.Services.Flow;
using Xunit;

namespace Kmila.Shared.Tests.Flow;

/// <summary>
/// The flow diagram built from the IR (v3.2.4 F): units, processes, concurrent statements,
/// decisions, switches and loops as the user wrote them, and the PlantUML and Mermaid drawings.
/// </summary>
public class FlowModelTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity flowy is
          port (clk : in std_logic; sel : in std_logic_vector(1 downto 0); a, b : in std_logic; y, z : out std_logic;
                v : out std_logic_vector(3 downto 0));
        end entity;
        architecture rtl of flowy is
          procedure note(signal s : in std_logic) is
          begin
            report "seen";
          end procedure;
        begin
          with sel select z <= a when "00", b when "01", '0' when others;
          assert a = '1' or b = '1' report "both low";
          note(a);
          g : for i in 0 to 3 generate
            v(i) <= a;
          end generate;
          p : process (clk)
          begin
            if rising_edge(clk) then
              case sel is
                when "00" => y <= a;
                when "01" | "10" => y <= b;
                when others => null;
              end case;
            elsif a = '1' then
              y <= '0';
            else
              for i in 0 to 1 loop
                y <= b;
              end loop;
            end if;
          end process;
        end architecture;
        entity lonely is
          port (q : out std_logic);
        end entity;
        """;

    private static FlowDiagram Flow()
    {
        var unit = TestDesigns.Parse(Design);
        return FlowModelBuilder.Build(unit.Entities.Select(unit.IrOf));
    }

    [Fact]
    public void Each_unit_lists_its_concurrent_items_with_generates_unrolled()
    {
        var flow = Flow();
        Assert.True(flow.Units.Select(u => (u.Entity, u.Body)).SequenceEqual([("flowy", "rtl"), ("lonely", "(arch)")]),
            $"units: [{string.Join(", ", flow.Units.Select(u => $"{u.Entity}/{u.Body}"))}]");
        var items = flow.Units[0].Items;
        var texts = items.OfType<FlowConcurrent>().Select(c => c.Text).ToList();
        Assert.True(texts.Count(t => t == "v ( i ) <= a") == 4,
            $"the generate must give 4 concurrent assignments; concurrent items: [{string.Join(" | ", texts)}]");
        Assert.True(texts.Contains("with sel select z <= … (3 branches)"), $"F1: the selected assignment shows its 3 alternatives; got [{string.Join(" | ", texts)}]");
        Assert.True(texts.Any(t => t.StartsWith("assert a = '1' or b = '1'", StringComparison.Ordinal)), $"the concurrent assert shows its text; got [{string.Join(" | ", texts)}]");
        Assert.True(texts.Contains("note(a)"), $"the concurrent call shows its text; got [{string.Join(" | ", texts)}]");
        Assert.True(flow.Units[1].Items.Count == 0, $"an entity without architecture has no items, got {flow.Units[1].Items.Count}");
    }

    [Fact]
    public void A_process_body_keeps_its_decisions_switches_and_loops()
    {
        var process = Flow().Units[0].Items.OfType<FlowProcess>().Single();
        Assert.True(process.Sensitivity.SequenceEqual(["clk"]), $"sensitivity: [{string.Join(", ", process.Sensitivity)}]");
        var decision = Assert.IsType<FlowDecision>(process.Body.Single());
        Assert.True(decision.Branches.Select(b => b.Condition).SequenceEqual(["rising_edge ( clk )", "a = '1'", null]),
            $"branches: [{string.Join(" | ", decision.Branches.Select(b => b.Condition ?? "else"))}]");
        var sw = Assert.IsType<FlowSwitch>(decision.Branches[0].Body.Single());
        Assert.True(sw.Selector == "sel" && sw.Cases.Select(c => c.Label).SequenceEqual(["\"00\"", "\"01\" | \"10\"", "others"]) && sw.Cases[2].IsOthers,
            $"case: selector '{sw.Selector}', cases [{string.Join(" ; ", sw.Cases.Select(c => c.Label))}]");
        Assert.True(sw.Cases[2].Body.Single() is FlowStep { Text: "null" }, $"when others => null: {sw.Cases[2].Body.Single()}");
        var loop = Assert.IsType<FlowLoop>(decision.Branches[2].Body.Single());
        Assert.True(loop.Kind == FlowLoopKind.For && loop.Body.Single() is FlowStep { Text: "y <= b;" } or FlowStep { Text: "y <= b" },
            $"for loop: {loop.Kind}, body [{string.Join(" | ", loop.Body)}]");
    }

    [Fact]
    public void PlantUml_draws_partitions_forks_and_control_flow()
    {
        string puml = PlantUmlFlowRenderer.Render(Flow());
        string[] expected =
        [
            "@startuml",
            "partition \"entity flowy / architecture rtl\" {",
            "  fork",
            "    :with sel select z <= … (3 branches);",
            "    :assert a = '1' or b = '1';",
            "    :note(a);",
            "    partition \"process #8 (sensitive to: clk)\" {",
            "      if (\"rising_edge ( clk )\") then (yes)",
            "        switch (\"sel\")",
            "        case (\"'01' | '10'\")",
            "        case (\"others\")",
            "      elseif (\"a = '1'\") then (yes)",
            "      else (no)",
            "        repeat :for;",
            "        repeat while (\"for iter\")",
            "      endif",
            "  end fork",
            "partition \"entity lonely / architecture (arch)\" {",
            "@enduml",
        ];
        var lines = puml.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        foreach (var line in expected)
            Assert.True(lines.Contains(line), $"PlantUML must contain the line «{line}»; got:\n{puml}");
    }

    [Fact]
    public void Mermaid_draws_one_subgraph_per_unit_with_its_decisions()
    {
        string mermaid = MermaidFlowRenderer.Render(Flow(), FlowLabels.English);
        Assert.True(mermaid.StartsWith("flowchart TB", StringComparison.Ordinal), $"header: {mermaid[..Math.Min(40, mermaid.Length)]}");
        foreach (var piece in new[] { "subgraph e1[\"entity flowy\"]", "[\"architecture rtl\"]:::arch", "{{\"if rising_edge ( clk )\"}}:::cond",
                     "{{\"case sel\"}}:::cond", "|\"others\"|", "[/\"for loop\"/]:::loop", "subgraph", "entity lonely" })
            Assert.True(mermaid.Contains(piece, StringComparison.Ordinal), $"Mermaid must contain «{piece}»; got:\n{mermaid}");
    }
}
