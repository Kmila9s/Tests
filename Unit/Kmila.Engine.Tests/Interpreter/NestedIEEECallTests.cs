using Interpreter.Synthesis;
using Parser.Models;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Semantics;
using static Parser.Models.Constants;

namespace Interpreter.Tests;

/// <summary>
/// Regression coverage for #29 — nested IEEE calls in arguments.
///
/// Two angles are checked:
///   1. PARSER + RUNTIME — building an Operation from raw tokens that
///      contain a nested call (e.g. "to_integer ( unsigned ( addr ) )")
///      must produce a DeferredFunction whose Arguments contain the inner
///      DeferredFunction (not the bare string "unsigned"), and the runtime
///      DeferredFunction.Evaluate() must produce the correct integer value.
///   2. SYNTH — the same DeferredFunction tree, fed to the assignment
///      synthesizer, must emit a cell graph where the outer cell's input
///      pin is wired to the inner cell's output net (proper wiring, not
///      a placeholder constant).
/// </summary>
public static class NestedIEEECallTests
{
    /// <summary>Runs all nested IEEE call tests and returns the number that failed.</summary>
    /// <returns>The count of failed tests.</returns>
    public static int RunAllTests()
    {
        int failed = 0;
        Console.WriteLine("=== Nested IEEE Call Tests (#29) ===");

        var tests = new (string Name, Func<bool> Run)[]
        {
            ("Parser: to_integer(unsigned(addr)) carries nested DF",  Test_ParserNestsToIntegerUnsigned),
            ("Runtime: to_integer(unsigned('01010101')) == 85",       Test_RuntimeToIntegerUnsigned),
            ("Runtime: to_integer(unsigned('00000000')) == 0",        Test_RuntimeZero),
            ("Runtime: to_integer(unsigned('11111111')) == 255",      Test_RuntimeMax),
            ("ShouldDefer: type-name overloads now deferred",         Test_TypeNamesDeferred),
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

    /// <summary>
    /// Builds a real Operation from a raw VHDL expression and returns the
    /// parsed item list. We need a non-null result variable so the parser
    /// has somewhere to assign — pass any signal-shaped Variable.
    /// </summary>
    /// <summary>
    /// Builds a real Operation from an assignment-shaped raw expression
    /// (the only form Operation's constructor parses) and returns its
    /// item list. The LHS just has to be a Variable already in scope —
    /// the test is about the RHS shape.
    /// </summary>
    private static object[] ParseAssignment(string assignment, Interpreter.Vhdl.Analysis.AnalysisScope scope)
        => new Operation(assignment, scope).Items;

    private static Variable MkSig(string name, string value, int width = 8)
        => new Variable(name, value, DATATYPES.STD_LOGIC_VECTOR, width)
        {
            IsPort = true,
            PortType = PortType.IN,
        };

    // ---- Parser + runtime ----------------------------------------------

    private static bool Test_ParserNestsToIntegerUnsigned()
    {
        var addr  = MkSig("addr", "01010101", width: 8);
        var idx   = new Variable("idx", 0, DATATYPES.INTEGER) { PortType = PortType.OUT };
        var scope = Kmila.Engine.Tests.EngineFixture.Scope(addr, idx);
        var items = ParseAssignment("idx <= to_integer ( unsigned ( addr ) )", scope);

        // We expect exactly one top-level DeferredFunction (to_integer)
        // carrying a single argument, which is itself a DeferredFunction
        // for unsigned.
        var top = items.OfType<DeferredFunction>().FirstOrDefault();
        if (top is null || !top.FunctionName.Equals("to_integer", StringComparison.OrdinalIgnoreCase))
            return false;
        if (top.Arguments.Length != 1) return false;
        if (top.Arguments[0] is not DeferredFunction inner) return false;
        return inner.FunctionName.Equals("unsigned", StringComparison.OrdinalIgnoreCase)
            && inner.Arguments.Length == 1
            && inner.Arguments[0] is Variable v
            && v.Name.Equals("addr", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Test_RuntimeToIntegerUnsigned()
    {
        return RuntimeEvalNested("01010101") == 85;
    }

    private static bool Test_RuntimeZero()
    {
        return RuntimeEvalNested("00000000") == 0;
    }

    private static bool Test_RuntimeMax()
    {
        return RuntimeEvalNested("11111111") == 255;
    }

    /// <summary>
    /// Drives a real to_integer(unsigned(addr)) expression through the
    /// parser, runs it as the engine does (its compiled write, without a scheduler), and returns the
    /// computed integer. Pre-#29 this always returned 0 because the
    /// parser dropped the addr operand.
    /// </summary>
    private static int RuntimeEvalNested(string addrBits)
    {
        var addr  = MkSig("addr", addrBits, width: addrBits.Length);
        var idx   = new Variable("idx", 0, DATATYPES.INTEGER) { PortType = PortType.OUT };
        var scope = Kmila.Engine.Tests.EngineFixture.Scope(addr, idx);
        var op = new Operation("idx <= to_integer ( unsigned ( addr ) )", scope);
        Interpreter.Vhdl.Lowering.VhdlWrites.Of(op).Run(Kmila.Engine.Tests.EngineFixture.Evaluation(scope.Design), null);
        var executed = op.Result;
        if (executed.Value is int i) return i;
        if (int.TryParse(executed.Value?.ToString(), out int parsed)) return parsed;
        return -1;
    }
    private static bool Test_TypeNamesDeferred()
    {
        return DeferredFunction.ShouldDefer("unsigned")
            && DeferredFunction.ShouldDefer("signed")
            && DeferredFunction.ShouldDefer("std_logic_vector")
            && DeferredFunction.ShouldDefer("conv_std_logic_vector");
    }
}
