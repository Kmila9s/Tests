using Interpreter.Vhdl.Models;

namespace Kmila.Shared.Tests.Engine;

/// <summary>Runs alone: the confinement is a process-wide switch, and no other run may see it on.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TextioConfinedCollection
{
    public const string Name = "textio confined (process-wide switch)";
}

/// <summary>
/// A host that runs designs it does not trust (the public web site) sets <see cref="TextioFiles.ConfinedSwitch"/>: a design
/// then reads only files of its project by a relative name, or files its run wrote, writes to a folder of its own run, and a
/// refusal never says whether the file exists nor where the folder is. Off, files open as before (as GHDL).
/// </summary>
[Collection(TextioConfinedCollection.Name)]
public sealed class TextioConfinedTests
{
    private const string Refused = "here a design reads only the files of its project";

    private static string Reader(string name) => $$"""
        library ieee; use ieee.std_logic_1164.all; use std.textio.all;
        entity tb is end entity;
        architecture a of tb is
        begin
          process
            file f : text open read_mode is "{{name}}";
            variable l : line;
            variable ch : character;
          begin
            readline(f, l);
            read(l, ch);
            report "first=" & integer'image(character'pos(ch));
            wait;
          end process;
        end architecture;
        """;

    private const string WriterReader = """
        library ieee; use ieee.std_logic_1164.all; use std.textio.all;
        entity tb is end entity;
        architecture a of tb is
        begin
          process
            file w : text;
            file r : text;
            variable l : line;
            variable ch : character;
          begin
            file_open(w, "out.txt", write_mode);
            write(l, string'("Z"));
            writeline(w, l);
            file_close(w);
            file_open(r, "out.txt", read_mode);
            readline(r, l);
            read(l, ch);
            report "first=" & integer'image(character'pos(ch));
            wait;
          end process;
        end architecture;
        """;

    private static async Task<Kmila.Shared.Services.Api.HeadlessRunResult> RunAsync(string vhdl, bool confined, params (string Name, string Text)[] extra)
    {
        var files = new Dictionary<string, string> { ["tb.vhd"] = vhdl };
        foreach (var (name, text) in extra) files[name] = text;
        AppContext.SetSwitch(TextioFiles.ConfinedSwitch, confined);
        try { return await EngineHarness.RunFilesAsync(files, "tb", 10); }
        finally { AppContext.SetSwitch(TextioFiles.ConfinedSwitch, false); }
    }

    private static string Shown(Kmila.Shared.Services.Api.HeadlessRunResult run) =>
        $"error: {run.EngineError ?? "none"}\nlog:\n  {string.Join("\n  ", run.Log)}";

    [Theory]
    [InlineData("/etc/hosts")]
    [InlineData("../outside.txt")]
    [InlineData("sub/../../outside.txt")]
    [InlineData("missing.txt")]
    public async Task Confined_a_name_outside_the_project_or_missing_is_refused_without_saying_why(string name)
    {
        var run = await RunAsync(Reader(name), confined: true);
        string all = Shown(run);
        Assert.True(all.Contains(Refused, StringComparison.Ordinal),
            $"confined, opening \"{name}\" must be refused with «{Refused}…»; got:\n{all}");
        Assert.True(!all.Contains("looked for", StringComparison.Ordinal) && !all.Contains(Path.GetTempPath(), StringComparison.Ordinal),
            $"confined, the refusal must not show where Kmila looked nor the server's folders; got:\n{all}");
    }

    [Fact]
    public async Task Confined_a_file_of_the_project_is_read()
    {
        var run = await RunAsync(Reader("data/in.txt"), confined: true, ("data/in.txt", "A\n"));
        Assert.True(run.EngineError is null && run.Log.Any(l => l.Contains("first=65", StringComparison.Ordinal)),
            $"confined, data/in.txt of the project must be read (first character 'A' = 65); {Shown(run)}");
    }

    [Fact]
    public async Task Confined_a_run_reads_what_it_wrote_in_a_folder_of_its_own()
    {
        var run = await RunAsync(WriterReader, confined: true);
        Assert.True(run.EngineError is null && run.Log.Any(l => l.Contains("first=90", StringComparison.Ordinal)),
            $"confined, the run must read back out.txt it wrote ('Z' = 90); {Shown(run)}");
        Assert.True(run.Log.Any(l => l.Contains("written to a folder of this run", StringComparison.Ordinal))
                    && !run.Log.Any(l => l.Contains(TextioFiles.OutputDirectory, StringComparison.Ordinal)),
            $"confined, the run must write to its own folder and not name it; {Shown(run)}");
    }

    [Fact]
    public async Task Not_confined_a_name_outside_the_project_still_opens_as_in_GHDL()
    {
        string outside = Path.Combine(Path.GetTempPath(), $"kmila-textio-open-{Guid.NewGuid():N}.txt");
        File.WriteAllText(outside, "B\n");
        try
        {
            var run = await RunAsync(Reader(outside.Replace('\\', '/')), confined: false);
            Assert.True(run.EngineError is null && run.Log.Any(l => l.Contains("first=66", StringComparison.Ordinal)),
                $"not confined (CLI, desktop), an absolute name opens as GHDL opens it ('B' = 66); {Shown(run)}");
        }
        finally { File.Delete(outside); }
    }
}
