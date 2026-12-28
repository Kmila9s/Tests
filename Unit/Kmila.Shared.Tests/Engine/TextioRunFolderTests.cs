namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// Two runs at the same time that write a file of the same name (two tabs, two <c>kmila sim</c>, a test suite) each read back what
/// they wrote: a run writes to a folder of its own. Before, all of them shared one and emptied each other's file.
/// </summary>
public sealed class TextioRunFolderTests
{
    private const int Lines = 200;

    // Writes its own number on every line, reads the file back and counts the lines that hold it.
    private static string Design(int id) => $$"""
        library ieee; use ieee.std_logic_1164.all; use std.textio.all;
        entity tb is end entity;
        architecture a of tb is
        begin
          process
            file w : text;
            file r : text;
            variable l : line;
            variable v, good : integer := 0;
          begin
            file_open(w, "same_name.txt", write_mode);
            for i in 1 to {{Lines}} loop
              write(l, integer'({{id}}));
              writeline(w, l);
            end loop;
            file_close(w);
            file_open(r, "same_name.txt", read_mode);
            while not endfile(r) loop
              readline(r, l);
              read(l, v);
              if v = {{id}} then good := good + 1; end if;
            end loop;
            report "good=" & integer'image(good);
            wait;
          end process;
        end architecture;
        """;

    [Fact]
    public async Task Runs_at_the_same_time_do_not_share_the_file_they_write()
    {
        var runs = await Task.WhenAll(Enumerable.Range(1, 8).Select(id => Task.Run(() =>
            EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["tb.vhd"] = Design(id) }, "tb", 10))));
        var wrong = runs.Select((run, i) => (Id: i + 1, run))
            .Where(r => r.run.EngineError is not null || !r.run.Log.Any(l => l.Contains($"good={Lines}", StringComparison.Ordinal)))
            .Select(r => $"run {r.Id}: error {r.run.EngineError ?? "none"}; {string.Join(" | ", r.run.Log.Where(l => l.Contains("good=", StringComparison.Ordinal)))}")
            .ToList();
        Assert.True(wrong.Count == 0,
            $"each of the 8 runs must read back its own {Lines} lines of same_name.txt; {wrong.Count} did not:\n  {string.Join("\n  ", wrong)}");
    }
}
