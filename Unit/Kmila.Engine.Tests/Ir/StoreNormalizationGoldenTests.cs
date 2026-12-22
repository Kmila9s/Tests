using System.Globalization;
using System.Numerics;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Ir;
using Interpreter.Ir.Values;
using Interpreter.Vhdl.Lowering;
using Interpreter.Vhdl.Semantics;
using Parser.Models;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.3.2 G1: how a run's store normalizes what is written to an object — value × declared form × destination — recorded
/// in <c>Fixtures/EvaluatorGolden/store.tsv.gz</c> before the store cell lost its object form, so the change is checked
/// to give the identical value. The rows G1 changed on purpose are in <c>store-explained.tsv</c>, each with its reason: in
/// them only the CLR type of the object the evaluator reads changes (an integer written as text reads as <c>int</c>, a real
/// as <c>double</c>: its declared type); its text and its packed value stay the table's, which this test checks too. The rows
/// whose value changed to follow GHDL are in <c>store-ghdl.tsv</c>, each with GHDL's evidence (v3.3.2 D, H6: a real declared
/// without <c>:=</c> starts at <c>real'left</c>). For every object of a design declaring each kind of type the engine stores (logic, bit,
/// boolean, character, integers and their subtypes, real, vectors in both directions, numeric_std, bit_vector, string, an
/// enumeration, a record, arrays, time) a row holds:
/// <list type="bullet">
/// <item><description>its declared value, as the evaluator reads it (<c>Read</c>: CLR shape and text) and packed (<c>ReadPacked</c>);</description></item>
/// <item><description>each value of the forms the evaluator writes to such an object (char or text logic, int, long, BigInteger,
/// integer text as a loop parameter holds it, double, bool or its text, enumeration literal), read back both ways;</description></item>
/// <item><description>its declared value written packed, as the scheduler writes a resolved value (<c>StoreCell.Write</c>), read back.</description></item>
/// </list>
/// A loop parameter's cell (an integer holding the text <c>"0"</c>, <c>Activation</c>) has its own rows. Each failure names
/// the object, the value written and both results.
/// </summary>
public class StoreNormalizationGoldenTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity store_golden is
          port (pi : in std_logic; po : out std_logic_vector(3 downto 0); pn : in natural := 3);
        end entity;
        architecture a of store_golden is
          type state_t is (idle, run, done);
          type pair_t is record
            a : std_logic;
            n : integer range 0 to 7;
          end record;
          type mem_t is array (0 to 1) of std_logic_vector(3 downto 0);
          type ints_t is array (0 to 2) of integer;
          signal sl : std_logic;
          signal su : std_ulogic := '1';
          signal b : bit;
          signal f : boolean;
          signal c : character := 'q';
          signal i : integer;
          signal ir : integer range -4 to 3;
          signal n : natural;
          signal p : positive;
          signal r : real;
          signal r2 : real := 1.5;
          signal v8 : std_logic_vector(7 downto 0);
          signal v4 : std_logic_vector(0 to 3) := "0011";
          signal v1 : std_logic_vector(0 downto 0);
          signal u4 : unsigned(3 downto 0);
          signal s4 : signed(3 downto 0) := "1110";
          signal bv : bit_vector(2 downto 0);
          signal str : string(1 to 5) := "hello";
          signal st : state_t;
          signal st2 : state_t := done;
          signal pr : pair_t;
          signal mem : mem_t;
          signal ia : ints_t;
          signal t : time := 2 ns;
        begin
        end architecture;
        """;

    private static readonly List<(string Call, string Result)> Rows = [];

    private static string Show(object? value) => value switch
    {
        null => "null",
        char ch => $"Char:'{ch}'",
        double d => $"Double:{d.ToString("R", CultureInfo.InvariantCulture)}",
        IFormattable f => $"{value.GetType().Name}:{f.ToString(null, CultureInfo.InvariantCulture)}",
        _ => $"{value.GetType().Name}:{value}",
    };

    private static string Show(IrValue packed) => $"{packed.Kind}:{packed}";

    // The value of `cell` both ways (the evaluator's reader and the packed reader), or the exception either throws.
    private static string Observe(EvalContext ctx, Variable cell)
    {
        try { return $"{Show(ctx.Read(cell))} | {Show(ctx.ReadPacked(cell))}"; }
        catch (Exception e) { return $"{e.GetType().Name}: {e.Message}"; }
    }

    private static void Row(string call, string result) => Rows.Add(($"{Rows.Count:D3} {call}", result));

    // The forms the evaluator writes to an object of `kind` (what Transform and the store then normalize).
    private static IEnumerable<object> Written(IrTypeKind kind, Variable v) => kind switch
    {
        IrTypeKind.Logic => ['1', "0", "Z", 'U', "-", "X", "H"],
        IrTypeKind.Bit => ['1', "0"],
        IrTypeKind.Boolean => [true, false, "True", "false"],
        IrTypeKind.Character => ['a', "b"],
        IrTypeKind.Integer => [5, -3, 0, 5L, new BigInteger(7), "12", "0", "-2"],
        IrTypeKind.Real => [2.5, 0.1, -1e-3, 3, "1.5"],
        IrTypeKind.LogicVector when v.Size > 0 =>
            [Bits("01010101", v.Size), Bits("UX01ZWLH", v.Size), Bits("1", v.Size), .. v.TypeMark is "unsigned" or "signed" ? new object[] { 5, 0 } : []],
        IrTypeKind.String => ["world"],
        IrTypeKind.Enum => ["run", "done", "RUN"],
        IrTypeKind.Time => [5_000_000L, 0L],
        _ => [],
    };

    private static string Bits(string pattern, int width) =>
        new([.. Enumerable.Range(0, width).Select(k => pattern[k % pattern.Length])]);

    [Fact]
    public void Every_value_the_store_holds_is_normalized_as_its_golden()
    {
        Rows.Clear();
        var unit = EngineFixture.AnalyzeSource(Design);
        unit.ThrowIfFailed();
        var design = unit.Units.Single(u => u.HasBody).Design;
        var ctx = InitialValueSeeder.Start(design, new RunSeed(InitialValuePolicy.Lrm), new SimulationContext(), strict: false);
        var store = ctx.Store!;
        foreach (var signal in design.Objects)
        {
            var cell = store.Cell(signal);
            var kind = VhdlTypes.KindOf(cell);
            string what = $"{signal.Name}:{kind}/{cell.Type}[{cell.Size}]{(cell.TypeMark is { } m ? "/" + m : "")}";
            Row($"{what} declared", Observe(ctx, cell));
            var declared = ctx.Read(cell);
            var declaredPacked = ctx.ReadPacked(cell);
            foreach (var value in Written(kind, cell))
            {
                string result;
                try { ctx.Write(cell, value); result = Observe(ctx, cell); }
                catch (Exception e) { result = $"{e.GetType().Name}: {e.Message}"; }
                Row($"{what} write {Show(value)}", result);
            }
            // The declared value written back as read (a round trip, also for records and arrays), then packed.
            ctx.Write(cell, declared);
            Row($"{what} write back declared", Observe(ctx, cell));
            store.CellOf(signal)!.Write(declaredPacked);
            Row($"{what} write packed {Show(declaredPacked)}", Observe(ctx, cell));
        }

        // A loop parameter's cell: an integer object holding the text "0" until the loop writes it (Activation).
        var loop = new Variable("k", "0", Constants.DATATYPES.INTEGER);
        var (loopCtx, _, _) = EngineFixture.Run(new SignalScheduler(), new Interpreter.Vhdl.Analysis.DesignContext(), loop);
        Row("loop k declared", Observe(loopCtx, loop));
        foreach (var value in new object[] { 1, "2", 3L })
        {
            loopCtx.Write(loop, value);
            Row($"loop k write {Show(value)}", Observe(loopCtx, loop));
        }

        var explained = ListOf("store-explained.tsv");
        var ghdl = ListOf("store-ghdl.tsv");
        var golden = EvaluatorGolden.Read("store.tsv.gz");
        // An explained change keeps the text and the packed value of the table's result: only the CLR type may differ.
        var notTypeOnly = explained.Where(e => golden.TryGetValue(e.Key, out var was) && WithoutType(was) != WithoutType(e.Value))
            .Select(e => $"{e.Key}: the table has {golden[e.Key]}, the list {e.Value}").ToList();
        Assert.True(notTypeOnly.Count == 0, "store-explained.tsv may only change the CLR type of a result, never its text or packed value:\n"
            + string.Join('\n', notTypeOnly));
        // A row follows one list at most, and every listed row is one the design still gives (else the list is stale).
        var both = explained.Keys.Intersect(ghdl.Keys).ToList();
        Assert.True(both.Count == 0, $"a row is listed in store-explained.tsv and in store-ghdl.tsv: {string.Join(", ", both)}");
        var calls = Rows.Select(r => r.Call).ToHashSet(StringComparer.Ordinal);
        var unused = explained.Keys.Concat(ghdl.Keys).Where(k => !calls.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"listed rows the test no longer gives (remove them from their list): {string.Join(", ", unused)}");
        EvaluatorGolden.Verify("store.tsv.gz", [.. Rows], explained.Concat(ghdl).ToDictionary(StringComparer.Ordinal));
    }

    // The rows of a list of changes: call → result now (its third column is the reason or GHDL's evidence).
    private static Dictionary<string, string> ListOf(string file)
    {
        string path = EngineFixture.FixturePath("EvaluatorGolden", file);
        Assert.True(File.Exists(path), $"the list of changes {file} is missing at {path}");
        var rows = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(path).Where(l => l.Length > 0 && !l.StartsWith('#')))
        {
            var cols = line.Split('\t');
            Assert.True(cols.Length == 3, $"{file}: a row needs call, result and reason separated by tabs: {line}");
            rows[cols[0]] = cols[1];
        }
        return rows;
    }

    // "Int32:12 | Integer:12" without its CLR type: "12 | Integer:12".
    private static string WithoutType(string result) => result[(result.IndexOf(':') + 1)..];
}
