using System.Reflection;
using Interpreter.Ir;
using Interpreter.Services;

namespace Interpreter.Tests;

/// <summary>
/// Gives an assignment a hand-built postfix item list (synthesis tests that feed the
/// lowering exactly the operands a parse would produce).
/// </summary>
internal static class OperationItems
{
    public static void Replace(Operation op, IReadOnlyList<object> items)
    {
        var field = typeof(Operation).GetField($"<{nameof(Operation.Expr)}>k__BackingField",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Operation.Expr has no backing field");
        field.SetValue(op, new IrExpr([.. items], op.Expr.Text, op.SourceLine));
    }
}
