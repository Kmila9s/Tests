using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// M20: a load reads each source file once, with or without sources the host carries; once it ended, a read of the same load sees
/// the file as it is then.
/// </summary>
public sealed class SourceReadsTests : IDisposable
{
    private const string Inverter = "entity inv is port (a : in bit; y : out bit); end entity;\narchitecture r of inv is begin y <= not a; end architecture;\n";
    private const string Top = "entity top is end entity;\narchitecture s of top is\n  signal a, y : bit;\nbegin\n  u : entity work.inv port map (a => a, y => y);\nend architecture;\n";
    private const string Carried = "package board is\n  constant n : integer := 1;\nend package;\n";

    private readonly string _folder = Directory.CreateTempSubdirectory("kmila-source-reads-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, string text)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    private DesignResult Load(string top, params ImplicitSource[] carried)
    {
        var result = new VhdlFrontend().LoadDesign(new DesignRequest
        {
            Files = [Write("inv.vhd", Inverter), Write("top.vhd", top)],
            Entry = "top",
            EntryIsExplicit = true,
            ImplicitSources = carried,
        });
        result.ThrowIfFailed();
        return result;
    }

    [Fact]
    public void A_load_reads_each_file_once()
    {
        var result = Load(Top);
        Assert.True(result.Load.Context.SourceReads == 2,
            $"two files (inv.vhd, top.vhd) are two reads; the load made {result.Load.Context.SourceReads}");
    }

    [Fact]
    public void A_load_with_a_source_the_host_carries_reads_each_file_once()
    {
        var unused = Load(Top, new ImplicitSource("board.vhd", Carried, "test board"));
        Assert.True(unused.Load.Context.SourceReads == 2,
            $"the project does not name board: two files are two reads; the load made {unused.Load.Context.SourceReads}");
        var used = Load("use work.board.all;\n" + Top, new ImplicitSource("board.vhd", Carried, "test board"));
        Assert.True(used.Load.Context.SourceReads == 3,
            $"the project uses board: its file is the third read; the load made {used.Load.Context.SourceReads}");
    }

    [Fact]
    public void After_the_load_an_edited_file_is_read_again()
    {
        var result = Load(Top);
        var edited = new VhdlFrontend().ParseFile(result.Load, Write("inv.vhd", Inverter.Replace("inv", "inv2", StringComparison.Ordinal)));
        Assert.True(edited.Units.Count == 1 && edited.Units[0].Name == "inv2",
            $"inv.vhd was edited after the load and now declares inv2; the parse gave [{string.Join(", ", edited.Units.Select(u => u.Name))}], error: {edited.Error?.Message ?? "none"}");
    }
}
