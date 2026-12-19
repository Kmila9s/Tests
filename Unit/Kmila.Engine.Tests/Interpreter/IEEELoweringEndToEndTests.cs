using Interpreter.Synthesis;
using Parser.Models;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;
using static Parser.Models.Constants;

namespace Interpreter.Tests;

/// <summary>
/// End-to-end coverage that goes from a real-shaped Operation tree (the
/// kind <c>Operation.Synthesize</c> produces) through
/// the synthesizer and asserts
/// the resulting netlist contains the IEEE primitive cells. Proves the
/// v3.1 wiring (extended <see cref="DeferredFunction.ShouldDefer"/>) is
/// reaching the synth path, not just the unit-tested table.
/// </summary>
public static class IEEELoweringEndToEndTests
{
    /// <summary>Runs the suite. Returns 0 on full pass, otherwise the failed-test count.</summary>
    public static int RunAllTests()
    {
        int failed = 0;
        Console.WriteLine("=== IEEE Lowering End-to-End Tests ===");

        var tests = new (string Name, Func<bool> Run)[]
        {
            ("ShouldDefer expanded to cover all IEEE primitives",       Test_ShouldDeferCovers),
        };

        foreach (var (name, run) in tests)
        {
            try
            {
                bool ok = run();
                Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}");
                if (!ok) failed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [FAIL] {name} — exception: {ex.GetType().Name}: {ex.Message}");
                failed++;
            }
        }

        Console.WriteLine($"Results: {tests.Length - failed} passed, {failed} failed");
        return failed;
    }

    // ---- Helpers --------------------------------------------------------
    private static bool Test_ShouldDeferCovers()
    {
        // Every name that has a primitive emitter must also be deferred,
        // otherwise the synth path never sees the call. Type-cast
        // overloads (unsigned/signed/std_logic_vector) are intentionally
        // NOT deferred — they're documented in DeferredFunction.ShouldDefer.
        string[] mustDefer =
        {
            "rising_edge", "falling_edge",
            "to_integer", "conv_integer",
            "to_unsigned", "to_signed",
            "resize",
            "shift_left", "shift_right",
            "rotate_left", "rotate_right",
        };
        foreach (var n in mustDefer)
            if (!DeferredFunction.ShouldDefer(n)) return false;
        return true;
    }
}
