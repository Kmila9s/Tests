using Kmila.Frontend;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.2 G7 (engine queue M11): the block codec gives the line → block map and the per-line diagnostics the VHDL emitter
/// keeps after an emit, so the editor can go through <see cref="IBlockCodec"/> alone.
/// </summary>
public class BlockCodecLineMapTests
{
    // A hand-built workspace with fixed block ids; the binop lacks its OP, so the emitter records a diagnostic at its line.
    private const string Workspace = """
        {"blocks":{"blocks":[{"type":"kmila_vhdl_entity","id":"ent","fields":{"NAME":"t"},"inputs":{"PORTS":{"block":{"type":"kmila_vhdl_port","id":"port_y","fields":{"NAME":"y","DIR":"out","TYPE":"std_logic"}}}}},{"type":"kmila_vhdl_architecture","id":"arch","fields":{"NAME":"rtl","OF":"t"},"inputs":{"BODY":{"block":{"type":"kmila_vhdl_assign_concurrent","id":"asg","fields":{"TARGET":"y"},"inputs":{"VALUE":{"block":{"type":"kmila_vhdl_binop","id":"op","inputs":{"LHS":{"block":{"type":"kmila_vhdl_id","id":"lhs","fields":{"NAME":"a"}}},"RHS":{"block":{"type":"kmila_vhdl_id","id":"rhs","fields":{"NAME":"b"}}}}}}}}}}}]}}
        """;

    [Fact]
    public void The_codec_gives_the_emitters_line_map_and_diagnostics()
    {
        var emitter = new VhdlBlockEmitter();
        string expected = emitter.Emit(Workspace);
        var source = BlockCodecs.For(HdlLanguages.Vhdl)!.ToSource(Workspace);

        string Map(IEnumerable<KeyValuePair<int, string>> m) => string.Join(", ", m.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}→{kv.Value}"));
        string Diags(IEnumerable<EmitterDiagnostic> d) => string.Join("; ", d.Select(x => $"{x.Line}:{x.BlockId}:{x.Message}"));

        Assert.True(source.Source == expected, $"the codec should emit what the emitter emits\n--- emitter ---\n{expected}\n--- codec ---\n{source.Source}");
        Assert.True(emitter.LastBlockLineMap.Count > 0, $"the workspace has blocks, so the emitter should map lines to them; source:\n{expected}");
        Assert.True(Map(source.BlockLineMap) == Map(emitter.LastBlockLineMap),
            $"line → block map: emitter [{Map(emitter.LastBlockLineMap)}], codec [{Map(source.BlockLineMap)}]");
        Assert.True(source.Diagnostics.Count > 0 && Diags(source.Diagnostics) == Diags(emitter.LastDiagnostics),
            $"diagnostics (line:block:message): emitter [{Diags(emitter.LastDiagnostics)}], codec [{Diags(source.Diagnostics)}]");
    }

    [Fact]
    public void An_empty_workspace_gives_an_empty_map()
    {
        var source = BlockCodecs.For(HdlLanguages.Vhdl)!.ToSource(null);
        Assert.True(source.BlockLineMap.Count == 0, $"no blocks, no lines to map; got {source.BlockLineMap.Count} entries");
    }
}
