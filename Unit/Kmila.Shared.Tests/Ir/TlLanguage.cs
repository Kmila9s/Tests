#pragma warning disable KMILA_IR_PRELIMINARY // v3.3.3 N3: this test exists to use the core's preliminary API to build IR
using Interpreter.Engine.Models;
using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Interpreter.Ir.Statements;
using Interpreter.Ir.Values;

namespace Kmila.Shared.Tests.Ir;

/// <summary>
/// «tl», a toy language that is not VHDL (v3.3.3 N3, spec of PLAN_2026-12-20_v331 section Z): built only from what the core
/// exports, without access to its internals. Four states {0, 1, X, Z} resolved by wired-AND (not IEEE 1164), its own edge
/// rule (any change into 1 rises, X→1 and Z→1 too, where IEEE 1164 needs a 0 before), its own kernels and operator rules, case-sensitive names. If the engine still used
/// a VHDL rule anywhere (std_logic's resolution, its edges, numeric_std's widths), a run of a tl design would show it.
/// </summary>
internal static class Tl
{
    /// <summary>tl's logic: 0 1 X Z, written 0 1 x z in a VCD.</summary>
    public sealed class Logic : IrLogicSystem
    {
        public static readonly Logic Instance = new();
        public override string Name => "tl 4-state wired-AND";
        public override string States => "01XZ";
        public override char VcdChar(char c) => IrLogic.Norm(c) switch { '0' => '0', '1' => '1', 'Z' => 'z', _ => 'x' };

        /// <summary>Wired-AND: a 0 wins, Z drives nothing, 1 with 1 is 1, anything else is X.</summary>
        public override char Resolve(char a, char b) =>
            a == 'Z' ? b : b == 'Z' ? a : a == '0' || b == '0' ? '0' : a == '1' && b == '1' ? '1' : 'X';

        /// <summary>tl's edge: any change into 1 rises (X→1 too, which is no rising_edge in IEEE 1164), any change into 0 falls.</summary>
        public override bool IsRising(char from, char to) => from != '1' && to == '1';
        public override bool IsFalling(char from, char to) => from != '0' && to == '0';
    }

    /// <summary>tl's operator rules: a comparison is one bit; anything else as wide as its wider operand (not numeric_std).</summary>
    public sealed class Rules : IIrOperatorRules
    {
        public static readonly Rules Instance = new();
        public int ResultWidth(IrOp op, int leftWidth, IrTypeKind leftType, int rightWidth, IrTypeKind rightType) =>
            op is IrOp.Eq ? 1 : Math.Max(leftWidth, rightWidth);
        public long? FoldInteger(IrOp op, long left, long right) => op == IrOp.Add ? (left + right) & 0xF : null;
    }

    /// <summary>A tl value's form: its kind and width.</summary>
    public sealed record Form(IrTypeKind K, int Width) : IrForm
    {
        public override IrTypeKind Kind => K;
    }

    public static readonly Form Bit = new(IrTypeKind.Logic, 1);
    public static Form Bits(int width) => new(IrTypeKind.LogicVector, width);

    /// <summary>The runtime of a tl load: case-sensitive names and tl's operator rules.</summary>
    public static IrBasicRuntime NewRuntime() => new(IrNames.CaseSensitive, Rules.Instance);

    /// <summary>
    /// A tl signal: one bit, or a vector of <paramref name="width"/> bits, declared <paramref name="order"/>-th in the design
    /// (its place: the VCD lists a scope's objects in that order, as a front-end declares them).
    /// </summary>
    public static IrSignal Signal(string name, int order, int width = 1, string? initial = null) => new()
    {
        Place = new IrPlace([], name, order),
        Name = name, Kind = IrObjectKind.Signal, Type = width == 1 ? IrTypeKind.Logic : IrTypeKind.LogicVector, Width = width,
        Range = width == 1 ? null : new IrRange(width - 1, 0, Downto: true), DeclaredType = new IrType("tl_bits", Resolved: true),
        InitialValue = initial, HasInitializer = initial is not null,
    };

    /// <summary>A tl constant operand: a bit (<c>'1'</c>) or a vector (<c>"0101"</c>).</summary>
    public static IrEval Const(string bits) => new IrEvalOperand(bits.Length == 1
        ? new IrConstant(IrValue.Logic(bits[0]), Bit)
        : new IrConstant(IrValue.Vector(LogicVector.Parse(bits)), Bits(bits.Length)));

    /// <summary>A tl object read now, as a bit or a vector of its width.</summary>
    public static IrEval Read(IrSignal signal) => new IrEvalOperand(new IrObjectRead(signal, signal.Width == 1 ? Bit : Bits(signal.Width)));

    // The states of a value, one character per bit (a bit is one state).
    private static string StatesOf(IrValue v) => v.Kind == IrValueKind.Logic ? v.LogicChar.ToString() : v.ToString();

    private static IrValue OfStates(string bits) => bits.Length == 1 ? IrValue.Logic(bits[0]) : IrValue.Vector(LogicVector.Parse(bits));

    /// <summary>tl's <c>and</c>, bit by bit: a 0 wins, 1 and 1 is 1, anything else (X, Z) is X. Both sides as wide.</summary>
    public sealed class And : IIrBinaryKernel
    {
        public static readonly And Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            string a = StatesOf(l), b = StatesOf(r);
            if (a.Length != b.Length) throw new SimulationRuntimeException($"tl's and takes operands of one width: {a.Length} and {b.Length} bits", 0);
            var bits = new char[a.Length];
            for (int i = 0; i < bits.Length; i++)
                bits[i] = a[i] == '0' || b[i] == '0' ? '0' : a[i] == '1' && b[i] == '1' ? '1' : 'X';
            form = a.Length == 1 ? Bit : Bits(a.Length);
            return OfStates(new string(bits));
        }
    }

    /// <summary>tl's <c>=</c>: one bit, X when a side has an X or a Z, else 1 when the states are the same.</summary>
    public sealed class Eq : IIrBinaryKernel
    {
        public static readonly Eq Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            string a = StatesOf(l), b = StatesOf(r);
            form = Bit;
            if ((a + b).Any(c => c is 'X' or 'Z')) return IrValue.Logic('X');
            return IrValue.Logic(a == b ? '1' : '0');
        }
    }

    /// <summary>tl's <c>+</c> over vectors of 0 and 1: unsigned, modulo 2^width; a side with X or Z gives all X.</summary>
    public sealed class Add : IIrBinaryKernel
    {
        public static readonly Add Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            string a = StatesOf(l), b = StatesOf(r);
            int width = Math.Max(a.Length, b.Length);
            form = Bits(width);
            if (!LogicVector.TryToInteger(a, signed: false, out var x) || !LogicVector.TryToInteger(b, signed: false, out var y))
                return OfStates(new string('X', width));
            return OfStates(LogicVector.FromInteger(x + y, width));
        }
    }

    /// <summary>tl's <c>xor</c> of two bits: X when a side is not 0 or 1.</summary>
    public sealed class Xor : IIrBinaryKernel
    {
        public static readonly Xor Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            char a = StatesOf(l)[0], b = StatesOf(r)[0];
            form = Bit;
            return IrValue.Logic(a is '0' or '1' && b is '0' or '1' ? (a == b ? '0' : '1') : 'X');
        }
    }

    /// <summary>tl's <c>v[i]</c>: bit i of a vector numbered from its right end (i = 0 is the last state written).</summary>
    public sealed class Index : IIrBinaryKernel
    {
        public static readonly Index Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            string bits = StatesOf(l);
            long i = r.Int64;
            if (i < 0 || i >= bits.Length) throw new SimulationRuntimeException($"tl's index {i} is outside the {bits.Length} bits of the vector", 0);
            form = Bit;
            return IrValue.Logic(bits[bits.Length - 1 - (int)i]);
        }
    }

    /// <summary>tl's integer <c>-</c>.</summary>
    public sealed class Sub : IIrBinaryKernel
    {
        public static readonly Sub Instance = new();
        public IrValue Apply(EvalContext ctx, IrValue l, IrForm lf, IrValue r, IrForm rf, out IrForm form)
        {
            form = Int;
            return IrValue.Integer(l.Int64 - r.Int64);
        }
    }

    /// <summary><c>s &lt;= bits</c> (or <c>s := bits</c> for a variable) at <paramref name="line"/>.</summary>
    public static IrAssign Drive(IrSignal s, string bits, int line, bool variable = false) =>
        IrAssign.Simple(new IrSignalTarget(s), Expr(bits, line, Const(bits)), variable, line);

    /// <summary>
    /// The clock and counter several designs share: <c>clk</c> starts at 1 and toggles every 5 ns (lines 3–7); on its
    /// rising edge <c>cnt &lt;= cnt + 0001</c> (lines 9–11).
    /// </summary>
    public static IrProcess[] ClockAndCounter(IrSignal clk, IrSignal cnt) =>
    [
        Process("clock", 3, Drive(clk, "1", 4), IrWait.ForTime(5_000_000, 5), Drive(clk, "0", 6), IrWait.ForTime(5_000_000, 7)),
        Process("count", 9,
            IrWait.UntilTrue(Rising(clk, 10), 10),
            IrAssign.Simple(new IrSignalTarget(cnt), Binary("cnt + 0001", 11, Add.Instance, Read(cnt), Const("0001")), false, 11)),
    ];

    /// <summary><paramref name="left"/> op <paramref name="right"/> as one expression (the binary operator's site).</summary>
    public static IrExpr Binary(string text, int line, IIrBinaryKernel kernel, IrEval left, IrEval right) =>
        IrExpr.Compile(text, line, self => new IrEvalBinary(kernel, left, right, self));

    /// <summary>The bit tl's conditions read: <c>1</c> holds.</summary>
    public static bool Truth(IrValue v) => v.Kind == IrValueKind.Boolean ? v.Bool : v.Kind == IrValueKind.Logic && v.LogicChar == '1';

    /// <summary><c>rising(s)</c>: a rising edge of <paramref name="s"/> now by tl's rule, as a condition.</summary>
    public static IrExpr Rising(IrSignal s, int line) =>
        IrExpr.Compile($"rising({s.Name})", line, _ => new IrEvalOperand(new IrEdgeRead(s, rising: true, Bit)), Truth);

    /// <summary>An expression whose tree does not need its site (no binary operator).</summary>
    public static IrExpr Expr(string text, int line, IrEval tree) => IrExpr.Compile(text, line, _ => tree);

    /// <summary><c>report "message"</c>: a note at the line it is written on.</summary>
    public static IrAction Report(string message, int line) =>
        new(IrActionKind.Report, $"report \"{message}\"", new Note(message, line)) { SourceLine = line };

    private sealed class Note(string message, int line) : IIrAction
    {
        public SimulationEnd? Run(EvalContext ctx)
        {
            ctx.Simulation.Reports.Emit(message, "note", line);
            return null;
        }
    }

    /// <summary>A process that runs its statements and starts again at the top, suspending only at its waits.</summary>
    public static IrProcess Process(string label, int line, params IrStatement[] body) => Process(label, line, [], body);

    /// <summary>A tl process with its own variables.</summary>
    public static IrProcess Process(string label, int line, IReadOnlyList<IrSignal> variables, params IrStatement[] body) => new()
    {
        Label = label, SourceLine = line, Origin = IrProcessOrigin.Written, SensitivityKind = IrSensitivityKind.Wait, Body = body,
        Variables = variables,
    };

    /// <summary>A tl process variable of one bit (it starts at X).</summary>
    public static IrSignal Variable(string name) => new()
    {
        Name = name, Kind = IrObjectKind.Variable, Type = IrTypeKind.Logic, Width = 1, DeclaredType = new IrType("tl_bit", Resolved: false),
    };

    /// <summary>A formal of a tl routine: one bit or a vector of <paramref name="width"/> bits.</summary>
    public static IrSignal Formal(string name, int width = 1) => new()
    {
        Name = name, Kind = IrObjectKind.Parameter, Type = width == 1 ? IrTypeKind.Logic : IrTypeKind.LogicVector, Width = width,
        Range = width == 1 ? null : new IrRange(width - 1, 0, Downto: true), DeclaredType = new IrType("tl_bits", Resolved: false),
    };

    /// <summary>An integer formal of a tl routine.</summary>
    public static IrSignal IntegerFormal(string name) => new()
    {
        Name = name, Kind = IrObjectKind.Parameter, Type = IrTypeKind.Integer, Width = 32, DeclaredType = new IrType("integer", Resolved: false),
    };

    /// <summary>The integer parameter of a tl for loop.</summary>
    public static IrSignal LoopParameter(string name) => new()
    {
        Name = name, Kind = IrObjectKind.LoopParameter, Type = IrTypeKind.Integer, Width = 32, DeclaredType = new IrType("integer", Resolved: false),
    };

    /// <summary>tl's integers (the loop's parameter and bounds).</summary>
    public static readonly Form Int = new(IrTypeKind.Integer, 32);

    /// <summary>An integer constant.</summary>
    public static IrEval Integer(long n) => new IrEvalOperand(new IrConstant(IrValue.Integer(n), Int));

    /// <summary>A tl integer read now (a loop parameter).</summary>
    public static IrEval ReadInteger(IrSignal parameter) => new IrEvalOperand(new IrObjectRead(parameter, Int));
}
