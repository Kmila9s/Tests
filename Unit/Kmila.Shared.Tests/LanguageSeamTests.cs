using Kmila.Frontend;
using Kmila.Shared.Services;
using Kmila.TestKit.Reference;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.2.8 R: the per-language seams the tools reach through a registry instead of naming a VHDL class — the block
/// codec (<see cref="BlockCodecs"/>), the reference synthesis (<see cref="ReferenceSimulators.SynthesizerFor"/>) and
/// the front-end's load counters (<see cref="IHdlFrontend.LoadCounters"/>). VHDL is the only language with each one
/// today; a second language registers its own.
/// </summary>
public class LanguageSeamTests
{
    private const string Source = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity seam_and is
          port (a, b : in std_logic; y : out std_logic);
        end entity;
        architecture rtl of seam_and is
        begin
          y <= a and b;
        end architecture;
        """;

    [Fact]
    public void The_vhdl_block_codec_gives_what_the_builder_and_the_emitter_give()
    {
        var codec = BlockCodecs.For(HdlLanguages.Vhdl);
        Assert.True(codec is not null && codec.Language == HdlLanguages.Vhdl,
            $"VHDL should have a block codec in BlockCodecs; got {(codec is null ? "none" : codec.Language.Id)}");

        // Block ids are fresh GUIDs on every build, so the JSON is compared through what it emits.
        var builder = new VhdlBlockBuilder();
        var emitter = new VhdlBlockEmitter();
        string expected = emitter.Emit(builder.Build(Source));
        var blocks = codec.ToBlocks(Source);
        var source = codec.ToSource(blocks.WorkspaceJson);
        Assert.True(blocks.RawCount == builder.LastRawCount && source.Source == expected && source.Diagnostics.Count == emitter.LastDiagnostics.Count,
            $"the codec's round trip should be VhdlBlockBuilder + VhdlBlockEmitter's: raw blocks {builder.LastRawCount} vs {blocks.RawCount}, " +
            $"diagnostics {emitter.LastDiagnostics.Count} vs {source.Diagnostics.Count}\n--- expected ---\n{expected}\n--- codec ---\n{source.Source}");
        Assert.True(codec.ToolboxJson == VhdlBlockEmitter.ToolboxJson, "the VHDL codec's toolbox should be VhdlBlockEmitter.ToolboxJson");
    }

    [Fact]
    public void The_reference_synthesis_of_vhdl_is_ghdl()
    {
        var synth = ReferenceSimulators.SynthesizerFor(HdlLanguages.Vhdl);
        Assert.True(synth is GhdlReferenceSimulator { ToolName: "ghdl" },
            $"VHDL's reference synthesis should be GHDL (tool name \"ghdl\", the oracle table's n/a:ghdl rows); got {synth?.GetType().Name ?? "none"} \"{synth?.ToolName}\"");
    }

    [Fact]
    public void Load_counters_are_absent_unless_the_parse_profile_is_enabled()
    {
        var design = TestDesigns.LoadTop(Source, "seam_and");
        string? counters = Frontends.For(design).LoadCounters(design);
        Assert.True(Parser.Services.ParseProfile.Enabled || counters is null,
            $"with ParseProfile off the front-end should report no load counters; got \"{counters}\"");
    }
}
