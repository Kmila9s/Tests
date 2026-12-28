using System.Reflection;
using Kmila.Shared.Components.VisualRun;
using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

/// <summary>
/// A scanned display is rebuilt from the run's history. A slice of a port declared <c>(0 to n)</c> counts from the left
/// on those ticks too: it used to be read as <c>downto</c>, so the digits and the columns came out in reverse.
/// </summary>
public class VisualHistorySliceTests
{
    private static readonly Lazy<Interpreter.Ir.IrDesign> Ports = new(() => TestDesigns.LoadTop("""
        library ieee;
        use ieee.std_logic_1164.all;
        entity scan is
          port (up : out std_logic_vector(0 to 3); down : out std_logic_vector(3 downto 0); odd : out std_logic_vector(5 to 8));
        end entity;
        architecture rtl of scan is
        begin
          up <= "0000";
          down <= "0000";
          odd <= "0000";
        end architecture;
        """, "scan"));

    private static readonly VisualFrame Frame = new(0, new Dictionary<string, string> { ["up"] = "1000", ["down"] = "1000", ["odd"] = "0100" });

    [Theory]
    [InlineData("up[0]", "1")]
    [InlineData("up[3]", "0")]
    [InlineData("down[0]", "0")]
    [InlineData("down[3]", "1")]
    [InlineData("odd[6]", "1")]
    [InlineData("odd[7]", "0")]
    [InlineData("up", "1000")]
    [InlineData("missing[0]", "")]
    public void A_slice_of_a_past_tick_counts_by_the_declared_range(string binding, string expected)
    {
        using var run = new VisualRunCoordinator(Ports.Value);
        string past = run.SlicedValueIn(Frame, binding);
        run.Show(Frame);
        string shown = run.LatestSlicedValue(binding);
        Assert.True(past == expected && shown == expected, $"{binding} should be «{expected}» on a past tick and on the one shown; it is «{past}» and «{shown}»");
    }

    /// <summary>The three widgets that read the history do it that way: only <c>up[0]</c> is '1'.</summary>
    [Theory]
    [InlineData(typeof(SevenSegmentBankWidget), "ReadFromFrame", "an0")]
    [InlineData(typeof(DotMatrixDisplayWidget), "ReadBitFromFrame", "col0")]
    [InlineData(typeof(LcdWidget), "ReadBitFromFrame", "E")]
    public void Every_widget_that_reads_the_history_uses_the_declared_range(Type widget, string method, string pin)
    {
        using var run = new VisualRunCoordinator(Ports.Value);
        string Read(string port)
        {
            var piece = Activator.CreateInstance(widget)!;
            widget.GetProperty("Comp")!.SetValue(piece, new KvizComponent { Bindings = { [pin] = port } });
            widget.GetProperty("Coordinator")!.SetValue(piece, run);
            return widget.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(piece, [Frame, pin])!.ToString()!;
        }
        Assert.True(Read("up[0]") == "1" && Read("up[3]") == "0", $"{widget.Name}: up(0 to 3) = \"1000\" should read up[0] = 1 and up[3] = 0; it reads {Read("up[0]")} and {Read("up[3]")}");
    }
}
