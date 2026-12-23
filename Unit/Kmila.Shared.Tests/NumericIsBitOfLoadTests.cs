using Interpreter.Vhdl.Models;
using Kmila.Frontend;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.2 G8 (engine queue M12): the load says whether its numeric vectors are numeric_bit's (<see cref="DesignResult.NumericIsBit"/>),
/// read from every source of the load and not only the analysed one, so a record field's template starts where the engine starts it.
/// </summary>
public class NumericIsBitOfLoadTests
{
    // The package (its own file) reads unsigned from numeric_bit; the top file only uses the package.
    private static (string, string) Package(string numeric) => ("p.vhd", $$"""
        library ieee;
        use ieee.{{numeric}}.all;
        package p is
          type pair is record
            u : unsigned(3 downto 0);
            f : bit;
          end record;
        end package;
        """);

    private const string Top = """
        use work.p.all;
        entity top is
          port (x : in pair; y : out bit);
        end entity;
        architecture rtl of top is
        begin
          y <= x.f;
        end architecture;
        """;

    [Fact]
    public void A_numeric_bit_package_in_another_file_makes_the_record_field_start_at_zero()
    {
        var design = TestDesigns.Load(HdlLanguages.Vhdl, [Package("numeric_bit"), ("top.vhd", Top)], "top");
        design.ThrowIfFailed();
        Assert.True(design.NumericIsBit, "the package file uses ieee.numeric_bit, so the load's numeric vectors are bit arrays (the top file alone does not say it)");

        var port = design.Ir!.Ports.Single(p => p.Name == "x");
        var field = port.Layout!.Fields.Single(f => f.Name == "u");
        string value = FieldCodec.Template(field, "u", design.NumericIsBit).Value?.ToString() ?? "(null)";
        Assert.True(value == "0000", $"x.u is a numeric_bit unsigned(3 downto 0): its template should start at \"0000\" as the engine starts it; got \"{value}\"");
    }

    [Fact]
    public void A_numeric_std_load_keeps_the_logic_default()
    {
        var design = TestDesigns.Load(HdlLanguages.Vhdl, [Package("numeric_std"), ("top.vhd", Top.Replace("use work.p.all;", "library ieee; use ieee.std_logic_1164.all; use work.p.all;"))], "top");
        design.ThrowIfFailed();
        Assert.False(design.NumericIsBit, "no source uses ieee.numeric_bit: numeric_std's unsigned is a std_logic array (starts at 'U')");
    }
}
