using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Xunit;
using Interpreter.Ir.Statements;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// The descriptive expression tree (v3.2.4 D2): each compiled expression reads back as the
/// expression the user wrote — operators with their arity and associativity, signs, edges,
/// selectors, calls with their callee — with operands resolved to the design's objects.
/// </summary>
public class IrExprTreeTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity tree is
          port (clk : in std_logic;
                a, b, c : in std_logic;
                v : in std_logic_vector(7 downto 0);
                n : in integer range 0 to 15;
                y : out std_logic;
                w : out std_logic_vector(7 downto 0));
        end entity;
        architecture rtl of tree is
          type mem_t is array (0 to 3) of std_logic_vector(7 downto 0);
          type pair_t is record lo : std_logic; hi : std_logic_vector(1 downto 0); end record;
          signal mem : mem_t;
          signal p : pair_t;
          signal i1, i2, i3, i4, i5, i6, i7 : integer;
          signal e1, e2, e3 : boolean;
          signal t1 : time;
          function twice(x : integer) return integer is
          begin
            return x + x;
          end function;
        begin
          s1 : i1 <= -n;
          s2 : i2 <= +n;
          s3 : i3 <= 0 - n;
          s4 : i4 <= n - 1 - 2;
          s5 : y <= not a and b;
          s6 : y <= and v;
          s7 : i5 <= abs n;
          s8 : e1 <= rising_edge(clk);
          s9 : e2 <= clk'event and clk = '1';
          s10 : w <= v(7 downto 4) & v(3 downto 0);
          s11 : y <= v(3);
          s12 : w <= mem(n);
          s13 : y <= p.lo;
          s14 : i6 <= twice(n + 1);
          s15 : w <= (others => '0');
          s16 : t1 <= now;
          s17 : i7 <= n * 2 + 1;
          s18 : e3 <= a = b;
        end architecture;
        """;

    private static IrDesign Lower(string vhdl)
    {
        var unit = EngineFixture.AnalyzeSource(vhdl);
        unit.ThrowIfFailed();
        return unit.IrOf(unit.Entities.Single(e => e.Architecture != null));
    }

    private static readonly Lazy<IrDesign> Ir = new(() => Lower(Design));

    /// <summary>The value of the concurrent assignment whose target is the n-th one written to <paramref name="target"/> in source order.</summary>
    private static IrNode Value(int statement)
    {
        var assigns = Ir.Value.Processes.SelectMany(p => p.Body).OfType<IrAssign>().ToList();
        Assert.True(assigns.Count >= statement, $"expected at least {statement} concurrent assignments, found {assigns.Count}");
        return assigns[statement - 1].Alternatives.Single().Value;
    }

    private static T As<T>(IrNode node, string context) where T : IrNode =>
        node as T ?? throw new Xunit.Sdk.XunitException($"{context}: expected {typeof(T).Name}, got {node.GetType().Name} ({node})");

    [Fact]
    public void A_prefix_minus_is_a_negation_and_a_prefix_plus_an_identity()
    {
        var neg = As<IrUnary>(Value(1), "-n");
        Assert.True(neg.Op == IrOp.Negate, $"-n: expected Negate, got {neg.Op}");
        Assert.True(As<IrRef>(neg.Operand, "-n operand").Name == "n", $"-n operand: {neg.Operand}");
        var plus = As<IrUnary>(Value(2), "+n");
        Assert.True(plus.Op == IrOp.Identity, $"+n: expected Identity, got {plus.Op}");
    }

    [Fact]
    public void A_written_zero_minus_stays_binary()
    {
        var sub = As<IrBinary>(Value(3), "0 - n");
        Assert.True(sub.Op == IrOp.Sub, $"0 - n: expected Sub, got {sub.Op}");
        Assert.True(As<IrConst>(sub.Left, "0 - n left").Value?.ToString() == "0", $"0 - n left: {sub.Left}");
    }

    [Fact]
    public void Subtraction_is_left_associative()
    {
        var outer = As<IrBinary>(Value(4), "n - 1 - 2");
        var inner = As<IrBinary>(outer.Left, "n - 1 - 2 left");
        Assert.True(inner.Op == IrOp.Sub && As<IrConst>(outer.Right, "right").Value?.ToString() == "2",
            $"n - 1 - 2 must read (n - 1) - 2; got {outer}");
    }

    [Fact]
    public void Not_binds_tighter_than_and()
    {
        var and = As<IrBinary>(Value(5), "not a and b");
        Assert.True(and.Op == IrOp.And, $"not a and b: expected And at the root, got {and.Op}");
        Assert.True(As<IrUnary>(and.Left, "left").Op == IrOp.Not, $"not a and b: left must be not a, got {and.Left}");
    }

    [Fact]
    public void A_prefix_logical_operator_is_a_reduction_of_one_bit()
    {
        var red = As<IrUnary>(Value(6), "and v");
        Assert.True(red.Op == IrOp.And && red.Width == 1 && red.Type == IrTypeKind.Logic,
            $"and v: expected a one-bit And reduction, got {red}");
        Assert.True(As<IrUnary>(Value(7), "abs n").Op == IrOp.Abs, "abs n must be an Abs unary");
    }

    [Fact]
    public void Edges_read_as_edges_and_the_event_idiom_as_written()
    {
        var edge = As<IrEdge>(Value(8), "rising_edge(clk)");
        Assert.True(edge.Rising && As<IrRef>(edge.Clock, "clock").Signal?.Name == "clk", $"rising_edge(clk): {edge}");
        var idiom = As<IrBinary>(Value(9), "clk'event and clk = '1'");
        Assert.True(idiom.Op == IrOp.And, $"idiom root: {idiom.Op}");
        var attr = As<IrAttribute>(idiom.Left, "clk'event");
        Assert.True(attr.Kind == IrAttributeKind.Event, $"clk'event: {attr.Kind}");
        Assert.True(As<IrBinary>(idiom.Right, "clk = '1'").Op == IrOp.Eq, $"clk = '1': {idiom.Right}");
    }

    [Fact]
    public void A_concatenation_adds_the_widths_of_its_slices()
    {
        var cat = As<IrBinary>(Value(10), "v(7 downto 4) & v(3 downto 0)");
        Assert.True(cat.Op == IrOp.Concat && cat.Width == 8, $"concat: expected 8 bits, got {cat}");
        var left = As<IrSlice>(cat.Left, "v(7 downto 4)");
        Assert.True(left.Downto && left.Width == 4, $"v(7 downto 4): {left}");
    }

    [Fact]
    public void Elements_and_fields_read_with_their_object()
    {
        var bit = As<IrIndex>(Value(11), "v(3)");
        Assert.True(As<IrRef>(bit.Source, "v").Signal?.Name == "v" && As<IrConst>(bit.Index, "3").Value?.ToString() == "3", $"v(3): {bit}");
        var word = As<IrIndex>(Value(12), "mem(n)");
        Assert.True(word.Width == 8 && As<IrRef>(word.Index, "n").Signal?.Name == "n", $"mem(n): expected an 8-bit element indexed by n, got {word}");
        var field = As<IrField>(Value(13), "p.lo");
        Assert.True(field.Field == "lo" && As<IrRef>(field.Source, "p").Signal?.Name == "p", $"p.lo: {field}");
    }

    [Fact]
    public void A_user_function_call_has_its_callee_and_its_actual()
    {
        var call = As<IrFunctionCall>(Value(14), "twice(n + 1)");
        Assert.True(!call.IsStandard && call.Name == "twice", $"twice(n + 1): {call}");
        Assert.True(call.Callee is { IsFunction: true } callee && callee.Parameters.Single().Signal.Kind == IrObjectKind.Parameter,
            $"twice: expected a function callee with one Parameter formal, got {call.Callee}");
        Assert.True(As<IrBinary>(call.Arguments.Single()!, "n + 1").Op == IrOp.Add, $"twice actual: {call.Arguments.Single()}");
        var ret = Assert.IsType<IrReturn>(call.Callee!.Body.Single());
        Assert.True(As<IrBinary>(ret.Value!.Root, "x + x").Left is IrRef { Signal.Kind: IrObjectKind.Parameter },
            $"x + x in the body must read the formal, got {ret.Value!.Root}");
    }

    [Fact]
    public void Aggregates_now_comparisons_and_precedence()
    {
        var agg = As<IrAggregate>(Value(15), "(others => '0')");
        Assert.True(agg.Elements.Single().Choices?.Single() is IrChoiceOthers, $"(others => '0'): {agg}");
        Assert.IsType<IrNow>(Value(16));
        var sum = As<IrBinary>(Value(17), "n * 2 + 1");
        Assert.True(sum.Op == IrOp.Add && As<IrBinary>(sum.Left, "n * 2").Op == IrOp.Mul, $"n * 2 + 1: {sum}");
        var eq = As<IrBinary>(Value(18), "a = b");
        Assert.True(eq.Op == IrOp.Eq && eq.Type == IrTypeKind.Boolean && eq.Width == 1, $"a = b: {eq}");
    }

    [Fact]
    public void A_visitor_dispatches_by_node_type()
    {
        var counter = new KindCounter();
        foreach (var node in IrWalk.Nodes(Value(9))) node.Accept(counter);
        Assert.True(counter.Seen == "Binary,Attribute,Ref,Binary,Ref,Const", $"clk'event and clk = '1' visited as {counter.Seen}");
    }

    [Fact]
    public async Task Simulating_never_builds_a_tree()
    {
        var ir = Lower(Design);
        var engine = new Interpreter.Engine.DeltaCycleEngine();
        engine.Initialize(ir);
        await engine.RunTimeStepAsync();
        var expressions = ir.Processes.SelectMany(p => IrWalk.Descendants(p.Body)).OfType<IrAssign>()
            .Select(Interpreter.Vhdl.Lowering.VhdlAssignments.Of).OfType<Interpreter.Vhdl.Semantics.Operation>().Select(o => o.Expr).ToList();
        int built = expressions.Count(e => e.HasRoot);
        Assert.True(expressions.Count > 10 && built == 0,
            $"{built} of {expressions.Count} expression trees were built by a simulation step (none may be)");
    }

    private sealed class KindCounter : IIrNodeVisitor<int>
    {
        private readonly List<string> _seen = [];
        public string Seen => string.Join(",", _seen);
        private int Add(string kind) { _seen.Add(kind); return 0; }
        public int Visit(IrConst node) => Add("Const");
        public int Visit(IrRef node) => Add("Ref");
        public int Visit(IrIndex node) => Add("Index");
        public int Visit(IrSlice node) => Add("Slice");
        public int Visit(IrField node) => Add("Field");
        public int Visit(IrUnary node) => Add("Unary");
        public int Visit(IrBinary node) => Add("Binary");
        public int Visit(IrFunctionCall node) => Add("Call");
        public int Visit(IrEdge node) => Add("Edge");
        public int Visit(IrAttribute node) => Add("Attribute");
        public int Visit(IrAggregate node) => Add("Aggregate");
        public int Visit(IrNow node) => Add("Now");
        public int Visit(IrOpaque node) => Add("Opaque");
    }
}
