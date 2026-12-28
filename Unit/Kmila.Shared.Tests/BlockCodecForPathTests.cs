using Kmila.Frontend;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-E2: only an HDL source whose language has a block codec opens in the Blocks view. Any other project file (a
/// Visual canvas, Markdown, JSON, a block sidecar, an elaborated copy) has none: the editor's Blocks view would
/// rewrite it as HDL.
/// </summary>
public class BlockCodecForPathTests
{
    [Theory]
    [InlineData("counter.vhd")]
    [InlineData("rtl/counter.VHDL")]
    [InlineData("counter_tb.vhd")]
    public void A_vhdl_source_has_the_vhdl_codec(string path)
    {
        var codec = BlockCodecs.ForPath(path);
        Assert.True(codec is not null && codec.Language == HdlLanguages.Vhdl,
            $"{path} is a VHDL source: BlockCodecs.ForPath should give the VHDL codec; got {(codec is null ? "none" : codec.Language.Id)}");
    }

    [Theory]
    [InlineData("contador_9999.kviz")]
    [InlineData("README.md")]
    [InlineData(".kmila-layout.json")]
    [InlineData("notes.txt")]
    [InlineData("counter.bvhdl")]
    [InlineData("top.sv")]
    [InlineData("_elaborated_counter.vhd")]
    [InlineData("")]
    [InlineData(null)]
    public void Any_other_file_has_no_codec(string? path)
    {
        var codec = BlockCodecs.ForPath(path);
        Assert.True(codec is null,
            $"«{path ?? "null"}» is not an HDL source with blocks: BlockCodecs.ForPath should give none (the Blocks view would rewrite it as HDL); got {codec?.Language.Id}");
    }
}
