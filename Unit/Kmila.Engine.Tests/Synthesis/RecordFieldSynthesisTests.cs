using Interpreter.Synthesis;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// Record fields in synthesis (v3.2.8 L2, found investigating PCWithBTB of <c>76_ProgramCounter.vhdl</c>, 32 LUTs where yosys
/// maps 962). Two faults, each with its own design and the reference's count:
/// a field of a record object written alone (<c>r.target &lt;= wd</c>) kept one bit of its register, and a field of an element
/// read while running (<c>t(i).valid</c>) was a net nothing drove, so the read — and the table behind it — vanished.
/// </summary>
public class RecordFieldSynthesisTests
{
    [Fact]
    public void A_field_written_alone_keeps_all_its_register_bits()
    {
        var n = SynthFixture.Netlist("record_fields.vhdl", "record_fields");
        SynthFixture.Expect(17, SynthFixture.DffBits(n),
            "register bits of a record (valid : std_logic, target : std_logic_vector(15 downto 0)) whose fields are written one by one (ghdl synth: 17; before v3.2.8, 2)",
            "record_fields", SynthFixture.Describe(n));
    }

    [Fact]
    public void A_field_of_an_element_read_while_running_reads_the_table()
    {
        // yosys 0.33 synth_ice40 of ghdl synth --out=verilog (2026-12-13): 197 SB_LUT4; ghdl synth finds the RAM "t" (17 x 16).
        const int yosys = 197;
        var luts = ResourceEstimator.LutsOf(SynthFixture.Netlist(Path.Combine("Yosys", "record_table.vhdl"), "record_table"), FabricProfile.Ice40Hx);
        int tolerance = Math.Max(4, yosys / 2);
        SynthFixture.Holds(Math.Abs(luts.Total - yosys) <= tolerance,
            $"the reads t(ra).valid and t(ra).target of a 16 x 17 table in registers within ±{tolerance} of yosys's {yosys} SB_LUT4 (before v3.2.8, 0: the fields read nothing), got {luts.Total}",
            "Yosys/record_table.vhdl", luts.ToString());
    }
}
