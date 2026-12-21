using Interpreter.Ir;
using Kmila.Frontend;
using Interpreter.Vhdl.Lowering;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// v3.2.5 D3: a stimulus or an initial value arrives as text (UI, API, CLI) and becomes a value in
/// the design's front-end (<see cref="IHdlFrontend.ParseValue"/>); the engine takes values. The VHDL
/// front-end drops the quotes of a std_logic or logic-vector literal, as the port's object does, and
/// keeps any other text as written, so a run takes the same value as before.
/// </summary>
public class ParseValueTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity pv is
          port (b : in std_logic; v : in std_logic_vector(3 downto 0); n : in integer; q : out std_logic);
        end entity;
        architecture rtl of pv is
        begin
          q <= b;
        end architecture;
        """;

    private static (IHdlFrontend Frontend, IrDesign Design) Load()
    {
        var unit = EngineFixture.AnalyzeSource(Design);
        unit.ThrowIfFailed();
        var ir = unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
        return (Frontends.For(ir), ir);
    }

    [Theory]
    [InlineData("b", "'1'", IrValueKind.Logic, "1")]
    [InlineData("b", "0", IrValueKind.Logic, "0")]
    [InlineData("v", "\"0101\"", IrValueKind.Vector, "0101")]
    [InlineData("v", "1100", IrValueKind.Vector, "1100")]
    [InlineData("n", "42", IrValueKind.Integer, "42")]
    public void A_literal_becomes_the_value_its_port_reads(string port, string text, IrValueKind kind, string value)
    {
        var (frontend, design) = Load();
        var v = frontend.ParseValue(design.Ports.Single(p => p.Name == port), null, text);
        Assert.True(v.Kind == kind && v.ToString() == value,
            $"port {port}, text {text}: expected {kind} \"{value}\", got {v.Kind} \"{v}\"");
    }

    [Fact]
    public void A_part_of_a_port_keeps_its_text()
    {
        var (frontend, design) = Load();
        var target = frontend.ResolvePort(design, "v(2)") ?? throw new InvalidOperationException("v(2) should resolve to a part of port v");
        var v = frontend.ParseValue(target.Port, target.Part, "'1'");
        Assert.True(v.ToString() == "'1'", $"a part's value keeps the text as written until its target writes values (D5); got {v.Kind} \"{v}\"");
    }

    [Fact]
    public void The_design_names_the_language_of_its_front_end()
    {
        var (frontend, design) = Load();
        Assert.True(design.Language == HdlLanguages.Vhdl.Id && frontend.Language.Id == HdlLanguages.Vhdl.Id && VhdlDesignAdapter.LanguageId == HdlLanguages.Vhdl.Id,
            $"the VHDL adapter's language id ({VhdlDesignAdapter.LanguageId}), the design's ({design.Language}) and the front-end's ({frontend.Language.Id}) should all be \"{HdlLanguages.Vhdl.Id}\"");
    }
}
