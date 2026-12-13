using Interpreter.Synthesis;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// The causes of LUT estimates far below yosys (v3.2.8 L2, found investigating PCWithBTB, FIRDecimator and PopCountParallel of
/// the corpus): each fault has its own design and the reference's count. A field of a record object written alone
/// (<c>r.target &lt;= wd</c>) kept one bit of its register; a field of an element read while running (<c>t(i).valid</c>) was a
/// net nothing drove, so the read — and the table behind it — vanished; a reset loop over a field (<c>t(i).valid &lt;= '0'</c>)
/// hid the table from the LUT mapping; the same read in two processes was two multiplexers; an element of an array of
/// integers named by a constant was its lowest bit and <c>to_integer(signed)</c> was unsigned; and the signals of each copy
/// of a generate body met in one net.
/// </summary>
public class LutBelowYosysTests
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
    /// mapping: a LUT per bit of every word), shared_read 194 (each process's read its own multiplexer) and
    /// integer_coefficients 0 (C(i) of an array of integers read as its lowest bit: every coefficient even, every product 0).
    /// </summary>
    [Theory]
    [InlineData("record_table.vhdl", "record_table", 197, "t(ra).valid and t(ra).target of a 16 x 17 table of records")]
    [InlineData("record_table_reset.vhdl", "record_table_reset", 235, "the same table with a reset loop clearing t(i).valid")]
    [InlineData("shared_read.vhdl", "shared_read", 109, "one word of a 16 x 8 table read by a combinational and a clocked process")]
    [InlineData("integer_coefficients.vhdl", "integer_coefficients", 146, "a sum of products by the elements of a constant array of integers")]
    public void Tables_and_their_elements_on_ice40_are_within_yosys(string file, string top, int yosys, string what)
    {
        var luts = ResourceEstimator.LutsOf(SynthFixture.Netlist(Path.Combine("Yosys", file), top), FabricProfile.Ice40Hx);
        int tolerance = Math.Max(4, yosys / 2);
        SynthFixture.Holds(Math.Abs(luts.Total - yosys) <= tolerance,
            $"{what}: within ±{tolerance} of yosys's {yosys} SB_LUT4, got {luts.Total}", $"Yosys/{file}", luts.ToString());
    }

    [Fact]
    public void To_integer_of_a_signed_value_extends_its_sign()
    {
        // ghdl synth: to_integer(signed) is a sign extension (before v3.2.8 L2 every TO_INTEGER cell was unsigned).
        var n = SynthFixture.Netlist(Path.Combine("Yosys", "integer_coefficients.vhdl"), "integer_coefficients");
        var casts = n.Cells.Where(c => c.Kind == CellKind.TO_INTEGER).ToList();
        SynthFixture.Holds(casts.Count == 4 && casts.All(c => c.Attrs?.GetValueOrDefault("Signed") == "true"),
            $"4 TO_INTEGER cells of to_integer(s(i)), s an array of signed, all with Signed=true; got {casts.Count}: "
            + string.Join(", ", casts.Select(c => c.Attrs?.GetValueOrDefault("Signed") ?? "(none)")),
            "Yosys/integer_coefficients.vhdl", SynthFixture.Describe(n));
    }

    [Fact]
    public void Each_copy_of_a_generate_body_has_its_own_signals()
    {
        // yosys 0.33 synth_ice40 of ghdl synth (2026-12-13): 4 SB_LUT4, one 4-input parity per iteration. Before v3.2.8 L2 the
        // copies' a and b met in one net each (by name), driven by every iteration: 1 LUT.
        var n = SynthFixture.Netlist(Path.Combine("Yosys", "generate_locals.vhdl"), "generate_locals");
        var luts = ResourceEstimator.LutsOf(n, FabricProfile.Ice40Hx);
        SynthFixture.Expect(4, luts.Total, $"LUTs of four generated 4-input parities, each through its own a and b (yosys 4; {luts})",
            "Yosys/generate_locals.vhdl", SynthFixture.Describe(n));
    }
}
