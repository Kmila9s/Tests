using Interpreter.Ir;

namespace Kmila.Engine.Tests;

/// <summary>
/// v3.2.7 G145/G149: the time of <c>S'delayed(T)</c>, <c>S'stable(T)</c> and <c>S'quiet(T)</c> is a static
/// expression of type time (LRM 16.2.3) — a literal, a constant or a generic —, and <c>S'delayed(T)</c> is an
/// implicit signal driven by its equivalent process. The values are pinned against GHDL by the fixture cases
/// <c>gaps/g145-delayed-attribute</c> and <c>gaps/g149-stable-quiet-static-time</c>; these tests pin the
/// diagnostic and the shape of the design.
/// </summary>
public class SignalAttributeTimeTests
{
    [Fact]
    public void A_time_that_is_not_static_is_rejected_like_GHDL_and_says_what_to_write()
    {
        // GHDL: «parameter of signal attribute must be static» (analysis error).
        var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT("a : in std_logic; ok : out boolean",
            "ok <= a'stable(t_sig);", decls: "signal t_sig : time := 2 ns;"));
        var notice = EngineFixture.AssertGhdlRejected(unit, "design.vhdl", 8, "the time of a'stable(t_sig) is not a static expression of type time (LRM 16.2.3)");
        Assert.True(notice.Message.Contains("write a time literal, a constant or a generic", StringComparison.Ordinal),
            $"the diagnostic must say what to write instead (rule 25); got: {notice.Format("design.vhdl")}");
    }

    [Fact]
    public void A_delayed_attribute_is_an_implicit_signal_with_its_own_driver()
    {
        var unit = EngineFixture.AnalyzeSource(EngineFixture.EntityT("a : in std_logic; y : out std_logic",
            "y <= a'delayed(PULSE);", decls: "constant PULSE : time := 3 ns;"));
        unit.ThrowIfFailed();
        var design = unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
        var shown = $"signals [{string.Join(", ", design.Signals.Select(s => s.Name + (s.IsImplicit ? " (implicit)" : "")))}], "
            + $"units [{string.Join("; ", design.Processes.Select(p => string.Join(" ", p.Body.Select(s => s.Text))))}]";
        var implicitSignal = design.Signals.SingleOrDefault(s => s.IsImplicit);
        Assert.True(implicitSignal is { Width: 1 }, $"a'delayed(PULSE) must add one implicit signal of a's width; the design has {shown}");
        Assert.True(design.Processes.Count(p => p.Body.Any(s => s.Text.Contains("transport a after 3000000 fs", StringComparison.Ordinal))) == 1,
            $"its equivalent process «{implicitSignal!.Name} <= transport a after T» (LRM 16.2.3) must be one unit of the design; the design has {shown}");
        Assert.True(design.Processes.Any(p => p.Sensitivity.Contains(implicitSignal!)),
            $"y <= a'delayed(PULSE) must be sensitive to the implicit signal (it changes T after a); the design has {shown}");
    }
}
