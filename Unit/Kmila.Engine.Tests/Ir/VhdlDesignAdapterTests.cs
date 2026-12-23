using Interpreter.Ir;
using Kmila.Frontend;
using Xunit;
using Interpreter.Vhdl.Lowering;
using Interpreter.Vhdl.Models;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// The VHDL front-end's lowering to the language-neutral IR (Fase 2, v3.2.1): every object
/// with its kind, type and shape, every concurrent unit (generates unrolled) with its
/// sensitivity, and the transitional binding to the parsed objects that hold the values.
/// </summary>
public class VhdlDesignAdapterTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity dut is
          generic (N : integer := 4);
          port (clk : in std_logic;
                v   : in std_logic_vector(7 downto 0);
                s   : in signed(3 downto 0);
                io  : inout std_logic;
                y   : out unsigned(0 to 3);
                ok  : out boolean);
        end entity;
        architecture rtl of dut is
          type state_t is (idle, run, done);
          type pair_t is record lo : std_logic; hi : std_logic_vector(1 downto 0); end record;
          type mem_t is array (0 to 3) of std_logic_vector(7 downto 0);
          constant K : integer := 3;
          signal st  : state_t;
          signal p   : pair_t;
          signal mem : mem_t;
          signal cnt : integer range 0 to 15;
          signal a, b, c, q : std_logic;
        begin
          reg : process (clk)
            variable acc : integer := 0;
          begin
            if rising_edge(clk) then q <= a; acc := acc + 1; end if;
          end process;
          comb : process (all) begin c <= a and b; end process;
          stim : process begin a <= '1'; wait for 10 ns; wait; end process;
          b <= a or q;
          assert a = '1' or q = '0' report "x";
          ok <= a'stable(5 ns);
          g : for i in 0 to 1 generate
            gp : process (clk) begin if rising_edge(clk) then mem(i) <= v; end if; end process;
          end generate;
        end architecture;
        """;

    private static (ParsedUnit Unit, IrDesign Ir) Lower(string vhdl = Design)
    {
        var unit = EngineFixture.AnalyzeSource(vhdl);
        unit.ThrowIfFailed();
        var top = unit.Entities.Single(e => e.Architecture != null);
        return (unit, unit.IrOf(top));
    }

    private static IrSignal Obj(IEnumerable<IrSignal> objects, string name) =>
        objects.Single(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Ports_keep_their_order_mode_type_and_shape()
    {
        var (_, ir) = Lower();
        Assert.Equal("dut", ir.Name);
        Assert.Equal(["clk", "v", "s", "io", "y", "ok"], ir.Ports.Select(p => p.Name));
        Assert.All(ir.Ports, p => Assert.Equal(IrObjectKind.Port, p.Kind));

        var clk = Obj(ir.Ports, "clk");
        Assert.Equal((IrPortMode.In, IrTypeKind.Logic, 1, (IrRange?)null), (clk.PortMode, clk.Type, clk.Width, clk.Range));
        var v = Obj(ir.Ports, "v");
        Assert.Equal((IrTypeKind.LogicVector, 8, new IrRange(7, 0, true), false), (v.Type, v.Width, v.Range, v.Signed));
        var s = Obj(ir.Ports, "s");
        Assert.Equal((IrTypeKind.LogicVector, 4, true), (s.Type, s.Width, s.Signed));
        Assert.Equal(IrPortMode.InOut, Obj(ir.Ports, "io").PortMode);
        var y = Obj(ir.Ports, "y");
        Assert.Equal((IrPortMode.Out, new IrRange(0, 3, false), false), (y.PortMode, y.Range, y.Signed));
        Assert.Equal(IrTypeKind.Boolean, Obj(ir.Ports, "ok").Type);
    }

    [Fact]
    public void Body_objects_generics_and_variables_are_classified()
    {
        var (_, ir) = Lower();
        var n = Assert.Single(ir.Generics);
        Assert.Equal(("N", IrObjectKind.Generic, (IrPortMode?)null), (n.Name, n.Kind, n.PortMode));

        Assert.Equal(IrObjectKind.Constant, Obj(ir.Signals, "K").Kind);
        var st = Obj(ir.Signals, "st");
        Assert.Equal((IrObjectKind.Signal, IrTypeKind.Enum), (st.Kind, st.Type));
        Assert.Equal(["idle", "run", "done"], st.EnumLiterals!);
        var p = Obj(ir.Signals, "p");
        Assert.Equal(IrTypeKind.Record, p.Type);
        Assert.Equal(3, p.Layout!.Width);
        Assert.Equal(IrTypeKind.Array, Obj(ir.Signals, "mem").Type);
        Assert.Equal(IrTypeKind.Integer, Obj(ir.Signals, "cnt").Type);

        var acc = Assert.Single(ir.Processes.Single(x => x.Label == "reg").Variables);
        Assert.Equal(("acc", IrObjectKind.Variable, IrTypeKind.Integer), (acc.Name, acc.Kind, acc.Type));
    }

    [Fact]
    public void Processes_come_in_declaration_order_with_their_sensitivity()
    {
        var (_, ir) = Lower();
        var units = ir.Processes;
        // reg, comb, stim, b <= …, assert, ok <= …, and one process per generate iteration.
        Assert.Equal(8, units.Count);

        IEnumerable<string> Names(IrProcess x) => x.Sensitivity.Select(s => s.Name.ToLowerInvariant()).Order();

        var reg = units[0];
        Assert.Equal(("reg", IrProcessOrigin.Written, IrSensitivityKind.Explicit), (reg.Label, reg.Origin, reg.SensitivityKind));
        Assert.Equal(["clk"], Names(reg));
        Assert.True(reg.SourceLine > 0, "expected (reg.SourceLine > 0) to hold in VhdlDesignAdapterTests");

        var comb = units[1];
        Assert.Equal(IrSensitivityKind.All, comb.SensitivityKind);
        Assert.Equal(["a", "b"], Names(comb));   // c is only written

        var stim = units[2];
        Assert.Equal(IrSensitivityKind.Wait, stim.SensitivityKind);
        Assert.Empty(stim.Sensitivity);

        var assign = units[3];
        Assert.Equal((IrProcessOrigin.Equivalent, IrSensitivityKind.Implicit), (assign.Origin, assign.SensitivityKind));
        Assert.Equal(["a", "q"], Names(assign));   // not the target b

        var assertion = units[4];
        Assert.Equal((IrProcessOrigin.Equivalent, IrSensitivityKind.Implicit), (assertion.Origin, assertion.SensitivityKind));
        Assert.Equal(["a", "q"], Names(assertion));

        // 'stable(T) changes without an event on a: it runs every delta.
        Assert.Equal(IrSensitivityKind.EveryDelta, units[5].SensitivityKind);

        // The generate is unrolled: one written process per iteration, each on clk.
        Assert.All(units.Skip(6), g => Assert.Equal((IrProcessOrigin.Written, IrSensitivityKind.Explicit), (g.Origin, g.SensitivityKind)));
        Assert.All(units.Skip(6), g => Assert.Equal(["clk"], Names(g)));
    }

    [Fact]
    public void The_store_reaches_the_parsed_objects_that_hold_the_values()
    {
        var (unit, ir) = Lower();
        var top = unit.Entities.Single(e => e.Architecture != null);
        foreach (var port in ir.Ports)
        {
            Assert.Same(top.Ports.Single(p => p.Name == port.Name), ir.Cells.Cell(port));
            Assert.Same(port, ir.Cells.SignalOf(ir.Cells.Cell(port)));
        }
        // Each object has its own number in the design (v3.2.5 D1): where a run keeps its value.
        var indexes = ir.Objects.Concat(ir.Generics).Concat(ir.Processes.SelectMany(p => p.Variables)).Select(o => o.Index).ToList();
        Assert.True(indexes.All(i => i >= 0) && indexes.Distinct().Count() == indexes.Count,
            $"every object should have its own index from 0; got {string.Join(", ", ir.Objects.Concat(ir.Generics).Select(o => $"{o.Name}={o.Index}"))}");
        // What a run registers and traces: the ports and the body objects, in that order.
        Assert.Equal(ir.Objects.Select(o => o.Name), ir.Cells.Objects.Select(o => o.Name));
        Assert.Same(ir, unit.IrOf(top));   // lowered once per unit
    }

    [Fact]
    public void Ports_resolve_whole_or_by_part()
    {
        var (_, ir) = Lower();
        Assert.Equal(new IrPortRef(Obj(ir.Ports, "clk"), null), VhdlPorts.Resolve(ir, "CLK"));
        Assert.Equal(("v", "v(3)"), VhdlPorts.Resolve(ir, "v(3)") is { } bit ? (bit.Port.Name, bit.Part?.Text) : default);
        Assert.Equal(("v", "v(5 downto 2)"), VhdlPorts.Resolve(ir, "v(5 downto 2)") is { } slice ? (slice.Port.Name, slice.Part?.Text) : default);
        Assert.Null(VhdlPorts.Resolve(ir, "nope"));
        Assert.Null(VhdlPorts.Resolve(ir, "cnt"));   // a body signal is not a port
    }

    // v3.2.4 D4 (contract decided in PLAN_2026-11-29_v324_sintesis_sobre_ir, told to the user): a unit
    // without an architecture lowers to its interface instead of throwing; simulating it is the error.
    [Fact]
    public void A_unit_without_architecture_lowers_to_its_interface()
    {
        var unit = EngineFixture.AnalyzeSource("entity lonely is port (a : in bit); end entity;");
        var lonely = Assert.Single(unit.Entities);
        var ir = VhdlDesignAdapter.From(lonely);
        Assert.True(!ir.HasBody && ir.BodyName is null && ir.Processes.Count == 0 && ir.Instances.Count == 0,
            $"interface-only design: HasBody={ir.HasBody}, body '{ir.BodyName}', {ir.Processes.Count} processes, {ir.Instances.Count} instances");
        Assert.True(ir.Ports.Select(p => p.Name).SequenceEqual(["a"]), $"ports: [{string.Join(", ", ir.Ports.Select(p => p.Name))}]");
        var e = Assert.Throws<InvalidOperationException>(() => new Interpreter.Engine.DeltaCycleEngine().Initialize(ir));
        Assert.True(e.Message.Contains("has no architecture", StringComparison.Ordinal), $"simulating it: {e.Message}");
    }

    [Fact]
    public void A_design_is_described_once()
    {
        var (unit, ir) = Lower();
        var top = unit.Entities.Single(e => e.Architecture != null);
        Assert.Same(ir, VhdlDesignAdapter.From(top, unit.LineMap));
        Assert.True(ir.BodyName == "rtl" && ir.HasBody, $"body: '{ir.BodyName}', HasBody={ir.HasBody}");
    }

    [Fact]
    public void Objects_describe_memories_and_constants()
    {
        var (_, ir) = Lower();
        var mem = Obj(ir.Signals, "mem");
        Assert.True(mem.ElementWidth == 8 && mem.Length == 4, $"mem (array 0 to 3 of 8 bits): element {mem.ElementWidth}, length {mem.Length}");
        var k = Obj(ir.Signals, "K");
        Assert.True(k.Kind == IrObjectKind.Constant && k.StaticValue == "3", $"constant K := 3: kind {k.Kind}, value '{k.StaticValue}'");
        Assert.True(Obj(ir.Generics, "N").StaticValue == "4", $"generic N := 4: value '{Obj(ir.Generics, "N").StaticValue}'");
    }

    private const string Hierarchy = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity leaf is
          generic (W : integer := 2);
          port (d : in std_logic_vector(3 downto 0); e : in std_logic; q : out std_logic; r : out std_logic);
        end entity;
        architecture rtl of leaf is begin q <= d(0) and e; r <= e; end architecture;
        library ieee;
        use ieee.std_logic_1164.all;
        entity top is port (x : in std_logic_vector(3 downto 0); a, b : in std_logic; y : out std_logic); end entity;
        architecture rtl of top is
          component leaf
            generic (W : integer := 2);
            port (d : in std_logic_vector(3 downto 0); e : in std_logic; q : out std_logic; r : out std_logic);
          end component;
          signal s : std_logic_vector(3 downto 0);
        begin
          u1 : leaf generic map (W => 3) port map (d => x, e => a and b, q => s(1), r => open);
          u2 : entity work.leaf(rtl) port map (x, b, y, open);
        end architecture;
        """;

    [Fact]
    public void Instances_describe_their_maps()
    {
        var unit = EngineFixture.AnalyzeSource(Hierarchy);
        unit.ThrowIfFailed();
        var top = unit.IrOf(unit.Entities.Single(e => e.Name == "top"));
        Assert.True(top.Instances.Select(i => i.Label).SequenceEqual(["u1", "u2"]), $"instances: [{string.Join(", ", top.Instances.Select(i => i.Label))}]");
        var (u1, u2) = (top.Instances[0], top.Instances[1]);
        Assert.True(u1.Unit == "leaf" && u1.SourceLine == 18, $"u1: unit '{u1.Unit}', line {u1.SourceLine}");
        Assert.True(u1.Generics.Single() is { FormalName: "W", Actual.Kind: IrActualKind.Expression }, $"u1 generic map: {u1.Generics.Single()}");
        var ports = u1.Ports;
        Assert.True(ports[0].Actual is { Kind: IrActualKind.Object, Signal.Name: "x" }, $"d => x: {ports[0].Actual}");
        Assert.True(ports[1].Actual is { Kind: IrActualKind.Expression, Value: Interpreter.Ir.Expressions.IrBinary }, $"e => a and b: {ports[1].Actual}");
        Assert.True(ports[2].Actual is { Kind: IrActualKind.Object, Signal.Name: "s", Value: Interpreter.Ir.Expressions.IrIndex }, $"q => s(1): {ports[2].Actual}");
        Assert.True(ports[3].Actual.Kind == IrActualKind.Open, $"r => open: {ports[3].Actual}");
        Assert.True(u2.Architecture == "rtl" && u2.Ports.All(p => p.Formal is null), $"u2: arch '{u2.Architecture}', formals [{string.Join(", ", u2.Ports.Select(p => p.Formal))}]");

        var leaf = unit.IrOf(unit.Entities.Single(e => e.Name == "leaf"));
        var bound = u2.Bind(leaf);
        Assert.True(bound.Select(b => (b.Formal.Name, b.Actual.Kind)).SequenceEqual(
            [("d", IrActualKind.Object), ("e", IrActualKind.Object), ("q", IrActualKind.Object), ("r", IrActualKind.Open)]),
            $"u2 bound by position: [{string.Join(", ", bound.Select(b => $"{b.Formal.Name}={b.Actual.Kind}"))}]");
        Assert.True(u1.BindGenerics(leaf).Single() is { Formal.Name: "W", Actual.Text: "3" }, $"u1 generics bound: {u1.BindGenerics(leaf).Single()}");
    }

    private const string GeneratedInstances = """
        library ieee; use ieee.std_logic_1164.all;
        entity cell is
          generic (K : integer := 0);
          port (a, ci : in std_logic; co : out std_logic);
        end entity;
        architecture rtl of cell is begin co <= a xor ci; end architecture;
        library ieee; use ieee.std_logic_1164.all;
        entity chain is
          port (a : in std_logic_vector(3 downto 0); ci : in std_logic; co : out std_logic);
        end entity;
        architecture rtl of chain is
          signal c : std_logic_vector(4 downto 0);
        begin
          c(0) <= ci;
          stages : for i in 0 to 3 generate
            even : if i mod 2 = 0 generate
              u : entity work.cell generic map (K => i) port map (a => a(i), ci => c(i), co => c(i + 1));
            end generate;
            odd : if i mod 2 = 1 generate
              u : entity work.cell port map (a(i), c(i), c(i + 1));
            end generate;
          end generate;
          co <= c(4);
        end architecture;
        """;

    [Fact]
    public void Instances_in_a_generate_are_one_copy_per_iteration_with_the_parameter_replaced()
    {
        // v3.2.7 L5: before, a generate body skipped its instances (the hierarchy counted none of them).
        var unit = EngineFixture.AnalyzeSource(GeneratedInstances);
        unit.ThrowIfFailed();
        var chain = unit.IrOf(unit.Entities.Single(e => e.Name == "chain"));
        string[] expected = ["stages__0__u", "stages__1__u", "stages__2__u", "stages__3__u"];
        Assert.True(chain.Instances.Select(i => i.Label).SequenceEqual(expected),
            $"expected the copies [{string.Join(", ", expected)}] (one per iteration, the branch its if-generate keeps); got [{string.Join(", ", chain.Instances.Select(i => i.Label))}]");
        for (int i = 0; i < 4; i++)
        {
            var instance = chain.Instances[i];
            // The actuals as written, token by token (spaces between tokens do not matter).
            string actuals = string.Join(", ", instance.Ports.Select(p => p.Actual.Text.Replace(" ", "")));
            Assert.True(actuals == $"a({i}), c({i}), c({i}+1)",
                $"{instance.Label}: the port actuals with i replaced by {i} should be \"a({i}), c({i}), c({i}+1)\"; got \"{actuals}\"");
        }
        var even = chain.Instances[2].Generics.Single();
        Assert.True(even is { FormalName: "K" } && even.Actual.Text == "2",
            $"stages__2__u: the generic map K => i should give K => 2; got {even.FormalName} => {even.Actual.Text}");
    }
}
