namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// M23: a constant of one character (<c>constant c : std_logic := '1'</c>) declared in a package keeps its declared type, so the
/// operators take it as they take one of the architecture. Before, it was an integer and the run stopped. Expected values: GHDL 6.
/// </summary>
public sealed class PackageBitConstantTests
{
    [Theory]
    [InlineData("constant c : std_logic := '1';", "y <= a and c;", "0", "1")]
    [InlineData("constant c : std_logic := '0';", "y <= c or a;", "0", "1")]
    [InlineData("constant c : std_logic := 'Z';", "y <= a and c;", "0", "X")]
    [InlineData("constant c : std_ulogic := '1';", "y <= a xor c;", "1", "0")]
    [InlineData("constant c : std_logic := '1'; constant d : std_logic := c;", "y <= a and d;", "0", "1")]
    [InlineData("constant c : std_logic := '1';", "process (a) begin case a is when c => y <= '1'; when others => y <= '0'; end case; end process;", "0", "1")]
    public async Task It_has_its_declared_type_in_an_operation(string constant, string statement, string before, string after)
    {
        string design = $"""
            library ieee; use ieee.std_logic_1164.all;
            package p is
              {constant}
            end package;
            library ieee; use ieee.std_logic_1164.all; use work.p.all;
            entity t is end entity;
            architecture r of t is
              signal a : std_logic := '0';
              signal y : std_logic;
            begin
              a <= '1' after 10 ns;
              {statement}
            end architecture;
            """;
        var run = await EngineHarness.RunAllowingEngineErrorAsync(design, "t", 20);
        Assert.True(run.EngineError is null, $"GHDL runs this design and Kmila stops: {run.EngineError}\n{design}");
        string? at5 = EngineHarness.RawAt(run, "y", 5), at15 = EngineHarness.RawAt(run, "y", 15);
        Assert.True(at5 == before && at15 == after, $"y must be {before} at 5 ns and {after} at 15 ns, as in GHDL; it is {at5} and {at15}\n{design}");
    }
}
