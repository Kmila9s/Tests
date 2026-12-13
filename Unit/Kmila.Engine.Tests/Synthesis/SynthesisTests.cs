using Interpreter.Synthesis;
using Interpreter.Synthesis.Layout;
using Xunit;

namespace Kmila.Engine.Tests.Synthesis;

/// <summary>
/// Synthesis of designs written in VHDL (v3.2.4 G: synthesis reads the IR), with the intent of
/// the former hand-built cases (concurrent and conditional assignments, registers, resets,
/// multiplexer cascades, components, IEEE functions), and the layout of netlists (block graph,
/// routing). Each failure names the case, what was expected and the netlist (rule 25).
/// </summary>
public class SynthesisTests
{
    private static Netlist NetlistOf(string vhdl, string? top = null)
    {
        var unit = EngineFixture.AnalyzeSource(vhdl);
        unit.ThrowIfFailed();
        var entity = top is null ? unit.Entities.Last(e => e.Architecture != null) : unit.Entities.Single(e => e.Name == top);
        return Synthesizer.Synthesize(unit.IrOf(entity));
    }

    private const string Lib = EngineFixture.IeeeLibraries;

    private static Netlist Ports(string ports, string body, string decls = "") => NetlistOf(EngineFixture.EntityT(ports, body, decls));

    private static int Count(Netlist n, CellKind kind) => n.Cells.Count(c => c.Kind == kind);

    private static void Has(Netlist n, CellKind kind, int atLeast, string what) =>
        Assert.True(Count(n, kind) >= atLeast, $"{what}: expected at least {atLeast} {kind}, got {Count(n, kind)}.\n{SynthFixture.Describe(n)}");

    private static void None(Netlist n, CellKind kind, string what) =>
        Assert.True(Count(n, kind) == 0, $"{what}: expected no {kind}, got {Count(n, kind)}.\n{SynthFixture.Describe(n)}");

    [Fact]
    public void A_concurrent_and_is_an_and_gate()
    {
        var n = Ports("a, b : in std_logic; y : out std_logic", "y <= a and b;");
        Has(n, CellKind.AND, 1, "y <= a and b");
    }

    // L2 (v3.2.7): an integer object keeps its range's width and an integer literal is its value in bits.
    private static Netlist Counter(string statements) =>
        Ports("a : in std_logic_vector(7 downto 0); a2 : in integer range 0 to 3; y : out integer range -16 to 40",
            $"process (a, a2) variable v : integer range -16 to 40; begin {statements} y <= v; end process;");

    private static IEnumerable<string> ConstantsAdded(Netlist n) =>
        n.Cells.Where(c => c.Kind == CellKind.ADD).SelectMany(c => c.Inputs)
            .Select(p => n.Nets.Single(x => x.Id == p.NetId)).Where(x => x.ConstValue is not null).Select(x => x.ConstValue!);

    [Fact]
    public void An_integer_variable_assigned_a_literal_counts_on_its_whole_range()
    {
        var n = Counter("v := 0; for i in 0 to 7 loop if a(i) = '1' then v := v + 1; end if; end loop;");
        var widths = n.Cells.Where(c => c.Kind == CellKind.ADD).Select(c => n.Nets.Single(x => x.Id == c.Outputs[0].NetId).Width).ToList();
        Assert.True(widths.Count == 8 && widths.All(w => w == 7),
            $"v (integer range -16 to 40: 7 bits) counts on 7 bits after v := 0; the sums are {string.Join(", ", widths)} bits wide.\n{SynthFixture.Describe(n)}");
    }

    [Theory]
    [InlineData("v := 10;", "0001010")]
    [InlineData("v := -3;", "1111101")]
    public void An_integer_literal_is_its_value_in_bits_at_the_width_of_the_object(string assign, string bits)
    {
        var n = Counter(assign + " v := v + a2;");
        var added = ConstantsAdded(n).ToList();
        Assert.True(added.Contains(bits),
            $"after {assign} the sum v + a2 must add the bits {bits} (the value at v's 7 bits, with its sign); it adds {string.Join(", ", added)}.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_bound_of_an_integer_type_is_a_constant_not_a_black_box()
    {
        // L2 (v3.2.7): `integer'high - 256` is known when the design is read; the process was a black box.
        var n = Ports("clk : in std_logic; step : in integer range 0 to 255; y : out integer",
            "process (clk) begin if rising_edge(clk) then if c > integer'high - 256 then c <= 0; else c <= c + step; end if; end if; end process;\ny <= c;",
            "signal c : integer := 0;");
        None(n, CellKind.BLACKBOX_PROCESS, "a process that compares with integer'high - 256");
        Has(n, CellKind.DFF, 1, "the register of c");
    }

    [Theory]
    [InlineData("variable r : bit_vector(a'range);", "a'range")]
    [InlineData("variable r : bit_vector(a'length - 1 downto 0);", "a'length - 1 downto 0")]
    public void A_local_ranged_at_each_call_takes_the_width_of_the_call(string declaration, string range)
    {
        // L3 (v3.2.7): r was synthesized at the width its declaration had when it was read (8): r(8) was lost.
        var n = Ports("x : in bit_vector(8 downto 0); y : out bit_vector(8 downto 0)", "y <= copy(x);",
            $"function copy(a : bit_vector) return bit_vector is {declaration} begin for i in a'range loop r(i) := a(i); end loop; return r; end function;");
        var narrow = n.Cells.Where(c => c.Kind == CellKind.BUF && c.Attrs?.GetValueOrDefault("Op") == "insert")
            .Select(c => n.Nets.Single(x => x.Id == c.Outputs[0].NetId)).Where(x => x.Width != 9).ToList();
        Assert.True(narrow.Count == 0,
            $"r ({range}) of a 9-bit actual: every insert into r must be 9 bits wide; {string.Join(", ", narrow.Select(x => $"{x.Name} is {x.Width}"))}.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_local_initialized_from_a_formal_starts_with_its_value()
    {
        // L3 (v3.2.7): `variable t : integer := v;` was a placeholder object in the netlist, not v.
        var n = Ports("x : in integer range 0 to 15; y : out std_logic", "y <= odd(x);",
            "function odd(v : integer) return std_logic is variable t : integer := v; begin if t mod 2 = 1 then return '1'; end if; return '0'; end function;");
        var bogus = n.Nets.Where(x => x.ConstValue is { } k && !k.All(ch => ch is '0' or '1')).Select(x => $"{x.Name}={x.ConstValue}").ToList();
        Assert.True(bogus.Count == 0, $"odd(x) with t := v: no constant that is not bits may stand for t; found {string.Join(", ", bogus)}.\n{SynthFixture.Describe(n)}");
        None(n, CellKind.BLACKBOX_PROCESS, "y <= odd(x)");
    }

    [Fact]
    public void A_table_of_integers_with_negative_entries_is_a_constant()
    {
        // L3 (v3.2.7): `(16384, 15137, -6270)` (63_FFTProcessor's twiddle table) was an opaque net once the function's
        // constant reached synthesis: -6270 is a negation, not a literal; it folds to its bits.
        var n = Ports("k : in integer range 0 to 3; y : out integer range -32768 to 32767", "y <= cosine(k);",
            "function cosine(i : integer) return integer is type t is array (0 to 3) of integer; constant c : t := (16384, 15137, -6270, 0); begin return c(i); end function;");
        var opaque = n.Diagnostics.Where(d => d.Kind == "Aggregate").Select(d => d.Message).ToList();
        Assert.True(opaque.Count == 0, $"cosine(k) with a constant table of integers: no aggregate drawn opaque; found {string.Join(" | ", opaque)}.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void An_and_or_expression_keeps_its_precedence()
    {
        var n = Ports("a, b, c : in std_logic; y : out std_logic", "y <= (a and b) or c;");
        var or = n.Cells.Single(c => c.Kind == CellKind.OR);
        var and = n.Cells.Single(c => c.Kind == CellKind.AND);
        Assert.True(or.Inputs.Any(p => p.NetId == and.Outputs[0].NetId), $"(a and b) or c: the AND must feed the OR.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void Not_is_a_not_gate()
    {
        var n = Ports("a : in std_logic; y : out std_logic", "y <= not a;");
        Has(n, CellKind.NOT, 1, "y <= not a");
    }

    [Fact]
    public void A_conditional_assignment_is_a_multiplexer()
    {
        var n = Ports("a, b : in std_logic; s : in std_logic_vector(1 downto 0); y : out std_logic", "y <= a when s = \"01\" else b;");
        Has(n, CellKind.MUX, 1, "y <= a when s = \"01\" else b");
        Has(n, CellKind.EQ, 1, "the condition s = \"01\"");
    }

    [Fact]
    public void A_selected_assignment_is_a_multiplexer_cascade_on_the_selector()
    {
        var n = Ports("s : in std_logic_vector(1 downto 0); a, b, c : in std_logic; y : out std_logic",
            "with s select y <= a when \"00\", b when \"01\", c when others;");
        Has(n, CellKind.MUX, 2, "two choices before others");
        Assert.True(n.Cells.Where(c => c.Kind == CellKind.EQ).All(c => c.Inputs.All(p => n.Nets.Single(x => x.Id == p.NetId).Width == 2)),
            $"each comparison is 2 bits wide (S6).\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_clocked_process_is_a_register()
    {
        var n = Ports("clk, d : in std_logic; q : out std_logic", "process (clk) begin if rising_edge(clk) then q <= d; end if; end process;");
        Has(n, CellKind.DFF, 1, "q <= d on rising_edge(clk)");
        None(n, CellKind.BLACKBOX_PROCESS, "a clocked process");
    }

    [Fact]
    public void Statements_after_the_clocked_if_read_the_registers()
    {
        // bench 052 (piso): Qt is the 4-bit register, Q <= Qt(3) after the if is a wire (ghdl synth: 4).
        var n = Ports("clk, din : in std_logic; q : out std_logic",
            "process (clk) begin if rising_edge(clk) then qt <= qt(2 downto 0) & din; end if; q <= qt(3); end process;",
            "signal qt : std_logic_vector(3 downto 0) := \"0000\";");
        Assert.True(SynthFixture.DffBits(n) == 4, $"register bits of qt (q is read after the if: a wire): expected 4, got {SynthFixture.DffBits(n)}.\n{SynthFixture.Describe(n)}");
        None(n, CellKind.BLACKBOX_PROCESS, "a clocked if followed by an assignment");
    }

    [Fact]
    public void A_variable_read_after_the_clocked_if_is_a_register()
    {
        // bench 004 (DFF): tmp1 := D under the edge, Q <= tmp1 after it: tmp1 keeps its value between edges (ghdl synth: 1).
        var n = Ports("clk, d : in std_logic; q : out std_logic",
            "process (clk) variable tmp1 : std_logic := '0'; begin if rising_edge(clk) then tmp1 := d; end if; q <= tmp1; end process;");
        Assert.True(SynthFixture.DffBits(n) == 1, $"register bits of tmp1: expected 1, got {SynthFixture.DffBits(n)}.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_signal_written_inside_and_outside_the_edge_is_a_black_box_with_the_reason()
    {
        var n = Ports("clk, d : in std_logic; q : out std_logic",
            "process (clk) begin q <= '0'; if rising_edge(clk) then q <= d; end if; end process;");
        Has(n, CellKind.BLACKBOX_PROCESS, 1, "q written before and inside the clocked if");
        Assert.True(n.Diagnostics.Any(d => d.Message.Contains("written inside and outside the clock edge")),
            $"the black box says why (q written inside and outside the clock edge).\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void An_instance_whose_map_names_an_undeclared_port_is_drawn_as_mapped_with_the_reason()
    {
        // Another entity with the instance's unit name (as in a folder of unrelated tests): synthesis goes on.
        var unit = EngineFixture.AnalyzeSource(Lib +
            "entity leaf is port (a : in std_logic; y : out std_logic); end entity;\n" +
            "architecture rtl of leaf is\nbegin\ny <= a;\nend architecture;\n" +
            "entity other is port (clock : in std_logic; q : out std_logic); end entity;\n" +
            "architecture rtl of other is\nbegin\nq <= clock;\nend architecture;\n" +
            "entity top is port (x : in std_logic; z : out std_logic); end entity;\n" +
            "architecture rtl of top is\nbegin\nu : entity work.leaf port map (a => x, y => z);\nend architecture;\n");
        unit.ThrowIfFailed();
        var top = unit.IrOf(unit.Entities.Single(e => e.Name == "top"));
        var other = unit.IrOf(unit.Entities.Single(e => e.Name == "other"));
        var n = Synthesizer.Synthesize(top, _ => other);
        Has(n, CellKind.BLACKBOX_COMPONENT, 1, "the instance u (its map names a, y; the unit resolved declares clock, q)");
        Assert.True(n.Diagnostics.Any(d => d.Kind == "ComponentPortMismatch" && d.Message.Contains("\"a\"")),
            $"the diagnostic names the port the unit does not declare (a).\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_combinational_process_is_logic_not_a_black_box()
    {
        var n = Ports("a : in std_logic; y : out std_logic", "process (a) begin y <= not a; null; end process;");
        Has(n, CellKind.NOT, 1, "y <= not a in a process");
        None(n, CellKind.BLACKBOX_PROCESS, "a combinational process");
    }

    [Fact]
    public void A_synchronous_reset_is_a_multiplexer_before_the_register()
    {
        var n = Ports("clk, rst, d : in std_logic; q : out std_logic",
            "process (clk) begin if rising_edge(clk) then if rst = '1' then q <= '0'; else q <= d; end if; end if; end process;");
        Has(n, CellKind.DFF, 1, "the register");
        Has(n, CellKind.MUX, 1, "the reset multiplexer");
    }

    [Fact]
    public void An_elsif_chain_is_a_multiplexer_cascade()
    {
        var n = Ports("clk, a, b, c, d : in std_logic; q : out std_logic",
            "process (clk) begin if rising_edge(clk) then if a = '1' then q <= b; elsif c = '1' then q <= d; else q <= '0'; end if; end if; end process;");
        Has(n, CellKind.MUX, 2, "if/elsif/else");
        Has(n, CellKind.DFF, 1, "the register");
    }

    [Fact]
    public void A_combinational_if_is_a_multiplexer_without_a_register()
    {
        var n = Ports("s, a, b : in std_logic; y : out std_logic",
            "process (s, a, b) begin if s = '1' then y <= a; else y <= b; end if; end process;");
        Has(n, CellKind.MUX, 1, "the if");
        None(n, CellKind.DFF, "a combinational if");
    }

    [Fact]
    public void A_case_is_a_multiplexer_cascade()
    {
        var n = Ports("s : in std_logic_vector(1 downto 0); a, b, c : in std_logic; y : out std_logic",
            "process (s, a, b, c) begin case s is when \"00\" => y <= a; when \"01\" => y <= b; when others => y <= c; end case; end process;");
        Has(n, CellKind.MUX, 2, "the case");
        None(n, CellKind.BLACKBOX_PROCESS, "a case");
    }

    [Fact]
    public void An_asynchronous_reset_before_the_edge_is_a_register()
    {
        var n = Ports("clk, rst, d : in std_logic; q : out std_logic",
            "process (clk, rst) begin if rst = '1' then q <= '0'; elsif rising_edge(clk) then q <= d; end if; end process;");
        Has(n, CellKind.DFF, 1, "the register with an asynchronous reset");
        None(n, CellKind.BLACKBOX_PROCESS, "an asynchronous reset");
    }

    [Fact]
    public void A_component_instance_is_a_black_box_component_with_its_pins()
    {
        var n = NetlistOf($$"""
            {{Lib}}
            entity inv is port (a : in std_logic; y : out std_logic); end entity;
            architecture rtl of inv is begin y <= not a; end architecture;
            {{Lib}}
            entity top is port (x : in std_logic; z : out std_logic); end entity;
            architecture rtl of top is
              component inv port (a : in std_logic; y : out std_logic); end component;
            begin
              u1 : inv port map (a => x, y => z);
            end architecture;
            """, "top");
        var cell = n.Cells.SingleOrDefault(c => c.Kind == CellKind.BLACKBOX_COMPONENT)
            ?? throw new Xunit.Sdk.XunitException($"no component cell.\n{SynthFixture.Describe(n)}");
        Assert.True(cell.Attrs?["Instance"] == "u1" && cell.Attrs?["Op"] == "inv" && cell.Inputs.Single().Name == "a" && cell.Outputs.Single().Name == "y",
            $"u1 : inv: attributes [{string.Join(", ", cell.Attrs ?? new Dictionary<string, string>())}], in [{string.Join(",", cell.Inputs.Select(p => p.Name))}], out [{string.Join(",", cell.Outputs.Select(p => p.Name))}]");
    }

    [Theory]
    [InlineData("y8 <= std_logic_vector(to_unsigned(to_integer(unsigned(a)), 8));", CellKind.TO_INTEGER, "to_integer")]
    [InlineData("y16 <= std_logic_vector(resize(unsigned(a), 16));", CellKind.RESIZE, "resize")]
    [InlineData("y8 <= std_logic_vector(shift_left(unsigned(a), 1));", CellKind.SHL, "shift_left")]
    [InlineData("y8 <= std_logic_vector(rotate_right(unsigned(a), 1));", CellKind.ROR, "rotate_right")]
    [InlineData("e <= '1' when rising_edge(clk) else '0';", CellKind.EDGE_DETECT, "rising_edge as data")]
    public void IEEE_functions_lower_to_their_cells(string statement, CellKind kind, string what)
    {
        var n = Ports("clk : in std_logic; a : in std_logic_vector(7 downto 0); y8 : out std_logic_vector(7 downto 0); y16 : out std_logic_vector(15 downto 0); e : out std_logic", statement);
        Has(n, kind, 1, what);
    }

    [Fact]
    public void A_nested_cast_feeds_the_outer_call()
    {
        var n = Ports("a : in std_logic_vector(7 downto 0); i : out integer range 0 to 255", "i <= to_integer(unsigned(a));");
        var cast = n.Cells.FirstOrDefault(c => c.Kind == CellKind.BUF && c.Attrs is { } at && at.TryGetValue("Cast", out var v) && v == "unsigned");
        var toInt = n.Cells.FirstOrDefault(c => c.Kind == CellKind.TO_INTEGER);
        Assert.True(cast is not null && toInt is not null && toInt.Inputs[0].NetId == cast.Outputs[0].NetId,
            $"to_integer(unsigned(a)): the cast's output must be to_integer's input.\n{SynthFixture.Describe(n)}");
    }

    [Fact]
    public void A_block_graph_coarsens_and_lays_out_every_block()
    {
        var net = Ports("a, b : in std_logic_vector(3 downto 0); sum : out std_logic_vector(4 downto 0)",
            "sum <= std_logic_vector(resize(unsigned(a), 5) + resize(unsigned(b), 5));");
        var blocks = BlockGraphBuilder.Build(net);
        var netIds = blocks.Nets.Select(x => x.Id).ToHashSet();
        bool labelled = blocks.Cells.All(c => c.Attrs != null && c.Attrs.ContainsKey(BlockGraphBuilder.BlockAttr)
            && c.Attrs.TryGetValue(BlockGraphBuilder.LabelAttr, out var l) && !string.IsNullOrEmpty(l));
        bool resolve = blocks.Cells.All(c => c.Inputs.All(p => netIds.Contains(p.NetId)) && c.Outputs.All(p => netIds.Contains(p.NetId)));
        var layout = LayeredLayout.Layout(blocks, groupAware: false, sizeOf: BlockGraphBuilder.BlockSize);
        bool placed = blocks.Cells.All(c => layout.CellBounds.ContainsKey(c.Id));
        Assert.True(blocks.Cells.Count >= 1 && blocks.Cells.Count <= net.Cells.Count && labelled && resolve && placed && layout.CanvasWidth > 0 && layout.CanvasHeight > 0,
            $"block graph: {blocks.Cells.Count} blocks of {net.Cells.Count} cells, labelled={labelled}, pins resolve={resolve}, all placed={placed}, canvas {layout.CanvasWidth}x{layout.CanvasHeight}");
    }

    [Fact]
    public void The_layout_is_deterministic()
    {
        var n = Ports("a, b : in std_logic; y : out std_logic", "y <= a and b;");
        var l1 = LayeredLayout.Layout(n);
        var l2 = LayeredLayout.Layout(n);
        bool sameCells = l1.CellBounds.Count == l2.CellBounds.Count && l1.CellBounds.All(kv => l2.CellBounds.TryGetValue(kv.Key, out var r) && r == kv.Value);
        Assert.True(l1.CanvasWidth == l2.CanvasWidth && sameCells && l1.Wires.Count == l2.Wires.Count,
            $"two layouts of the same netlist differ: widths {l1.CanvasWidth}/{l2.CanvasWidth}, cells equal={sameCells}, wires {l1.Wires.Count}/{l2.Wires.Count}");
    }

    [Fact] public void Colliding_source_lines_give_unique_block_ids() => Assert.True(TestBlockGraphUniqueIds(), "block ids must be distinct (see the test output)");
    [Fact] public void A_sub_expression_folds_into_its_statement() => Assert.True(TestBlockGraphFoldsSubExpression(), "the EQ of a condition must fold into the MUX's block (see the test output)");
    [Fact] public void No_wire_crosses_a_block_interior() => Assert.True(TestBlockWiresAvoidBlocks(), "a routed wire crosses a block (see the test output)");

    private static bool TestBlockGraphUniqueIds()
    {
        var nets = new List<Net>
        {
            new("n_in",  "d",  NetKind.Wire, 1, NetOrigin.PortIn),
            new("n_o1",  "q1", NetKind.Wire, 1, NetOrigin.PortOut),
            new("n_o2",  "q2", NetKind.Wire, 1, NetOrigin.PortOut),
        };
        var cells = new List<Cell>
        {
            new("c1", CellKind.ADD, new[]{ new Pin("A","n_in") }, new[]{ new Pin("Y","n_o1") }, SourceLine: "q <= q + 1"),
            new("c2", CellKind.SUB, new[]{ new Pin("A","n_in") }, new[]{ new Pin("Y","n_o2") }, SourceLine: "q <= q - 1"),
        };
        var ports = new List<PortPin>
        {
            new("d",  PortDir.In,  1, "n_in"),
            new("q1", PortDir.Out, 1, "n_o1"),
            new("q2", PortDir.Out, 1, "n_o2"),
        };
        var netlist = new Netlist("collide", ports, nets, cells,
            new List<Interpreter.Synthesis.Diagnostic>());

        var blocks = BlockGraphBuilder.Build(netlist);
        var ids = blocks.Cells.Select(c => c.Id).ToList();
        int distinct = ids.Distinct(StringComparer.Ordinal).Count();
        Console.WriteLine($"  block ids: [{string.Join(", ", ids)}]  distinct={distinct}/{ids.Count}");
        return ids.Count == 2 && distinct == 2;
    }

    /// <summary>
    /// Regression: a statement that synthesises an anonymous sub-expression
    /// (SourceLine "_expr_…", e.g. the condition of a <c>when/else</c>) feeding
    /// the real statement must fold into ONE block — not a comparator box wired
    /// across the canvas to a distant mux box, which left the comparator's
    /// constant chips looking like they floated in empty space.
    /// </summary>
    private static bool TestBlockGraphFoldsSubExpression()
    {
        var nets = new List<Net>
        {
            new("n_sel",  "sel",  NetKind.Wire, 2, NetOrigin.PortIn),
            new("n_cond", "cond", NetKind.Wire, 1, NetOrigin.Signal),
            new("n_y",    "y",    NetKind.Wire, 1, NetOrigin.PortOut),
        };
        var cells = new List<Cell>
        {
            // Anonymous condition sub-expression (sel = "01") on its own _expr line…
            new("eq",  CellKind.EQ,  new[]{ new Pin("A","n_sel") },  new[]{ new Pin("Y","n_cond") },
                SourceLine: "_expr_deadbeef"),
            // …feeding the real when/else statement that selects y.
            new("mux", CellKind.MUX, new[]{ new Pin("S","n_cond") }, new[]{ new Pin("Y","n_y") },
                SourceLine: "y <= '1' when sel = \"01\" else '0'"),
        };
        var ports = new List<PortPin>
        {
            new("sel", PortDir.In,  2, "n_sel"),
            new("y",   PortDir.Out, 1, "n_y"),
        };
        var netlist = new Netlist("whenelse", ports, nets, cells,
            new List<Interpreter.Synthesis.Diagnostic>());

        var blocks = BlockGraphBuilder.Build(netlist);
        bool anyExprLine = blocks.Cells.Any(c =>
            c.SourceLine != null && c.SourceLine.StartsWith("_expr", StringComparison.Ordinal));
        Console.WriteLine($"  blocks={blocks.Cells.Count}  anyExprSourceLine={anyExprLine}");
        // The two cells collapse to a single block carrying the real line, and
        // no block is left keyed to the anonymous sub-expression.
        return blocks.Cells.Count == 1 && !anyExprLine;
    }

    /// <summary>
    /// Invariant for the obstacle-aware router (block styles): no wire segment
    /// may cut through a block's interior. Exercises the two hard cases — a
    /// self-feedback loop (output returning to its own input) and a forward net
    /// spanning several columns — plus the collide fixture.
    /// </summary>
    private static bool TestBlockWiresAvoidBlocks()
    {
        bool ok = true;

        // Fixture 1 — self-feedback: a block whose output drives its own input
        // (and an output port). The return path must not overlap the block.
        {
            var nets = new List<Net>
            {
                new("n_en", "en", NetKind.Wire, 1, NetOrigin.PortIn),
                new("n_q",  "q",  NetKind.Wire, 1, NetOrigin.PortOut),
            };
            var cells = new List<Cell>
            {
                new("acc", CellKind.ADD, new[]{ new Pin("A","n_q"), new Pin("B","n_en") },
                    new[]{ new Pin("Y","n_q") }, SourceLine: "q <= q + en"),
            };
            var ports = new List<PortPin>
            {
                new("en", PortDir.In,  1, "n_en"),
                new("q",  PortDir.Out, 1, "n_q"),
            };
            ok &= CheckWiresAvoidBlocks("self-feedback",
                new Netlist("fb", ports, nets, cells, new List<Interpreter.Synthesis.Diagnostic>()));
        }

        // Fixture 2 — multi-column forward span: c1 feeds both c2 and the
        // further-downstream c3, so c1→c3 skips a column.
        {
            var nets = new List<Net>
            {
                new("n_in", "d",  NetKind.Wire, 1, NetOrigin.PortIn),
                new("n1",   "s1", NetKind.Wire, 1, NetOrigin.Signal),
                new("n2",   "s2", NetKind.Wire, 1, NetOrigin.Signal),
                new("n_o",  "o",  NetKind.Wire, 1, NetOrigin.PortOut),
            };
            var cells = new List<Cell>
            {
                new("c1", CellKind.BUF, new[]{ new Pin("A","n_in") }, new[]{ new Pin("Y","n1") }, SourceLine: "s1 <= d"),
                new("c2", CellKind.BUF, new[]{ new Pin("A","n1") },   new[]{ new Pin("Y","n2") }, SourceLine: "s2 <= s1"),
                new("c3", CellKind.ADD, new[]{ new Pin("A","n2"), new Pin("B","n1") }, new[]{ new Pin("Y","n_o") }, SourceLine: "o <= s2 + s1"),
            };
            var ports = new List<PortPin>
            {
                new("d", PortDir.In,  1, "n_in"),
                new("o", PortDir.Out, 1, "n_o"),
            };
            ok &= CheckWiresAvoidBlocks("multi-span",
                new Netlist("span", ports, nets, cells, new List<Interpreter.Synthesis.Diagnostic>()));
        }

        // Fixture 3 — the colliding-source-lines fixture (two parallel blocks).
        {
            var nets = new List<Net>
            {
                new("n_in",  "d",  NetKind.Wire, 1, NetOrigin.PortIn),
                new("n_o1",  "q1", NetKind.Wire, 1, NetOrigin.PortOut),
                new("n_o2",  "q2", NetKind.Wire, 1, NetOrigin.PortOut),
            };
            var cells = new List<Cell>
            {
                new("c1", CellKind.ADD, new[]{ new Pin("A","n_in") }, new[]{ new Pin("Y","n_o1") }, SourceLine: "q1 <= d + 1"),
                new("c2", CellKind.SUB, new[]{ new Pin("A","n_in") }, new[]{ new Pin("Y","n_o2") }, SourceLine: "q2 <= d - 1"),
            };
            var ports = new List<PortPin>
            {
                new("d",  PortDir.In,  1, "n_in"),
                new("q1", PortDir.Out, 1, "n_o1"),
                new("q2", PortDir.Out, 1, "n_o2"),
            };
            ok &= CheckWiresAvoidBlocks("parallel",
                new Netlist("collide", ports, nets, cells, new List<Interpreter.Synthesis.Diagnostic>()));
        }

        return ok;
    }

    /// <summary>Builds the block layout with obstacle routing on and asserts no
    /// routed segment passes through a block interior (shrunk slightly so a pin
    /// stub touching the edge isn't a false positive).</summary>
    private static bool CheckWiresAvoidBlocks(string label, Netlist netlist)
    {
        const double inset = 2.0;
        var blocks = BlockGraphBuilder.Build(netlist);
        var layout = LayeredLayout.Layout(blocks, groupAware: false,
            sizeOf: BlockGraphBuilder.BlockSize, colGap: 260, rowGap: 120,
            crossingSweeps: 4, obstacleRouting: true);

        int crossings = 0;
        foreach (var wire in layout.Wires)
        {
            for (int i = 0; i + 1 < wire.Points.Count; i++)
            {
                var (x1, y1) = wire.Points[i];
                var (x2, y2) = wire.Points[i + 1];
                double loX = Math.Min(x1, x2), hiX = Math.Max(x1, x2);
                double loY = Math.Min(y1, y2), hiY = Math.Max(y1, y2);
                foreach (var b in layout.CellBounds.Values)
                {
                    double l = b.X + inset, r = b.X + b.Width - inset;
                    double t = b.Y + inset, bot = b.Y + b.Height - inset;
                    if (r <= l || bot <= t) continue;
                    // Axis-aligned segment vs. shrunk rect overlap.
                    bool overlap = hiX > l && loX < r && hiY > t && loY < bot;
                    if (overlap) crossings++;
                }
            }
        }
        Console.WriteLine($"  [{label}] wires={layout.Wires.Count} blocks={layout.CellBounds.Count} interiorCrossings={crossings}");
        return crossings == 0;
    }
}
