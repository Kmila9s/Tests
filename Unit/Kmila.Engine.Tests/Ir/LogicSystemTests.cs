using Interpreter.Ir;
using Interpreter.Vhdl.Semantics;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.3.1 C: the IR's canonical logic states (<see cref="IrLogic"/>) and VHDL's logic system (<see cref="Std1164"/>),
/// which the engine now resolves drivers and detects edges with, checked over the 81 pairs of states against IEEE 1164.
/// </summary>
public class LogicSystemTests
{
    // IEEE 1164 resolution table (std_logic_1164, `resolution_table`), rows and columns in U X 0 1 Z W L H - order.
    private static readonly string[] Ieee1164Resolution =
    [
        "UUUUUUUUU", "UXXXXXXXX", "UX0X0000X", "UXX11111X", "UX01ZWLHX", "UX01WWWWX", "UX01LWLWX", "UX01HWWHX", "UXXXXXXXX",
    ];

    // IEEE 1164 To_X01 of each state in the same order.
    private const string ToX01 = "XX01XX01X";

    [Fact]
    public void The_canonical_states_keep_the_numbering_values_pack_with()
    {
        Assert.True(IrLogic.States == "UX01ZWLH-", $"IrValue and LogicVector pack the index in this order; changing it changes every hash; it is \"{IrLogic.States}\"");
        foreach (char c in IrLogic.States)
        {
            Assert.True(IrLogic.IsState(c) && IrLogic.IsState(char.ToLowerInvariant(c)), $"'{c}' (and its lower case) must be a state");
            Assert.True(IrLogic.Level(c) == ToX01[IrLogic.IndexOf(c)], $"Level('{c}') must be To_X01 '{ToX01[IrLogic.IndexOf(c)]}'; it is '{IrLogic.Level(c)}'");
        }
        Assert.True(!IrLogic.IsState('2') && IrLogic.Level('2') == 'X', "a character that is no state has no level");
    }

    [Fact]
    public void Std1164_resolves_and_detects_edges_as_IEEE_1164_over_every_pair()
    {
        var logic = Std1164.Instance;
        var wrong = new List<string>();
        for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                char a = IrLogic.States[i], b = IrLogic.States[j];
                if (logic.Resolve(a, b) != Ieee1164Resolution[i][j]) wrong.Add($"resolve({a},{b}) = {logic.Resolve(a, b)}, IEEE 1164 {Ieee1164Resolution[i][j]}");
                bool rising = ToX01[i] == '0' && ToX01[j] == '1', falling = ToX01[i] == '1' && ToX01[j] == '0';
                if (logic.IsRising(a, b) != rising) wrong.Add($"rising {a}→{b} = {logic.IsRising(a, b)}, expected {rising}");
                if (logic.IsFalling(a, b) != falling) wrong.Add($"falling {a}→{b} = {logic.IsFalling(a, b)}, expected {falling}");
            }
        Assert.True(wrong.Count == 0, $"{wrong.Count} pair(s) differ from IEEE 1164:\n  " + string.Join("\n  ", wrong));
    }
}
