using Interpreter.Ir;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 D5: the sensitivity of a concurrent assignment (LRM 11.6) comes from its compiled pieces —
/// value, waveform, conditions, selector and the target's indexes — not from its text. Reading the
/// time (<c>now</c>, <c>'stable</c>…) makes it run every delta.
/// </summary>
public class ConcurrentSensitivityTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity cs is
          port (a, b, sel : in std_logic; addr : in integer range 0 to 3; d : in std_logic_vector(3 downto 0);
                y, z, w : out std_logic; m : out std_logic_vector(3 downto 0));
        end entity;
        architecture rtl of cs is
        begin
          y <= a when sel = '1' else b;
          m(addr) <= to_unsigned(0, 1)(0) when d(0) = '1' else a;
          z <= '1' when now > 5 ns else '0';
          w <= b'stable(2 ns) and a;
        end architecture;
        """;

    private static IReadOnlyList<IrProcess> Units()
    {
        var unit = EngineFixture.AnalyzeSource(Design);
        unit.ThrowIfFailed();
        return unit.IrOf(unit.Entities.Single(e => e.Architecture != null)).Processes;
    }

    private static string Describe(IrProcess p) => $"{p.SensitivityKind} [{string.Join(", ", p.Sensitivity.Select(s => s.Name))}]";

    [Fact]
    public void A_concurrent_assignment_is_sensitive_to_what_it_reads_and_to_its_target_indexes()
    {
        var units = Units();
        Assert.True(Describe(units[0]) == "Implicit [sel, a, b]", $"y <= a when sel = '1' else b: expected Implicit [sel, a, b], got {Describe(units[0])}");
        var m = units[1];
        Assert.True(m.SensitivityKind == IrSensitivityKind.Implicit && m.Sensitivity.Select(s => s.Name).OrderBy(n => n).SequenceEqual(["a", "addr", "d"]),
            $"m(addr) <= … when d(0) = '1' else a: expected Implicit with a, addr, d (the target's index is read, m is not), got {Describe(m)}");
    }

    [Fact]
    public void Reading_the_time_runs_every_delta()
    {
        var units = Units();
        Assert.True(units[2].SensitivityKind == IrSensitivityKind.EveryDelta, $"z <= … when now > 5 ns: expected EveryDelta, got {Describe(units[2])}");
        Assert.True(units[3].SensitivityKind == IrSensitivityKind.EveryDelta, $"w <= b'stable(2 ns) and a: expected EveryDelta, got {Describe(units[3])}");
    }
}
