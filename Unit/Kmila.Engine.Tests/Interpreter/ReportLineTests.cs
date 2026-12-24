using Xunit;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.3 N6 (rule 25): an error of <c>to_string(real, format)</c> inside a message names the line the message is written at,
/// also when the message is rendered outside the executor (a <c>write</c> of a constant text, rendered while it is read).
/// </summary>
public class ReportLineTests
{
    [Fact]
    public void A_bad_real_format_in_a_constant_write_names_its_line()
    {
        const string vhdl = """
            library std;
            use std.textio.all;
            entity t is end entity;
            architecture a of t is
            begin
              process
                variable l : line;
              begin
                write(l, string'("r=" & to_string(1.5, "%d")));
                wait;
              end process;
            end architecture;
            """;
        var unit = Kmila.Engine.Tests.EngineFixture.AnalyzeSource(vhdl);
        string error = unit.Error?.Message ?? "(no error)";
        int line = (unit.Error as global::Interpreter.Engine.Models.SourceException)?.Line ?? -1;
        Assert.True(line == 9 && error.Contains("to_string(real, \"%d\")", StringComparison.Ordinal),
            $"the bad format of the write at line 9 should fail there naming the format; got line {line}: {error}");
    }
}
