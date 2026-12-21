using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Xunit;
using Interpreter.Engine.Execution;
using Interpreter.Engine.Models;
using Interpreter.Ir.Statements;
using Interpreter.Vhdl.Models;

namespace Kmila.Engine.Tests;

/// <summary>
/// v3.2.7 G145 (rule 25): a failure of Kmila itself while a statement runs says where — the statement's
/// line and text and the process — instead of a bare «InvalidOperationException: Stack empty.»; the
/// original exception stays as the inner one (its stack goes to the log, not to the message).
/// </summary>
public class InternalFailureLocationTests
{
    // A statement whose execution fails inside Kmila, as the evaluator's empty stack did in G145.
    private sealed class FailingStatement : IrStatement
    {
        public override string Text => "data_delayed <= data_in'delayed(PULSE_WIDTH)";
        public override T Accept<T>(IIrStatementVisitor<T> visitor) => throw new NotSupportedException("the test statement is never described");
        internal override IEnumerable<IrNode> Nodes() => [];
        internal override Flow Execute(Executor x) => throw new InvalidOperationException("Stack empty.");
    }

    [Fact]
    public void A_failure_of_Kmila_names_the_statement_its_line_and_the_process()
    {
        var executor = new Executor(EngineFixture.Evaluation(), scheduler: null, conditionTaken: null, owner: "the concurrent statement at line 13");
        executor.Start([new FailingStatement { SourceLine = 13 }]);
        var failure = Assert.Throws<InternalRunException>(() => executor.Run());
        string shown = RunMessage.Describe(failure, "delayed_attr.vhdl", 0);
        const string expected = "delayed_attr.vhdl:13:@0ms:(internal error): InvalidOperationException: Stack empty. — while running "
            + "'data_delayed <= data_in'delayed(PULSE_WIDTH)' in the concurrent statement at line 13; "
            + "this is a Kmila failure, not an error of the design: please report it with the design";
        Assert.True(shown == expected, $"the message of a Kmila failure in a statement:\nexpected: {expected}\ngot:      {shown}");
        Assert.True(failure.InnerException is InvalidOperationException { Message: "Stack empty." },
            $"the original exception must stay as the inner one (for the log); got {failure.InnerException?.GetType().Name ?? "none"}: {failure.InnerException?.Message}");
    }

    [Fact]
    public void A_failure_in_a_function_body_learns_the_process_that_called_it()
    {
        // The function's own executor has no process; the process's executor adds it.
        var located = new InternalRunException(new InvalidOperationException("Stack empty."), 7, "return x + 1", "pkg_body.vhdl", process: null);
        var named = located.In("process \"stim\"");
        Assert.True(named.Process == "process \"stim\"" && named.Line == 7 && named.File == "pkg_body.vhdl" && named.Statement == "return x + 1",
            $"expected the same statement, line 7 of pkg_body.vhdl, in process \"stim\"; got '{named.Statement}' at {named.File}:{named.Line} in {named.Process ?? "(none)"}");
        Assert.Same(named, named.In("process \"other\"")); // the innermost process that ran it is kept
    }
}
