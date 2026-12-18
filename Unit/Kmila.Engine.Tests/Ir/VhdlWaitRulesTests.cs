using Interpreter.Ir;
using Xunit;
using Interpreter.Ir.Statements;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// The transitive wait analysis of the VHDL front-end (v3.2.4 E): which processes wait (and so
/// are wait-driven), through how many calls, and the equivalent process of a concurrent call of
/// a procedure that waits (G120, LRM 11.4).
/// </summary>
public class VhdlWaitRulesTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity waits is end entity;
        architecture sim of waits is
          signal a, y : std_logic := '0';
          signal n : integer := 0;
          procedure b_waits is
          begin
            wait for 1 ns;
          end procedure;
          procedure a_calls is
          begin
            b_waits;
          end procedure;
          procedure pong(k : integer);
          procedure ping(k : integer) is
          begin
            if k > 0 then pong(k - 1); end if;
          end procedure;
          procedure pong(k : integer) is
          begin
            if k > 0 then ping(k - 1); end if;
          end procedure;
          procedure follow(signal i : in std_logic; signal o : out std_logic; signal cnt : inout integer) is
          begin
            o <= i;
            wait for 1 ns;
            cnt <= cnt + 1;
          end procedure;
        begin
          deep : process
          begin
            y <= not y;
            a_calls;
          end process;
          inner : process
          begin
            if a = '1' then
              for i in 0 to 1 loop
                wait for 1 ns;
              end loop;
            end if;
            wait;
          end process;
          rec : process (a)
          begin
            ping(2);
          end process;
          follow(a, y, n);
        end architecture;
        """;

    private static readonly Lazy<IrDesign> Lowered = new(() =>
    {
        var unit = EngineFixture.AnalyzeSource(Design);
        unit.ThrowIfFailed();
        return unit.IrOf(unit.Entities.Single());
    });

    private static IrProcess Process(string label) =>
        Lowered.Value.Processes.SingleOrDefault(p => p.Label == label)
        ?? throw new Xunit.Sdk.XunitException($"no process '{label}': [{string.Join(", ", Lowered.Value.Processes.Select(p => $"{p.Label ?? "<unlabeled>"} {p.Origin} {p.SensitivityKind} L{p.SourceLine}"))}]");

    [Fact]
    public void A_wait_two_calls_deep_makes_the_process_wait_driven()
    {
        var deep = Process("deep");
        Assert.True(deep.SensitivityKind == IrSensitivityKind.Wait, $"deep: expected Wait (the wait is two calls down), got {deep.SensitivityKind}");
        var call = IrWalk.Descendants(deep.Body).OfType<IrCall>().Single();
        Assert.True(call.MayWait, "a_calls reaches b_waits' wait: MayWait must be true");
    }

    [Fact]
    public void A_wait_inside_an_if_and_a_loop_is_found()
    {
        var inner = Process("inner");
        Assert.True(inner.SensitivityKind == IrSensitivityKind.Wait, $"inner: expected Wait, got {inner.SensitivityKind}");
    }

    [Fact]
    public void Mutual_recursion_without_waits_ends_and_is_not_a_wait()
    {
        var rec = Process("rec");
        Assert.True(rec.SensitivityKind == IrSensitivityKind.Explicit && rec.Sensitivity.Single().Name == "a",
            $"rec: a process with a sensitivity list whose calls never wait stays sensitive, got {rec.SensitivityKind}");
        Assert.False(IrWalk.Descendants(rec.Body).OfType<IrCall>().Single().MayWait, "ping/pong never wait");
    }

    [Fact]
    public void A_concurrent_call_that_waits_is_the_call_then_wait_on_its_inputs()
    {
        var follow = Lowered.Value.Processes.SingleOrDefault(p => p.Origin == IrProcessOrigin.Equivalent && p.Body.FirstOrDefault() is IrCall)
            ?? throw new Xunit.Sdk.XunitException($"no equivalent process of a call: [{string.Join(", ", Lowered.Value.Processes.Select(p => $"{p.Label} {p.Origin} [{string.Join("; ", p.Body.Select(b => b.Text))}]"))}]");
        Assert.True(follow.SensitivityKind == IrSensitivityKind.Wait && follow.Sensitivity.Count == 0,
            $"follow(a, y, n): expected a wait-driven process, got {follow.SensitivityKind} on [{string.Join(", ", follow.Sensitivity.Select(s => s.Name))}]");
        Assert.True(follow.Body is [IrCall, IrWait], $"body: [{string.Join(", ", follow.Body.Select(s => s.Text))}]");
        var wait = (IrWait)follow.Body[1];
        var on = wait.On.Select(s => s.Name).OrderBy(n => n).ToList();
        Assert.True(on.SequenceEqual(["a", "n"]) && !wait.Forever,
            $"LRM 11.4: wait on the in/inout actuals (a, n), not the out actual y; got [{string.Join(", ", on)}], forever={wait.Forever}");
        Assert.True(follow.SourceLine == 49 && wait.SourceLine == 49, $"lines: process {follow.SourceLine}, wait {wait.SourceLine} (expected the call's, 49)");
    }

    [Fact]
    public void A_concurrent_call_that_never_waits_is_sensitive_only_to_its_inputs()
    {
        // G120-out (LRM 11.4): the equivalent process of `inv(a, y);` waits on the actuals of the
        // in/inout formals only; waking on its own out actual made it run twice per change.
        var unit = EngineFixture.AnalyzeSource("""
            entity g120out is end entity;
            architecture sim of g120out is
              signal a, y : bit := '0';
              procedure inv(signal i : in bit; signal o : out bit) is
              begin
                o <= not i;
              end procedure;
            begin
              inv(a, y);
            end architecture;
            """);
        unit.ThrowIfFailed();
        var design = unit.IrOf(unit.Entities.Single(e => e.Name == "g120out"));
        var call = design.Processes.Single(p => p.Origin == IrProcessOrigin.Equivalent);
        var on = call.Sensitivity.Select(s => s.Name).OrderBy(n => n).ToList();
        Assert.True(call.SensitivityKind != IrSensitivityKind.Wait && on.SequenceEqual(["a"]),
            $"inv(a, y): expected sensitivity on the in actual [a] only, got {call.SensitivityKind} on [{string.Join(", ", on)}]");
    }
}
