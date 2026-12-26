using System.Text;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// A design that nests deeper than the stack of the thread that reads or runs it (a server's pool thread) ends with a clear error
/// at its line, never with a stack overflow that ends the whole process (.NET cannot catch one). No fixed limit on how VHDL is
/// written (rule 26): only the stack decides. These run on pool threads, as a web host runs a design.
/// </summary>
public sealed class DeepNestingTests
{
    private const string Head = "library ieee;\nuse ieee.std_logic_1164.all;\n\nentity top is\nend entity;\n\n";

    private static string NestedIfs(int depth)
    {
        var text = new StringBuilder(Head)
            .Append("architecture a of top is\n  signal s : integer := 0;\nbegin\n  process\n    variable v : integer := 0;\n  begin\n");
        for (int i = 0; i < depth; i++) text.Append("    if s = 0 then\n");
        text.Append("    v := 1;\n");
        for (int i = 0; i < depth; i++) text.Append("    end if;\n");
        return text.Append("    wait;\n  end process;\nend architecture;\n").ToString();
    }

    private static string Shown(Kmila.Shared.Services.Api.HeadlessRunResult? run, Exception? load) =>
        $"load error: {load?.Message ?? "none"}; engine error: {run?.EngineError ?? "none"}";

    private static async Task<(Kmila.Shared.Services.Api.HeadlessRunResult? Run, Exception? Load)> RunAsync(string vhdl)
    {
        try { return (await Task.Run(() => EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["x.vhd"] = vhdl }, "top", 10)), null); }
        catch (Exception e) when (e is not Xunit.Sdk.XunitException) { return (null, e); }
    }

    [Fact]
    public async Task Twenty_thousand_nested_ifs_stop_the_load_with_their_line()
    {
        var (run, load) = await RunAsync(NestedIfs(20000));
        string all = Shown(run, load);
        Assert.True(all.Contains("nested too deeply here", StringComparison.Ordinal),
            $"20000 nested ifs must stop the load with «nested too deeply here» (not end the process); got {all}");
        Assert.True(load is Interpreter.Engine.Models.ISourcePosition { Line: > 6 } || all.Contains("x.vhd:", StringComparison.Ordinal),
            $"the error must say the line where the stack ran out; got {all}");
    }

    [Fact]
    public async Task A_recursion_deeper_than_the_stack_is_a_run_time_error()
    {
        const string vhdl = Head + """
            architecture a of top is
              signal s : integer := 0;
              function f(x : integer) return integer is
              begin
                if x = 0 then return 0; else return f(x - 1) + 1; end if;
              end function;
            begin
              process
                variable v : integer := 0;
              begin
                v := f(100000);
                s <= v;
                wait;
              end process;
            end architecture;
            """;
        var (run, load) = await RunAsync(vhdl);
        string all = Shown(run, load);
        Assert.True(run?.EngineError is { } error && error.Contains("\"f\"", StringComparison.Ordinal)
                    && (error.Contains("use up the stack", StringComparison.Ordinal) || error.Contains("nested deeper than", StringComparison.Ordinal)),
            $"f(100000) must end the run with an error that names \"f\" and says the calls are too deep (not end the process); got {all}");
    }

    [Fact]
    public async Task A_line_of_twenty_thousand_parentheses_does_not_end_the_process()
    {
        string vhdl = Head + "architecture a of top is\n  signal s : integer := 0;\nbegin\n  process\n    variable v : integer := 0;\n  begin\n    v := "
            + new string('(', 20000) + "s" + new string(')', 20000) + ";\n    wait;\n  end process;\nend architecture;\n";
        var (run, load) = await RunAsync(vhdl);
        Assert.True(run is not null || load is not null, $"the tokenizer must split the line without recursion; {Shown(run, load)}");
    }
}
