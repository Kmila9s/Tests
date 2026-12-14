using Parser.Models;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.8 M10 (from the UI queue): text that belongs to no declaration passed the review with no word. Two forms of the
/// 4-bit adder of the lesson <c>combinational/03-full-adder</c>, each with one broken line, verbatim from
/// <c>Documentacion/handoffs/repros_ui/M10_texto_fuera_de_unidad/</c>. GHDL 6 (<c>ghdl -a --std=08</c>, 2026-12-13) rejects
/// both at the line checked here. Kmila still runs the rest of the design (rule 26), and the strict validator
/// (<c>kmila check</c>, <see cref="Diagnostic.AsValidated"/>) reports an error there.
/// </summary>
public class TextOutsideDeclarationsTests
{
    // fuera_de_unidad.vhd — GHDL: "3:1:error: missing entity, architecture, package or configuration".
    private const string OutsideUnit = """
        library IEEE;
        use IEEE.STD_LOGIC_1164.ALL;
        signal kmila_broken : ;
        use IEEE.NUMERIC_STD.ALL;
        
        entity adder4 is
          port (
            a    : in  std_logic_vector(3 downto 0);
            b    : in  std_logic_vector(3 downto 0);
            cin  : in  std_logic;
            sum  : out std_logic_vector(3 downto 0);
            cout : out std_logic
          );
        end entity adder4;
        
        architecture rtl of adder4 is
          signal t : unsigned(4 downto 0);
        begin
          t    <= resize(unsigned(a), 5) + resize(unsigned(b), 5) + ("0000" & cin);
          sum  <= std_logic_vector(t(3 downto 0));
          cout <= t(4);
        end architecture rtl;
        """;

    // declaracion_rota.vhd — GHDL: "18:1:error: object class keyword such as 'variable' is expected".
    private const string BrokenDeclaration = """
        library IEEE;
        use IEEE.STD_LOGIC_1164.ALL;
        
        use IEEE.NUMERIC_STD.ALL;
        
        entity adder4 is
          port (
            a    : in  std_logic_vector(3 downto 0);
            b    : in  std_logic_vector(3 downto 0);
            cin  : in  std_logic;
            sum  : out std_logic_vector(3 downto 0);
            cout : out std_logic
          );
        end entity adder4;
        
        architecture rtl of adder4 is
          signal t : unsigned(4 downto 0);
        kmila_broken;
        begin
          t    <= resize(unsigned(a), 5) + resize(unsigned(b), 5) + ("0000" & cin);
          sum  <= std_logic_vector(t(3 downto 0));
          cout <= t(4);
        end architecture rtl;
        """;

    [Theory]
    [InlineData("fuera_de_unidad.vhd", "GHDL-OUTSIDE-UNIT", 3, "missing entity, architecture, package or configuration")]
    [InlineData("declaracion_rota.vhd", "GHDL-OBJECT-CLASS-EXPECTED", 18, "object class keyword such as 'variable' is expected")]
    public void Text_that_belongs_to_no_declaration_is_an_error_at_ghdls_line_and_the_design_still_loads(string file, string code, int line, string ghdl)
    {
        var design = TestDesigns.Load(file == "fuera_de_unidad.vhd" ? OutsideUnit : BrokenDeclaration, "adder4");
        Assert.True(design.Error is null, $"{file}: the design must load and run without the broken line (rule 26); it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format(file)));
        var notice = design.Unit.Diagnostics.SingleOrDefault(d => d.Code == code);
        Assert.True(notice is not null && notice.Line == line,
            $"{file}: expected one {code} at line {line} (where GHDL reports it); the unit has:\n{shown}");
        Assert.True(notice!.Message.Contains(ghdl, StringComparison.Ordinal), $"{file}: the message must quote GHDL (\"{ghdl}\"): {notice.Message}");
        Assert.True(notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"{file}: kmila check must report it as an error, got {notice.AsValidated().Severity}");
    }
}
