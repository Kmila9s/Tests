using Interpreter.Synthesis;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// Record fields in synthesis (v3.2.8 L2, found investigating PCWithBTB of <c>76_ProgramCounter.vhdl</c>, 32 LUTs where yosys
/// maps 962). Each fault has its own design and the reference's count: a field of a record object written alone
/// (<c>r.target &lt;= wd</c>) kept one bit of its register; a field of an element read while running (<c>t(i).valid</c>) was a
/// net nothing drove, so the read — and the table behind it — vanished; a reset loop over a field (<c>t(i).valid &lt;= '0'</c>)
/// hid the table from the LUT mapping; and the same read in two processes was two multiplexers.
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

    /// <summary>
    /// The LUTs against yosys 0.33 <c>synth_ice40</c> of <c>ghdl synth --out=verilog</c> (2026-12-13), own designs. Before v3.2.8
    /// L2: record_table 0 (the fields read nothing), record_table_reset 477 (the reset loop over a field hid the table from the
    /// mapping: a LUT per bit of every word) and shared_read 194 (each process's read its own multiplexer).
    /// </summary>
    [Theory]
    [InlineData("record_table.vhdl", "record_table", 197, "t(ra).valid and t(ra).target of a 16 x 17 table of records")]
    [InlineData("record_table_reset.vhdl", "record_table_reset", 235, "the same table with a reset loop clearing t(i).valid")]
    [InlineData("shared_read.vhdl", "shared_read", 109, "one word of a 16 x 8 table read by a combinational and a clocked process")]
    public void Tables_of_records_and_shared_reads_on_ice40_are_within_yosys(string file, string top, int yosys, string what)
    {
        var luts = ResourceEstimator.LutsOf(SynthFixture.Netlist(Path.Combine("Yosys", file), top), FabricProfile.Ice40Hx);
        int tolerance = Math.Max(4, yosys / 2);
        SynthFixture.Holds(Math.Abs(luts.Total - yosys) <= tolerance,
            $"{what}: within ±{tolerance} of yosys's {yosys} SB_LUT4, got {luts.Total}", $"Yosys/{file}", luts.ToString());
    }
}
