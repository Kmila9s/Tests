using Interpreter.Models;
using Interpreter.Repositories;
using Interpreter.Services;
using Parser.Models;
using Parser.Repositories;
using static Parser.Models.Constants;

namespace Kmila.Shared.Tests;

// Subprogram calls (v3.2.2): a procedure's body is compiled once (SubprogramBody) and every
// call runs it in its own Activation — signal formals forward to the actual signal, variable
// formals are copies (copied back for out/inout), and leaving a call restores the caller's
// cells (recursion). Engine-level behaviour against GHDL is covered by the bench (144–146,
// 153, 156) and the gap fixtures (g107–g109, recursion, two processes, LRM copy).
public class ProcedureFrameTests
{
    private static TokenStream StreamFrom(string source)
    {
        var tokenizer = new Tokenizer();
        tokenizer.ReadString(source);
        tokenizer.Evaluate();
        return new TokenStream(tokenizer.GetDictionaryType());
    }

    private static ProcedureCallStatement Call(string text, HashSet<Variable> scope)
    {
        var call = new ProcedureCallStatement(scope, StreamFrom(text));
        call.Syntetize();
        return call;
    }

    private static FunctionDefinition Procedure(string name, string body, params ParameterDefinition[] formals)
    {
        var def = new FunctionDefinition { Name = name, IsPure = false, BodyRaw = body, Parameters = [.. formals] };
        FunctionRegistry.Instance.Register(def);
        return def;
    }

    // ProcedureFrame carries the call's activation and the resume point the engine's drain relies on.
    [Fact]
    public void ProcedureFrame_HoldsActivationAndResumePoint()
    {
        try
        {
            Procedure("noop", "null ;");
            var call = Call("noop ;", []);
            var activation = call.Activate();
            Assert.NotNull(activation);
            var frame = new ProcedureFrame { Activation = activation!, CallRef = call, InnerPc = 0 };
            Assert.IsAssignableFrom<IProcessFrame>(frame);
            frame.InnerPc = 2;
            Assert.Equal(2, frame.InnerPc);
            Assert.Same(call, frame.CallRef);
            Assert.Single(frame.Activation.Body.Tasks);
        }
        finally { FunctionRegistry.Instance.Clear(); }
    }

    // A wait at the top of a subprogram body is a statement of its own (not swallowed).
    [Fact]
    public void ParseStatements_CapturesTopLevelWait()
    {
        var tasks = SubprogramBody.ParseStatements(StreamFrom("wait for 15 ns ; report \"done\" ;"), []);

        var wait = Assert.Single(tasks.OfType<WaitForStatement>());
        Assert.True(wait.IsTimed);
        Assert.Equal(15 * PhysicalTime.FsPerNs, wait.DelayFs);
    }

    // A wait inside an if branch of the body survives the parse.
    [Fact]
    public void ParseStatements_CapturesWaitInsideIfBranch()
    {
        var s = new Variable("s", "0", DATATYPES.STD_LOGIC);
        var tasks = SubprogramBody.ParseStatements(StreamFrom(
            "if s = '0' then wait for 20 ns ; s <= '1' ; else wait for 10 ns ; s <= '0' ; end if ;"), [s]);

        var ifs = Assert.Single(tasks.OfType<IfStructure>());
        Assert.Contains(ifs.Branches, b => b.Tasks.OfType<WaitForStatement>().Any());
    }

    // report / assert are statements of their own.
    [Fact]
    public void ParseStatements_DispatchesReportAndAssert()
    {
        var tasks = SubprogramBody.ParseStatements(StreamFrom("report \"hi\" ; assert true report \"ok\" severity note ;"), []);

        Assert.Contains(tasks, t => t is ReportStatement);
        Assert.Contains(tasks, t => t is AssertStatement);
    }

    // A signal formal is its actual signal while the call runs: the compiled body writes the
    // formal's slot, which forwards to the caller's signal; leaving the call unbinds it.
    [Fact]
    public void SignalFormal_ForwardsToTheActualSignal()
    {
        try
        {
            Procedure("toggle", "s <= '1' ;",
                new ParameterDefinition { Name = "s", Type = DATATYPES.STD_LOGIC, Mode = ParameterMode.InOut, IsSignal = true });
            var state = new Variable("state", "0", DATATYPES.STD_LOGIC);
            var activation = Call("toggle ( state ) ;", [state])!.Activate()!;
            var slot = Assert.Single(activation.Body.Tasks.OfType<Operation>()).Result;

            activation.Enter();
            Assert.Same(state, slot.Cell);
            slot.Value = "1";
            Assert.Equal("1", state.Value);
            activation.Leave(0);
            Assert.Null(slot.BoundCell);
        }
        finally { FunctionRegistry.Instance.Clear(); }
    }

    // Each call has its own copy of a variable formal; leaving an inner call (a recursion)
    // points the slot back at the outer call's cell.
    [Fact]
    public void Leave_RestoresTheCallersCells()
    {
        try
        {
            Procedure("p", "null ;", new ParameterDefinition { Name = "n", Type = DATATYPES.INTEGER, Mode = ParameterMode.In });
            var v = new Variable("v", 1, DATATYPES.INTEGER);
            var call = Call("p ( v ) ;", [v]);
            var outer = call.Activate()!;
            v.Value = 2;
            var inner = call.Activate()!;
            var slot = outer.Body.Formals[0];

            outer.Enter();
            Assert.Equal("1", slot.Value.ToString());
            inner.Enter();
            Assert.Equal("2", slot.Value.ToString());
            inner.Leave(0);
            Assert.Equal("1", slot.Value.ToString());
            outer.Leave(0);
        }
        finally { FunctionRegistry.Instance.Clear(); }
    }

    // An out variable formal is copied back to its actual when the call ends — also to a part (x(2)).
    [Fact]
    public void OutVariableFormal_IsCopiedBackToAPartActual()
    {
        try
        {
            Procedure("setbit", "b := '1' ;", new ParameterDefinition { Name = "b", Type = DATATYPES.STD_LOGIC, Mode = ParameterMode.Out });
            var x = new Variable("x", "0000", DATATYPES.STD_LOGIC_VECTOR, 4) { PortType = PortType.OUT };
            x.SetDeclaredRange(3, 0, isDownto: true);
            var call = Call("setbit ( x ( 2 ) ) ;", [x]);

            call.ExecuteAsync().GetAwaiter().GetResult();

            Assert.Equal("0100", x.Value);
        }
        finally { FunctionRegistry.Instance.Clear(); }
    }

    // Named association in any order and default values (G109).
    [Fact]
    public void Association_NamedInAnyOrderAndDefaults()
    {
        ParameterDefinition[] formals =
        [
            new() { Name = "a", Type = DATATYPES.INTEGER },
            new() { Name = "k", Type = DATATYPES.INTEGER, DefaultValue = "3" },
            new() { Name = "r", Type = DATATYPES.INTEGER, Mode = ParameterMode.Out, IsSignal = true },
        ];

        Assert.Equal(["10", "3", "q"], ParameterAssociation.Bind(formals, ["r => q", "a => 10"], "scaled", 0));
        Assert.Equal(["5", "3", "q"], ParameterAssociation.Bind(formals, ["5", "r => q"], "scaled", 0));
        Assert.Equal(["5", "7", null], ParameterAssociation.Bind(formals, ["5", "7", "open"], "scaled", 0));
        Assert.Throws<ParserException>(() => ParameterAssociation.Bind(formals, ["z => 1"], "scaled", 0));
    }
}
