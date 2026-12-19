using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Xunit;
using Interpreter.Ir.Statements;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// <see cref="IrWalk"/> is the one walk over bodies (v3.2.4 D3). A subprogram's loop-parameter
/// slots come from it, so their order (an activation's cell layout) must stay the source
/// pre-order it had before (v3.2.3: a loop's parameter before the loops nested in it).
/// </summary>
public class IrWalkTests
{
    [Fact]
    public void Loop_parameters_of_a_body_keep_their_pre_order()
    {
        var unit = EngineFixture.AnalyzeSource("""
            entity loops is port (y : out integer); end entity;
            architecture rtl of loops is
              function f(n : integer) return integer is
                variable acc : integer := 0;
              begin
                for i in 0 to 1 loop
                  for j in 0 to 1 loop
                    acc := acc + i + j;
                  end loop;
                  if n > 0 then
                    for k in 0 to 1 loop acc := acc + k; end loop;
                  end if;
                end loop;
                return acc;
              end function;
            begin
              y <= f(1);
            end architecture;
            """);
        unit.ThrowIfFailed();
        var ir = unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
        var call = ir.Processes.SelectMany(p => p.Body).OfType<IrAssign>().Single().Alternatives.Single().Value as IrFunctionCall
            ?? throw new Xunit.Sdk.XunitException("y <= f(1) must read as a call");
        var callee = call.Callee ?? throw new Xunit.Sdk.XunitException("f has a body: its callee must be described");
        var names = callee.LoopParameters.Select(p => p.Name).ToList();
        Assert.True(names.SequenceEqual(["i", "j", "k"]), $"loop parameters: expected [i, j, k], got [{string.Join(", ", names)}]");
        Assert.True(callee.Locals.Single() is { Name: "acc", Kind: IrObjectKind.Variable }, $"locals: [{string.Join(", ", callee.Locals)}]");
        var nodes = IrWalk.Nodes(((IrReturn)callee.Body[^1]).Value!.Root).ToList();
        Assert.True(nodes.Single() is IrRef { Signal.Kind: IrObjectKind.Variable }, $"return acc: [{string.Join(", ", nodes)}]");
    }
}
