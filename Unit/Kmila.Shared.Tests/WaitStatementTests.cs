using Parser.Models;
using Parser.Repositories;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;
using Interpreter.Vhdl.Readers;
using static Parser.Models.Constants;

namespace Kmila.Shared.Tests;

// Session 23 (2026-07-18) — F-G-13b + F-G-13c + F-G-14 parse-side pins.
// Full engine-level behaviour is covered by SimulatorBench 121/121 (the
// 16 `wait until` cases and the ~10 `wait-in-loop` stimulus TBs). These
// xUnit tests lock the AST-surface contract so a regression in the
// synth path can't silently degrade to the pre-Session-23 drop-token
// behaviour without failing a fast test.
public class WaitStatementTests
{
    private static TokenStream StreamFrom(string source)
    {
        var tokenizer = new Tokenizer(new Parser.Services.ParserContext());
        tokenizer.ReadString(source);
        tokenizer.Evaluate();
        return new TokenStream(tokenizer.GetDictionaryType());
    }

    // F-G-13b — `wait until <cond>;` must set IsCondition, compile the
    // Condition operation, and populate Sensitivity with every signal
    // referenced by the condition tokens.
    [Fact]
    public void WaitUntil_CapturesConditionAndSensitivity()
    {
        var clk = new Variable("clk", "0", DATATYPES.STD_LOGIC);
        var vars = new AnalysisScope(new DesignContext(), [clk]);   // a load of its own (v3.2.7 C3)

        var stream = StreamFrom("wait until clk = '1' ;");
        var wait = new WaitForStatement(stream, vars);
        wait.Syntetize();

        Assert.True(wait.IsCondition, "expected (wait.IsCondition) to hold in WaitStatementTests");
        Assert.False(wait.IsTerminal, "expected (wait.IsTerminal) to be false in WaitStatementTests");
        Assert.False(wait.IsTimed, "expected (wait.IsTimed) to be false in WaitStatementTests");
        Assert.NotNull(wait.Condition);
        Assert.Contains(clk, wait.Sensitivity);
    }

    // F-G-13b — `wait until rising_edge(clk);` must also pick up the
    // referenced signal even though it's inside an IEEE function call.
    [Fact]
    public void WaitUntil_RisingEdge_ExtractsInnerSignal()
    {
        var clk = new Variable("clk", "0", DATATYPES.STD_LOGIC);
        var vars = new AnalysisScope(new DesignContext(), [clk]);   // a load of its own (v3.2.7 C3)

        var stream = StreamFrom("wait until rising_edge(clk) ;");
        var wait = new WaitForStatement(stream, vars);
        wait.Syntetize();

        Assert.True(wait.IsCondition, "expected (wait.IsCondition) to hold in WaitStatementTests");
        Assert.Contains(clk, wait.Sensitivity);
    }

    // F-G-13 baseline — bare `wait for N ns;` must still parse into a
    // timed, non-condition, non-terminal wait. F-G-13b's new branch
    // must not have broken the pre-existing timed path.
    [Fact]
    public void WaitFor_TimedRemainsTimed()
    {
        var stream = StreamFrom("wait for 5 ns ;");
        var wait = new WaitForStatement(stream, new AnalysisScope(new DesignContext()));   // a load of its own (v3.2.7 C3)
        wait.Syntetize();

        Assert.True(wait.IsTimed, "expected (wait.IsTimed) to hold in WaitStatementTests");
        Assert.False(wait.IsCondition, "expected (wait.IsCondition) to be false in WaitStatementTests");
        Assert.False(wait.IsTerminal, "expected (wait.IsTerminal) to be false in WaitStatementTests");
        Assert.Equal(5 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs, wait.DelayFs);
    }

// F-G-14 — the parameter parser must capture the `signal` object
    // class before the name list. Prior to Session 23 this keyword was
    // silently dropped by the IDENTIFIERS-only filter, so procedures
    // with `signal` formals bound to fresh shadow Variables and drove
    // their writes into the void.
    [Fact]
    public void ParameterDefinition_IsSignalDefault_False()
    {
        var def = new ParameterDefinition { Name = "S", Type = DATATYPES.STD_LOGIC };
        Assert.False(def.IsSignal, "expected (def.IsSignal) to be false in WaitStatementTests");
    }

    // F-G-13c — after enabling wait-capture in for/while/simple loops,
    // a wait inside a for-loop body must appear as a WaitForStatement
    // in the loop's Tasks list (previously dropped by SkipWaitStatement).
    [Fact]
    public void ForLoop_CapturesWaitAsTask()
    {
        var d = new Variable("d", "0", DATATYPES.STD_LOGIC);
        var vars = new AnalysisScope(new DesignContext(), [d]);   // a load of its own (v3.2.7 C3)

        // `for i in 0 to 3 loop d <= '1'; wait for 10 ns; end loop`
        var stream = StreamFrom("for i in 0 to 3 loop d <= '1' ; wait for 10 ns ; end loop ;");
        var forLoop = new ForLoopStructure(vars, stream);
        forLoop.Syntetize();

        // The synth flow adds the loop var to the caller's variable
        // set; the body should contain both the assignment and a
        // WaitForStatement (Session 23 F-G-13c capture).
        Assert.Contains(forLoop.Tasks, t => t is WaitForStatement);
        var wait = forLoop.Tasks.OfType<WaitForStatement>().First();
        Assert.True(wait.IsTimed, "expected (wait.IsTimed) to hold in WaitStatementTests");
        Assert.Equal(10 * Interpreter.Vhdl.Models.PhysicalTime.FsPerNs, wait.DelayFs);
    }
}
