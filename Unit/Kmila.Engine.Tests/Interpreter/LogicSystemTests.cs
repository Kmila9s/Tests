using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Ir;
using Interpreter.Synthesis;
using Interpreter.Vhdl.Semantics;

namespace Interpreter.Tests;

/// <summary>
/// v3.3.3 N5: which of the IR's canonical logic states a language uses, and how its VCD spells them, are the language's
/// (<see cref="IrLogicSystem.States"/>, <see cref="IrLogicSystem.VcdChar"/>), no longer fixed in the VCD writer or in synthesis.
/// VHDL's (IEEE 1164) are all nine, written as they are, as GHDL does and as Kmila wrote them before.
/// </summary>
public class LogicSystemTests
{
    /// <summary>A 4-state system like Verilog's, to show the writer follows the design's system: 0 1 X Z, x/z in lower case.</summary>
    private sealed class FourState : IrLogicSystem
    {
        public override string Name => "test 4-state";
        public override string States => "01XZ";
        public override char VcdChar(char c) => IrLogic.Norm(c) switch { '0' => '0', '1' => '1', 'Z' => 'z', _ => 'x' };
        public override char Resolve(char a, char b) => a == b ? a : 'X';
        public override bool IsRising(char from, char to) => from == '0' && to == '1';
        public override bool IsFalling(char from, char to) => from == '1' && to == '0';
    }

    [Fact]
    public void IEEE_1164_uses_all_nine_canonical_states()
    {
        string actual = Std1164.Instance.States;
        Assert.True(actual == IrLogic.States, $"IEEE 1164's states: expected \"{IrLogic.States}\" (all nine, canonical order), got \"{actual}\"");
    }

    [Theory]
    [InlineData('U', true)]
    [InlineData('-', true)]
    [InlineData('h', true)]
    [InlineData('q', false)]
    [InlineData('2', false)]
    public void IEEE_1164_states_are_checked_in_any_case(char c, bool expected)
    {
        bool actual = Std1164.Instance.IsState(c);
        Assert.True(actual == expected, $"Std1164.IsState('{c}'): expected {expected}, got {actual}");
    }

    [Theory]
    [InlineData("01XZ", true, "four states")]
    [InlineData("LH-W", true, "the weak states and don't care are IEEE 1164 states")]
    [InlineData("", false, "an empty text is no vector")]
    [InlineData("01q", false, "a character that is no state")]
    public void IEEE_1164_vectors(string s, bool expected, string why)
    {
        bool actual = Std1164.Instance.IsVector(s);
        Assert.True(actual == expected, $"Std1164.IsVector(\"{s}\"): expected {expected}, got {actual} ({why})");
    }

    [Fact]
    public void The_canonical_VCD_form_writes_each_state_as_it_is_and_anything_else_as_X()
    {
        foreach (char state in IrLogic.States)
        {
            char actual = Std1164.Instance.VcdChar(state);
            Assert.True(actual == state, $"IEEE 1164 writes state '{state}' in a VCD as '{actual}', expected '{state}' (as GHDL)");
        }
        foreach (var (c, expected) in new[] { ('x', 'X'), ('z', 'Z'), ('?', 'X'), ('5', 'X') })
        {
            char actual = IrLogic.VcdChar(c);
            Assert.True(actual == expected, $"canonical VCD form of '{c}': expected '{expected}', got '{actual}'");
        }
    }

    [Theory]
    [InlineData("01XZ", 4, "b01xz ")]
    [InlineData("Z", 1, "z")]
    [InlineData("1?", 2, "b1x ")]
    public void VCD_bits_are_spelled_by_the_design_s_system(string value, int width, string expected)
    {
        string actual = VcdFormat.Bits(value, width, new FourState());
        Assert.True(actual == expected, $"VcdFormat.Bits(\"{value}\", {width}) with a 4-state system writing x/z in lower case: expected \"{expected}\", got \"{actual}\"");
    }

    [Fact]
    public void VCD_bits_without_a_system_are_the_canonical_form()
    {
        string actual = VcdFormat.Bits("01xZ-", 5, null);
        Assert.True(actual == "b01XZ- ", $"VcdFormat.Bits without a logic system (a history filled by hand): expected \"b01XZ- \", got \"{actual}\"");
    }

    [Theory]
    [InlineData("01XZ", "$var reg 4 ", "$dumpvars\nb01xz !", "a vector of the system's states takes its length and is spelled by the system")]
    [InlineData("LH", "$var reg 1 ", "$dumpvars\nx!", "weak states are no 4-state vector: one bit, an unknown value")]
    public void A_signal_without_a_declared_width_is_measured_by_the_design_s_states(string value, string declared, string change, string why)
    {
        var history = new SignalHistory { Logic = new FourState() };
        var signal = new IrSignal { Name = "s", Kind = IrObjectKind.Signal, Type = IrTypeKind.LogicVector, Width = 0 };
        history.RecordChange(signal, new SimTime(0, 0), IrValue.Text(value));
        string vcd = history.ExportToVcd("t").Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.True(vcd.Contains(declared, StringComparison.Ordinal) && vcd.Contains(change, StringComparison.Ordinal),
            $"value \"{value}\" of a signal without a declared width under a 4-state system: expected \"{declared}\" and \"{change.Replace("\n", "\\n", StringComparison.Ordinal)}\" ({why}); the VCD is:\n{vcd}");
    }

    [Fact]
    public void A_synthesis_context_without_a_logic_system_says_who_sets_it()
    {
        var ctx = new SynthesisContext("unit", IrNames.CaseInsensitive);
        var e = Assert.Throws<InvalidOperationException>(() => ctx.Logic);
        Assert.True(e.Message.Contains("\"unit\"", StringComparison.Ordinal) && e.Message.Contains("Synthesizer", StringComparison.Ordinal),
            $"the error names neither the unit nor who sets the logic system: {e.Message}");
    }
}
