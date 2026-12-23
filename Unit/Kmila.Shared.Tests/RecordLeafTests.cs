using Interpreter.Ir;
using Interpreter.Vhdl.Models;
using Kmila.Frontend;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.2 F (engine queue M14): each leaf of a record in the IR (<see cref="IrRecordLeaf"/>) says its class, type and literals,
/// decodes its bits and starts with the bits the front-end's codec gives the field (<see cref="FieldCodec"/>), field by field —
/// so the waveform rows and the stimulus inputs read from <see cref="IrType.RecordLeaves"/> show what they show today.
/// </summary>
public class RecordLeafTests
{
    private static (string, string) Package(string numeric) => ("p.vhd", $$"""
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.{{numeric}}.all;
        package p is
          type state is (idle, run, done);
          type mix is record
            st  : state;
            ok  : boolean;
            l   : std_logic;
            v1  : std_logic_vector(0 downto 0);
            n   : integer range -8 to 7;
            u   : unsigned(3 downto 0);
            b   : bit;
          end record;
        end package;
        """);

    private const string Top = """
        library ieee;
        use ieee.std_logic_1164.all;
        use work.p.all;
        entity top is
          port (x : in mix; y : out std_logic);
        end entity;
        architecture rtl of top is
        begin
          y <= x.l;
        end architecture;
        """;

    public static TheoryData<string> Numerics => new() { "numeric_std", "numeric_bit" };

    [Theory]
    [MemberData(nameof(Numerics))]
    public void Each_leaf_decodes_and_starts_as_the_fields_codec(string numeric)
    {
        var design = TestDesigns.Load(HdlLanguages.Vhdl, [Package(numeric), ("top.vhd", Top)], "top");
        design.ThrowIfFailed();
        var port = design.Ir!.Ports.Single(p => p.Name == "x");
        var leaves = port.DeclaredType.RecordLeaves ?? throw new Xunit.Sdk.XunitException("x is a record: its declared type should list its leaves");
        var fields = port.Layout!.Leaves().ToList();
        Assert.True(leaves.Count == fields.Count, $"one IR leaf per field: {fields.Count} fields, {leaves.Count} leaves");

        foreach (var (leaf, (path, offset, field)) in leaves.Zip(fields))
        {
            string initial = FieldCodec.DefaultBits(field, design.NumericIsBit);
            Assert.True(leaf.Path == path && leaf.Offset == offset && leaf.InitialBits == initial,
                $"{numeric}, leaf {path}: expected offset {offset} and initial bits \"{initial}\", got {leaf.Path} at {leaf.Offset}, \"{leaf.InitialBits}\"");
            foreach (var bits in new[] { initial, new string('1', field.Width), new string('0', field.Width), "0" + new string('1', Math.Max(0, field.Width - 1)) })
            {
                object expected = FieldCodec.DecodeValue(field, bits), got = leaf.Decode(bits);
                Assert.True(Equals(expected, got), $"{numeric}, leaf {path}, bits \"{bits}\": the codec reads {expected} ({expected.GetType().Name}), the leaf {got} ({got.GetType().Name})");
            }
        }

        var byName = leaves.ToDictionary(l => l.Name);
        string Shown(string n) => $"{n}: {byName[n].Kind} {byName[n].Type.Name}";
        Assert.True(byName["st"] is { Kind: IrTypeKind.Enum, EnumLiterals: ["idle", "run", "done"] } && byName["st"].Type.Name == "state",
            $"st is an enumeration of type state with its three literals; got {Shown("st")} [{string.Join(",", byName["st"].EnumLiterals ?? [])}]");
        Assert.True(byName["ok"].Kind == IrTypeKind.Boolean && byName["l"].Kind == IrTypeKind.Logic && byName["v1"].Kind == IrTypeKind.LogicVector
                    && byName["n"].Kind == IrTypeKind.Integer && byName["b"].Kind == IrTypeKind.Bit,
            $"a boolean, a std_logic, a 1-bit vector, an integer and a bit each keep their class; got {string.Join("; ", new[] { "ok", "l", "v1", "n", "b" }.Select(Shown))}");
        Assert.True(byName["u"].InitialBits == (numeric == "numeric_bit" ? "0000" : "UUUU"),
            $"u is {numeric}'s unsigned(3 downto 0): it starts at {(numeric == "numeric_bit" ? "\"0000\"" : "\"UUUU\"")}; got \"{byName["u"].InitialBits}\"");
    }
}
