namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.3.2 D (H6, H7, H8): the value a real or a scalar type starts at, the text of a real, and the format arguments of
/// <c>to_string</c> and textio <c>write</c>, as GHDL 6 gives them (repros in
/// <c>Documentacion/handoffs/repros_gaps_2026-11-16/v332/d_hw</c>; the waveform of H6 is the fixture
/// <c>gaps/d-real-starts-at-its-left</c>). Every expected line is GHDL's output for the same design.
/// </summary>
public sealed class RealValueTests
{
    private const string Left = """
        package rv_pkg is
          subtype prob_t is real range 0.25 to 1.0;
        end package;

        use work.rv_pkg.all;
        entity rv_left is end;
        architecture a of rv_left is
          type my_real is range -1.0 to 1.0;
          type my_int is range -3 to 3;
          type my_down is range 7 downto 2;
          subtype down_t is real range 1.0 downto 0.0;
          signal r : real;
          signal r_in : real range 0.5 to 1.0;
          signal r_dn : real range 2.0 downto -2.0;
          signal r_pk : prob_t;
          signal r_dt : down_t;
          signal r_my : my_real;
          signal i_my : my_int;
          signal i_dn : my_down;
        begin
          process
            variable v : real;
          begin
            report "r=" & real'image(r) & " v=" & real'image(v) & " in=" & real'image(r_in) & " dn=" & real'image(r_dn);
            report "pk=" & real'image(r_pk) & " dt=" & real'image(r_dt) & " my=" & my_real'image(r_my);
            report "i=" & my_int'image(i_my) & " d=" & my_down'image(i_dn);
            wait;
          end process;
        end;
        """;

    private const string Text = """
        use std.textio.all;
        entity rv_text is end;
        architecture a of rv_text is
          type rv is array (natural range <>) of real;
          constant xs : rv := (0.0, 0.1, 1.0, 1.5, 10.0, 123.456, 1.0e6, 1.0e16, 1.0e21, 1.0e-4, 1.0e-7, 2.0 / 3.0, -2.5, -123.0, 9.999e-5, 1.7976931348623157e308);
          signal h : real := 0.5;
        begin
          process
            variable l : line;
            variable v : real := 2.0;
          begin
            for i in xs'range loop
              report real'image(xs(i)) & " " & to_string(xs(i));
            end loop;
            report "h=" & real'image(h) & " v=" & to_string(v) & " p=" & real'image(v * 2.0) & " n=" & to_string(-h);
            write(l, h); write(l, string'(" ")); write(l, v * 2.0); write(l, string'(" ")); write(l, 123.456); writeline(output, l);
            wait;
          end process;
        end;
        """;

    private const string Formats = """
        use std.textio.all;
        entity h8probe is end;
        architecture a of h8probe is
          signal t0 : time := 3 ns;
          function f return time is begin return 7 ps; end;
        begin
          process
            variable l : line;
            variable r : real := 1.5;
            variable i : integer := -42;
          begin
            wait for 1500 ps;
            report "1:" & to_string(0.5, 0) & "|" & to_string(123.456, 2) & "|" & to_string(-0.004, 2) & "|" & to_string(2.5, 1) & "|" & to_string(0.125, 2) & "|" & to_string(1.0e20, 3);
            report "2:" & to_string(r, "%8.3f") & "|" & to_string(r, "%-8.2f") & "|" & to_string(r, "%e") & "|" & to_string(12345.678, "%.3e") & "|" & to_string(r, "%g") & "|" & to_string(0.0001, "%g") & "|" & to_string(1.0e20, "%G") & "|" & to_string(r, "%10.4E");
            report "3:" & to_string(now) & "|" & to_string(now, ps) & "|" & to_string(now, us) & "|" & to_string(t0, ns) & "|" & to_string(now - t0) & "|" & to_string(2 * t0, ns) & "|" & to_string(f, fs) & "|" & to_string(1 ns / 3, ns);
            write(l, now); write(l, string'("|")); write(l, t0, left, 8); write(l, string'("|")); write(l, now, right, 10, ps); write(l, string'("|")); write(l, i, right, 6);
            write(l, string'("|")); write(l, r, right, 8, 0); write(l, string'("|")); write(l, 123.456, left, 9, 1); write(l, string'("|")); write(l, 'x', right, 3); write(l, string'("|")); write(l, string'("abcdef"), right, 3);
            write(l, string'("|")); write(l, now / 1 ps); write(l, string'("|")); write(l, i, left, 0); writeline(output, l);
            wait;
          end process;
        end;
        """;

    // The text of each report or writeline, without its location (GHDL writes the column, Kmila does not).
    private static List<string> Messages(Kmila.Shared.Services.Api.HeadlessRunResult run) =>
        [.. run.Log.Where(l => l.StartsWith("[report]", StringComparison.Ordinal))
            .Select(l => l.Contains("note): ", StringComparison.Ordinal) ? l[(l.IndexOf("note): ", StringComparison.Ordinal) + 7)..] : l["[report] ".Length..])];

    private static void AssertGhdl(IReadOnlyList<string> ghdl, Kmila.Shared.Services.Api.HeadlessRunResult run, string what)
    {
        Assert.True(run.EngineError is null, $"{what}: the run must not fail: {run.EngineError}");
        var kmila = Messages(run);
        var differences = Enumerable.Range(0, Math.Max(ghdl.Count, kmila.Count))
            .Where(i => i >= ghdl.Count || i >= kmila.Count || ghdl[i] != kmila[i])
            .Select(i => $"  line {i + 1}: GHDL \"{(i < ghdl.Count ? ghdl[i] : "(none)")}\", Kmila \"{(i < kmila.Count ? kmila[i] : "(none)")}\"")
            .ToList();
        Assert.True(differences.Count == 0, $"{what}: {differences.Count} line(s) differ from GHDL 6:\n{string.Join("\n", differences)}");
    }

    /// <summary>H6: without <c>:=</c> an object starts at its type's <c>'left</c> (LRM 6.4.2.3), a real's included.</summary>
    [Fact]
    public async Task An_object_without_an_initial_value_starts_at_its_types_left()
    {
        var run = await EngineHarness.RunAllowingEngineErrorAsync(Left, "rv_left", 5);
        AssertGhdl(
        [
            "r=-1.7976931348623157e308 v=-1.7976931348623157e308 in=5.0e-1 dn=2.0",
            "pk=2.5e-1 dt=1.0 my=-1.0",
            "i=-3 d=7",
        ], run, "the starting values of reals, real subtypes, a floating type and integer types");
    }

    /// <summary>H7: <c>'image</c>, <c>to_string</c> and textio <c>write</c> of a real give GHDL's text of it.</summary>
    [Fact]
    public async Task A_real_is_written_as_GHDL_writes_it()
    {
        var run = await EngineHarness.RunAllowingEngineErrorAsync(Text, "rv_text", 5);
        AssertGhdl(
        [
            "0.0 0.0", "1.0e-1 1.0e-1", "1.0 1.0", "1.5 1.5", "1.0e1 1.0e1", "1.23456e2 1.23456e2", "1.0e6 1.0e6",
            "1.0e16 1.0e16", "1.0e21 1.0e21", "1.0e-4 1.0e-4", "1.0e-7 1.0e-7", "6.666666666666666e-1 6.666666666666666e-1",
            "-2.5 -2.5", "-1.23e2 -1.23e2", "9.999e-5 9.999e-5", "1.7976931348623157e308 1.7976931348623157e308",
            "h=5.0e-1 v=2.0 p=4.0 n=-5.0e-1",
            "5.0e-1 4.0 1.23456e2",
        ], run, "the text of a real");
    }

    /// <summary>
    /// H8: <c>to_string(real, digits)</c>, <c>to_string(real, format)</c>, <c>to_string(time[, unit])</c> and textio <c>write</c>'s
    /// <c>justified</c>, <c>field</c> and <c>digits</c>/<c>unit</c> (LRM 5.7, 16.4), as GHDL writes them.
    /// </summary>
    [Fact]
    public async Task To_string_and_write_take_their_format_arguments()
    {
        var run = await EngineHarness.RunAllowingEngineErrorAsync(Formats, "h8probe", 3);
        AssertGhdl(
        [
            "1:5.0e-1|123.46|-0.00|2.5|0.12|100000000000000000000.000",
            "2:   1.500|1.50    |1.500000e+00|1.235e+04|1.5|0.0001|1E+20|1.5000E+00",
            "3:1500000 fs|1500 ps|0.0015 us|3 ns|-1500000 fs|6 ns|7000 fs|0.333333 ns",
            "1.5 ns|3 ns    |   1500 ps|   -42|     1.5|123.5    |  x|abcdef|1500|-42",
        ], run, "the format arguments of to_string and write");
    }
}
