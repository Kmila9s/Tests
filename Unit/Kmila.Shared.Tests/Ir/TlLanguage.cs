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
/// rule (only 0→1 rises; X→1 does not), its own kernels and operator rules, case-sensitive names. If the engine still used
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

        public override bool IsRising(char from, char to) => from == '0' && to == '1';
        public override bool IsFalling(char from, char to) => from == '1' && to == '0';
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

    /// <summary>A tl signal: one bit, or a vector of <paramref name="width"/> bits.</summary>
    public static IrSignal Signal(string name, int width = 1, string? initial = null) => new()
    {
        Name = name, Kind = IrObjectKind.Signal, Type = width == 1 ? IrTypeKind.Logic : IrTypeKind.LogicVector, Width = width,
        Range = width == 1 ? null : new IrRange(width - 1, 0, Downto: true), DeclaredType = new IrType("tl_bits", Resolved: true),
        InitialValue = initial, HasInitializer = initial is not null,
    };

    /// <summary>A tl constant operand: a bit (<c>'1'</c>) or a vector (<c>"0101"</c>).</summary>
    public static IrEval Const(string bits) => new IrEvalOperand(bits.Length == 1
        ? new IrConstant(IrValue.Logic(bits[0]), Bit)
        : new IrConstant(IrValue.Vector(LogicVector.Parse(bits)), Bits(bits.Length)));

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
    public static IrProcess Process(string label, int line, params IrStatement[] body) => new()
    {
        Label = label, SourceLine = line, Origin = IrProcessOrigin.Written, SensitivityKind = IrSensitivityKind.Wait, Body = body,
    };
}
