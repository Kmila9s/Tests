using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Xunit;
using Interpreter.Ir.Statements;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// The statement views of the IR (v3.2.4 D3): every statement describes its parts (targets,
/// alternatives, selectors, choices, bounds, waits, calls, actions) publicly, read from VHDL
/// through the front-end, with its source line and text; and <see cref="IrWalk"/> visits them.
/// </summary>
public class IrStatementViewTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity views is
          port (clk, a, b : in std_logic;
                sel : in std_logic_vector(1 downto 0);
                n : in integer range 0 to 15;
                y, z : out std_logic;
                w : out std_logic_vector(3 downto 0));
        end entity;
        architecture rtl of views is
          constant ONE : std_logic_vector(1 downto 0) := "01";
          signal hi, lo : std_logic;
          signal cnt : integer;
          procedure pulse(signal s : out std_logic; constant k : in integer; variable acc : inout integer) is
          begin
            s <= '1';
            acc := acc + k;
          end procedure;
        begin
          y <= a when sel = "00" else b when sel = "01" else '0';
          with sel select z <= a when "00", b when "01" | "10", '1' when others;
          (hi, lo) <= sel;
          seq : process (clk)
            variable v : integer := 0;
          begin
            if rising_edge(clk) then
              case sel is
                when "00" => w <= "0000";
                when ONE => w(0) <= a;
                when others => null;
              end case;
              case n is
                when 0 to 3 => v := 1;
                when others => v := 2;
              end case;
              for i in 0 to 3 loop
                v := v + i;
              end loop;
              for j in 0 to n loop
                next when j = 2;
              end loop;
              pulse(y, 3, v);
              assert v > 0 report "neg" severity warning;
              report "tick";
            elsif a = '1' then
              cnt <= v;
            else
              null;
            end if;
          end process;
          waits : process
          begin
            wait on a, b;
            wait until a = '1';
            wait for 5 ns;
            wait until b = '1' for 10 ns;
            std.env.stop;
            wait;
          end process;
        end architecture;
        """;

    private static readonly Lazy<IrDesign> Lowered = new(() =>
    {
        var unit = EngineFixture.AnalyzeSource(Design);
        unit.ThrowIfFailed();
        return unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
    });

    private static IrProcess Process(string label) =>
        Lowered.Value.Processes.SingleOrDefault(p => p.Label == label)
        ?? throw new Xunit.Sdk.XunitException($"no process '{label}' in [{string.Join(", ", Lowered.Value.Processes.Select(p => p.Label ?? "<eq>"))}]");

    private static IEnumerable<IrStatement> All(string label) => IrWalk.Descendants(Process(label).Body);

    private static string Describe(IrNode? n) => n?.ToString() ?? "null";

    [Fact]
    public void A_conditional_assignment_has_its_alternatives_in_order()
    {
        var assign = Lowered.Value.Processes.SelectMany(p => p.Body).OfType<IrAssign>().First(x => x.Kind == IrAssignKind.Conditional);
        var target = Assert.IsType<IrObjectTarget>(assign.Target);
        Assert.True(target.Signal?.Name == "y" && !target.IsPartial, $"target: {target}");
        var alts = assign.Alternatives;
        Assert.True(alts.Count == 3, $"y <= a when … else b when … else '0': expected 3 alternatives, got {alts.Count}");
        Assert.True(alts[0].Condition is IrBinary { Op: IrOp.Eq } && alts[0].Value is IrRef { Name: "a" } && !alts[0].IsDefault,
            $"first alternative: value {Describe(alts[0].Value)}, condition {Describe(alts[0].Condition)}");
        Assert.True(alts[2].IsDefault && alts[2].Condition is null && alts[2].Value is IrConst,
            $"last alternative: value {Describe(alts[2].Value)}, default {alts[2].IsDefault}");
        Assert.True(assign.Text.StartsWith("y <= a when", StringComparison.Ordinal), $"text: {assign.Text}");
        Assert.True(assign.SourceLine == 21, $"line: expected 21, got {assign.SourceLine}");
    }

    [Fact]
    public void A_selected_assignment_has_its_selector_and_choices()
    {
        var assign = Lowered.Value.Processes.SelectMany(p => p.Body).OfType<IrAssign>().Single(x => x.Kind == IrAssignKind.Selected);
        Assert.True(assign.Selector is IrRef { Name: "sel", Width: 2 }, $"selector: {Describe(assign.Selector)}");
        var alts = assign.Alternatives;
        Assert.True(alts.Count == 3, $"expected 3 alternatives, got {alts.Count}");
        Assert.True(alts[1].Choices.Count == 2 && alts[1].Choices.All(c => c is IrChoiceValue),
            $"second alternative: expected two values, got [{string.Join(", ", alts[1].Choices)}]");
        Assert.True(alts[2].IsDefault && alts[2].Choices.Single() is IrChoiceOthers, $"third alternative: [{string.Join(", ", alts[2].Choices)}]");
    }

    [Fact]
    public void An_aggregate_target_lists_its_elements()
    {
        var assign = Lowered.Value.Processes.SelectMany(p => p.Body).OfType<IrAssign>()
            .Single(x => x.Target is IrAggregateTarget);
        var target = (IrAggregateTarget)assign.Target;
        Assert.True(target.Elements.Select(e => e.Name).SequenceEqual(["hi", "lo"]),
            $"(hi, lo) <= sel: elements [{string.Join(", ", target.Elements.Select(e => e.Name))}]");
    }

    [Fact]
    public void Case_alternatives_carry_values_objects_ranges_and_others()
    {
        var cases = All("seq").OfType<IrCase>().ToList();
        Assert.True(cases.Count == 2, $"expected 2 case statements, got {cases.Count}");
        var first = cases[0].Alternatives;
        Assert.True(first[0].Choices.Single() is IrChoiceValue && first[2].IsOthers,
            $"case sel: [{string.Join(" | ", first.Select(a => string.Join(",", a.Choices)))}]");
        Assert.True(first[1].Choices.Single() is IrChoiceValue { Text: "01" },
            $"when ONE: a constant reads as its value, got {first[1].Choices.Single()}");
        Assert.True(cases[1].Alternatives[0].Choices.Single() is IrChoiceRange { Low: 0, High: 3 },
            $"when 0 to 3: got {cases[1].Alternatives[0].Choices.Single()}");
        Assert.True(cases[1].Selector is IrRef { Name: "n" }, $"case n selector: {cases[1].Selector}");
        var partial = first[1].Body.OfType<IrAssign>().Single();
        Assert.True(partial.Target is IrObjectTarget { IsPartial: true, Path: IrIndex }, $"w(0) <= a target: {partial.Target}");
    }

    [Fact]
    public void Loops_have_their_parameter_and_bounds()
    {
        var loops = All("seq").OfType<IrLoop>().ToList();
        Assert.True(loops.Count == 2, $"expected 2 loops, got {loops.Count}");
        Assert.True(loops[0].Parameter is { Kind: IrObjectKind.LoopParameter, Name: "i" } && loops[0].StaticRange == new IrRange(0, 3, false) && loops[0].Ascending,
            $"for i in 0 to 3: parameter {loops[0].Parameter}, range {loops[0].StaticRange}");
        Assert.True(loops[1].StaticRange is null && loops[1].Last is IrRef { Name: "n" },
            $"for j in 0 to n: range {loops[1].StaticRange}, last {Describe(loops[1].Last)}");
        var next = loops[1].Body.OfType<IrLoopControl>().Single();
        Assert.True(!next.IsExit && next.Text == "next when j = 2", $"next: {next.Text}");
        var sum = loops[0].Body.OfType<IrAssign>().Single();
        Assert.True(sum.IsVariable && sum.Alternatives[0].Value is IrBinary { Right: IrRef { Signal.Kind: IrObjectKind.LoopParameter } },
            $"v := v + i must read the loop parameter: {sum.Alternatives[0].Value}");
    }

    [Fact]
    public void A_procedure_call_has_its_arguments_and_callee()
    {
        var call = All("seq").OfType<IrCall>().Single();
        Assert.True(call.Name == "pulse" && call.Arguments.Count == 3, $"call: {call.Text}");
        var (s, k, acc) = (call.Arguments[0], call.Arguments[1], call.Arguments[2]);
        Assert.True(s is { Class: IrParameterClass.Signal, Mode: IrPortMode.Out, Actual.Kind: IrActualKind.Object } && s.Actual.Signal?.Name == "y",
            $"s: {s}");
        Assert.True(k is { Class: IrParameterClass.Constant, Actual.Kind: IrActualKind.Expression } && k.Actual.Value is IrConst, $"k: {k}");
        Assert.True(acc is { Class: IrParameterClass.Variable, Mode: IrPortMode.InOut, Actual.Kind: IrActualKind.Object } && acc.Actual.Signal?.Kind == IrObjectKind.Variable,
            $"acc: {acc}");
        var callee = call.Callee ?? throw new Xunit.Sdk.XunitException("pulse has a body: its callee must be described");
        Assert.True(!callee.IsFunction && callee.Parameters.Count == 3 && callee.Body.Count == 2, $"callee: {callee}, {callee.Body.Count} statements");
    }

    [Fact]
    public void Actions_have_their_kind_and_text()
    {
        var actions = All("seq").OfType<IrAction>().ToList();
        Assert.True(actions.Select(a => a.Kind).SequenceEqual([IrActionKind.Null, IrActionKind.Assert, IrActionKind.Report, IrActionKind.Null]),
            $"actions: [{string.Join(", ", actions.Select(a => a.Kind))}]");
        Assert.True(actions[1].Condition is IrBinary { Op: IrOp.Gt }, $"assert condition: {Describe(actions[1].Condition)}");
        var stop = All("waits").OfType<IrAction>().Single();
        Assert.True(stop.Kind == IrActionKind.Stop, $"std.env.stop: {stop.Kind} ({stop.Text})");
    }

    [Fact]
    public void Waits_have_their_clauses()
    {
        var waits = All("waits").OfType<IrWait>().ToList();
        Assert.True(waits.Count == 5, $"expected 5 waits, got {waits.Count}");
        Assert.True(waits[0].On.Select(s => s.Name).SequenceEqual(["a", "b"]) && waits[0].Until is null && !waits[0].HasTimeout,
            $"wait on a, b: on [{string.Join(",", waits[0].On.Select(s => s.Name))}], until {Describe(waits[0].Until)}");
        Assert.True(waits[1].Until is IrBinary { Op: IrOp.Eq } && waits[1].On.Single().Name == "a", $"wait until a = '1': {waits[1].Text}");
        Assert.True(waits[2].TimeoutFs == 5_000_000 && waits[2].Until is null, $"wait for 5 ns: timeout {waits[2].TimeoutFs}");
        Assert.True(waits[3].Until is not null && waits[3].TimeoutFs == 10_000_000, $"wait until … for 10 ns: {waits[3].Text}");
        Assert.True(waits[4].Forever, $"wait;: forever {waits[4].Forever}");
    }

    [Fact]
    public void If_branches_and_lines()
    {
        var ifs = Process("seq").Body.OfType<IrIf>().Single();
        Assert.True(ifs.Branches.Count == 3 && ifs.Branches[2].IsElse, $"branches: {ifs.Branches.Count}");
        Assert.True(ifs.Text == "if rising_edge(clk)" || ifs.Text.StartsWith("if rising_edge", StringComparison.Ordinal), $"text: {ifs.Text}");
        Assert.True(ifs.SourceLine == 27, $"if line: expected 27, got {ifs.SourceLine}");
        Assert.True(IrWalk.Expressions(ifs).Count() == 2, $"if expressions: expected the two conditions, got {IrWalk.Expressions(ifs).Count()}");
    }

    [Fact]
    public void The_walk_is_in_source_order_and_finds_every_write()
    {
        var kinds = All("seq").Select(s => s.GetType().Name).ToList();
        string order = string.Join(",", kinds);
        Assert.True(order.StartsWith("IrIf,IrCase,IrAssign,IrAssign,IrAction,IrCase,IrAssign,IrAssign,IrLoop,IrAssign,IrLoop,IrLoopControl,IrCall", StringComparison.Ordinal),
            $"pre-order: {order}");
        var writes = IrWalk.Writes(Process("seq").Body).Select(w => w.Target is IrObjectTarget t ? t.Name : "?").ToList();
        Assert.True(writes.SequenceEqual(["w", "w", "v", "v", "v", "cnt"]), $"writes: [{string.Join(",", writes)}]");
    }

    [Fact]
    public void A_visitor_dispatches_by_statement_type()
    {
        var counter = new Counter();
        foreach (var s in All("waits")) s.Accept(counter);
        Assert.True(counter.Seen == "wait,wait,wait,wait,action,wait", $"waits visited as {counter.Seen}");
    }

    private sealed class Counter : IIrStatementVisitor<int>
    {
        private readonly List<string> _seen = [];
        public string Seen => string.Join(",", _seen);
        private int Add(string s) { _seen.Add(s); return 0; }
        public int Visit(IrAssign statement) => Add("assign");
        public int Visit(IrIf statement) => Add("if");
        public int Visit(IrCase statement) => Add("case");
        public int Visit(IrLoop statement) => Add("loop");
        public int Visit(IrLoopControl statement) => Add("control");
        public int Visit(IrWait statement) => Add("wait");
        public int Visit(IrCall statement) => Add("call");
        public int Visit(IrAction statement) => Add("action");
        public int Visit(IrReturn statement) => Add("return");
    }
}
