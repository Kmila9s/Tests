using Interpreter.Ir;
using Kmila.Frontend;

namespace Kmila.Shared.Tests.Ir;

/// <summary>
/// v3.3.2 B: every object of an elaborated design knows its scope (<see cref="IrSignal.Place"/>) and the design its scope
/// tree (<see cref="IrDesign.ScopeTree"/>), as GHDL dumps them: the expected listings are the headers GHDL 6 writes for
/// these fixtures (<c>ghdl -r --vcd</c>), objects in order (ports as the entity declares them, then signals), an
/// <c>inout</c> formal as an alias of the signal it is.
/// </summary>
public sealed class ScopePlaceTests
{
    private static IrDesign Load(string top, params string[] files)
    {
        var design = Frontends.ForSources(files).LoadDesign(new DesignRequest
        {
            Files = files, Entry = top, EntryIsExplicit = true, Elaborate = true,
        });
        design.ThrowIfFailed();
        return design.Ir!;
    }

    /// <summary>Each scope of <paramref name="ir"/> as <c>path: leaf leaf…</c> (top = <c>.</c>), objects and aliases in order.</summary>
    private static List<string> Listing(IrDesign ir)
    {
        var lines = new List<string>();
        Walk(ir.ScopeTree, "");
        return lines;

        void Walk(IrScopeNode node, string path)
        {
            var objects = ir.Ports.Concat(ir.Signals).Where(s => s.Place is { } p && p.PathText == path)
                .Select(s => (s.Place!.Order, s.Place.Leaf)).Concat(node.Aliases.Select(a => (a.Order, a.Leaf)))
                .OrderBy(o => o.Order).Select(o => o.Leaf);
            lines.Add($"{(path.Length == 0 ? "." : path)}: {string.Join(' ', objects)}");
            foreach (var child in node.Children)
                Walk(child, path.Length == 0 ? child.Segment!.Display : $"{path}.{child.Segment!.Display}");
        }
    }

    [Fact]
    public void NestedInstancesAndGenerateCopiesAreScopesInGhdlOrder()
    {
        var ir = Load("scopes_top", TestDesigns.FixturePath("V332", "scopes_nested.vhd"));
        string[] ghdl =
        [
            ".: a s shared_bus",
            "m0: a s bus_io c",
            "m0.g(0): ",
            "m0.g(0).u: x y io inner",
            "m0.g(1): ",
            "m0.g(1).u: x y io inner",
        ];
        Assert.True(ghdl.SequenceEqual(Listing(ir)),
            $"scopes differ from GHDL's header.\nexpected:\n  {string.Join("\n  ", ghdl)}\nIR:\n  {string.Join("\n  ", Listing(ir))}");

        var m0 = ir.ScopeTree.Children.Single();
        Assert.True(m0.Segment is { Name: "m0", Kind: IrScopeKind.Instance, Unit: "mid" }, $"m0 is an instance of mid, got {m0.Segment}");
        var g0 = m0.Children[0];
        Assert.True(g0.Segment is { Name: "g", Kind: IrScopeKind.Generate, Index: 0 }, $"g(0) is copy 0 of generate g, got {g0.Segment}");
        Assert.True(g0.Children.Single().Segment is { Kind: IrScopeKind.Instance, Unit: "leaf" }, $"g(0).u is an instance of leaf, got {g0.Children.Single().Segment}");
    }

    [Fact]
    public void InoutFormalsAreAliasesOfTheSignalTheyAre()
    {
        var ir = Load("scopes_top", TestDesigns.FixturePath("V332", "scopes_nested.vhd"));
        var m0 = ir.ScopeTree.Children.Single();
        var busIo = m0.Aliases.Single();
        Assert.True(busIo is { Leaf: "bus_io", Target: "shared_bus", Part: null }, $"m0.bus_io is shared_bus, got {busIo}");
        // A formal associated with the parent's inout formal is the same signal, one scope further.
        var io = m0.Children[1].Children.Single().Aliases.Single();
        Assert.True(io is { Leaf: "io", Target: "shared_bus" }, $"m0.g(1).u.io is shared_bus, got {io}");
    }

    [Fact]
    public void ABlockInEachGenerateCopyDeclaresItsOwnSignal()
    {
        var ir = Load("blk_gen", Path.Combine(TestDesigns.FixturePath("Cases", "gaps"), "b-block-in-generate-copies", "variants", "vhdl", "reference", "blk_gen.vhdl"));
        string[] ghdl = [".: a z", "g(0): t", "g(0).b: u", "g(1): t", "g(1).b: u"];
        Assert.True(ghdl.SequenceEqual(Listing(ir)),
            $"scopes differ from GHDL's header.\nexpected:\n  {string.Join("\n  ", ghdl)}\nIR:\n  {string.Join("\n  ", Listing(ir))}");
        var b = ir.ScopeTree.Children[0].Children.Single();
        Assert.True(b.Segment is { Name: "b", Kind: IrScopeKind.Block }, $"g(0).b is a block, got {b.Segment}");
    }
}
