using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// v3.3.3 N6: the top of a design whose entry was inferred (from the file's name) is the unit no other instantiates, as GHDL's
/// <c>--find-top</c> finds it; a leaf written before its top was taken before. With several such units GHDL finds none
/// («no top entity found»): Kmila runs the first and its warning names them all (repro <c>v333/n6_3_raices</c>).
/// </summary>
public sealed class InferredTopTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("kmila-top-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
    }

    private const string Leaf = "library ieee;\nuse ieee.std_logic_1164.all;\nentity leaf is\n  port (a : in std_logic; y : out std_logic);\nend entity;\n" +
                                "architecture rtl of leaf is\nbegin\n  y <= not a;\nend architecture;\n\n";

    private static string Top(string name) =>
        $"library ieee;\nuse ieee.std_logic_1164.all;\nentity {name} is\nend entity;\narchitecture sim of {name} is\n  signal a, y : std_logic := '0';\n" +
        "begin\n  u : entity work.leaf port map (a => a, y => y);\n  a <= not a after 5 ns;\nend architecture;\n\n";

    private DesignResult Load(string file, string text)
    {
        string path = Path.Combine(_dir, file);
        File.WriteAllText(path, text);
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest
        {
            Files = [path], Entry = Path.GetFileNameWithoutExtension(file), EntryIsExplicit = false, Elaborate = true,
        });
        Assert.True(design.Error is null, $"{file} must load: {design.Error?.Message}");
        return design;
    }

    [Fact]
    public void A_leaf_written_before_its_top_is_not_the_top()
    {
        var design = Load("leaf_first.vhd", Leaf + Top("top"));
        Assert.True(design.Top?.Name == "top",
            $"leaf_first.vhd declares leaf, then top (which instantiates leaf): GHDL's --find-top gives top; Kmila took \"{design.Top?.Name}\"");
    }

    [Fact]
    public void Several_tops_run_the_first_and_the_warning_names_them_all()
    {
        var design = Load("both.vhd", Leaf + Top("top") + Top("top2"));
        var warning = design.Diagnostics.FirstOrDefault(d => d.Code == "ENTRY-NOT-FOUND");
        Assert.True(design.Top?.Name == "top" && warning is not null && warning.Message.Contains("(top, top2)", StringComparison.Ordinal)
                    && warning.Message.Contains("ghdl --find-top", StringComparison.Ordinal),
            "both.vhd has two units no other instantiates (top, top2), where GHDL finds no top: Kmila runs top and its warning names both; " +
            $"top: \"{design.Top?.Name}\", warning: {warning?.Message ?? "none"}");
    }
}
