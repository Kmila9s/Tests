using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Kmila.Shared.Services.Api;
using Parser.Models;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// A load ends at its host's limits whatever the text: every regular expression that reads a design runs under
/// <see cref="RegexLimits"/> and a text none can read in time is a clear error; an elaboration whose copies multiply at each level
/// stops at the run's wall-clock limit and says so; an actual with a long run of spaces still loads (linear, not cut).
/// </summary>
public sealed class LoadLimitsTests
{
    private static readonly Assembly[] TextReaders =
    [
        typeof(Interpreter.Vhdl.Analysis.SourceElaborator).Assembly,
        typeof(ParserException).Assembly,
        typeof(Kmila.Frontend.VhdlFrontend).Assembly,
    ];

    // Runs of one token, the texts on which a backtracking pattern turns quadratic (each start scans the whole run).
    private static readonly string[] Runs =
    [
        "a", " ", "\n", "a ", "a(", "(", "a,", "a.", "--", "\"", "'", "a:", "a :", "is ", "end ", "package a is\n",
        "subtype a is signed(", "entity a is ", "port(", "a <= ", "0", "a+", "\t", "a\n", "16#", ":=", "=>", " to ",
        "for a in ", "generate ", "begin ", "use a.", "library a;", "component a is ", "type a is ", "when ", "a'", "_", "a(0)",
    ];

    [Fact]
    public void Every_regex_that_reads_a_design_stays_linear_or_has_the_load_time_limit()
    {
        var quadratic = new List<string>();
        int count = 0, limited = 0;
        foreach (var (name, regex) in TextPatterns())
        {
            count++;
            if (regex.MatchTimeout == RegexLimits.Timeout) { limited++; continue; }
            Assert.True(regex.MatchTimeout == Regex.InfiniteMatchTimeout,
                $"{name} has its own time limit {regex.MatchTimeout}: use RegexLimits.Timeout (one limit, one message)");
            foreach (var run in Runs)
            {
                double small = Time(regex, run, 8_000), large = Time(regex, run, 32_000);
                // Four times the text: about four times the time when linear, sixteen when quadratic.
                if (large > 150 && large > 8 * small)
                {
                    quadratic.Add($"{name}: {small:F0} ms on 8000 characters of \"{run.Replace("\n", "\\n")}\", {large:F0} ms on 32000 (/{regex}/)");
                    break;
                }
            }
        }
        Assert.True(count > 50, $"the scan should find the engine's text patterns (found {count}); did the assemblies move?");
        Assert.True(quadratic.Count == 0,
            $"{quadratic.Count} of the {count - limited} regular expressions without RegexLimits.Timeout turn super-linear on a run of one " +
            "token, so a crafted text can hang a load past its host's limit: make the pattern linear, or give it RegexLimits.Timeout " +
            "(off the hot paths, where the clock checks cost):\n  " + string.Join("\n  ", quadratic));
    }

    /// <summary>The regular expressions the engine's fields and generated methods hold, by their full name.</summary>
    private static IEnumerable<(string Name, Regex Regex)> TextPatterns()
    {
        const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var type in TextReaders.SelectMany(a => a.GetTypes()))
        {
            foreach (var field in type.GetFields(all).Where(f => f.FieldType == typeof(Regex) && !f.Name.Contains('<')))
                if (field.GetValue(null) is Regex regex) yield return ($"{type.FullName}.{field.Name}", regex);
            foreach (var method in type.GetMethods(all).Where(m => m.ReturnType == typeof(Regex) && m.GetParameters().Length == 0))
                if (method.Invoke(null, null) is Regex regex) yield return ($"{type.FullName}.{method.Name}()", regex);
        }
    }

    /// <summary>The best of two runs, in milliseconds, of every match of <paramref name="regex"/> on <paramref name="length"/> characters of <paramref name="run"/> followed by one that ends no token.</summary>
    private static double Time(Regex regex, string run, int length)
    {
        string text = string.Concat(Enumerable.Repeat(run, Math.Max(1, length / run.Length))) + "!";
        double best = double.MaxValue;
        for (int i = 0; i < 2; i++)
        {
            var clock = Stopwatch.StartNew();
            for (var m = regex.Match(text); m.Success; m = m.NextMatch()) { }
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    [Fact]
    public async Task A_text_no_scan_can_read_in_time_is_a_clear_error_within_seconds()
    {
        // Fifteen thousand component headers with no end: a declaration scan backtracks over all of them for each one (tens
        // of seconds before RegexLimits).
        string design = "entity top is end;\narchitecture a of top is\n" + string.Concat(Enumerable.Repeat("component a is\n", 15000)) +
                        "signal s : bit;\nbegin\n  s <= not s after 1 ns;\nend;\n";
        var (error, elapsed) = await LoadFailure("regex-limit", design, wallMs: 60_000);
        Assert.True(error.Contains("Kmila stopped reading the design's text", StringComparison.Ordinal),
            $"the load must end with RegexLimits' message; got: {error}");
        Assert.True(elapsed < TimeSpan.FromSeconds(20), $"the time limit must end the load within seconds; it took {elapsed.TotalSeconds:F1} s ({error})");
    }

    [Fact]
    public async Task An_elaboration_that_multiplies_its_copies_stops_at_the_wall_clock_limit()
    {
        // Each of 22 levels instantiates the next twice: four million copies, every level well under the nesting cap.
        const int depth = 22;
        var text = new System.Text.StringBuilder();
        text.Append(System.Globalization.CultureInfo.InvariantCulture,
            $"entity l{depth} is end;\narchitecture a of l{depth} is signal q : bit; begin q <= not q after 1 ns; end;\n");
        for (int i = depth - 1; i >= 0; i--)
            text.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"entity l{i} is end;\narchitecture a of l{i} is signal q : bit;\nbegin\n  u1 : entity work.l{i + 1};\n  u2 : entity work.l{i + 1};\nend;\n");
        text.Append("entity top is end;\narchitecture a of top is signal t : bit; begin t <= not t after 1 ns; u : entity work.l0; end;\n");
        var (failure, elapsed) = await LoadException("copies-limit", text.ToString(), wallMs: 2000);
        var stop = Assert.IsType<LoadWallTimeoutException>(failure);
        Assert.True(stop.LimitMs == 2000 && stop.Stage == Kmila.Frontend.LoadStage.Elaborate,
            $"the stop must name the 2000 ms limit and the elaborate stage; got {stop.LimitMs} ms at {stop.Stage?.ToString() ?? "no stage"}: {stop.Message}");
        Assert.True(stop.Message.Contains("did not finish loading within the run's wall-clock limit of 2000 ms", StringComparison.Ordinal),
            $"the message must say which limit ran out; got: {stop.Message}");
        Assert.True(elapsed < TimeSpan.FromSeconds(20), $"a 2 s limit must end the elaboration within seconds; it took {elapsed.TotalSeconds:F1} s ({stop.Message})");
    }

    [Fact]
    public async Task A_generate_of_millions_of_copies_stops_at_the_wall_clock_limit_while_parsing()
    {
        const string design = """
            entity top is end;
            architecture a of top is
              signal s : integer := 0;
            begin
              g : for i in 0 to 30000000 generate
                s <= 1;
              end generate;
            end;
            """;
        var (failure, elapsed) = await LoadException("generate-limit", design, wallMs: 2000);
        var stop = Assert.IsType<LoadWallTimeoutException>(failure);
        Assert.True(stop.Stage == Kmila.Frontend.LoadStage.Parse,
            $"the generate unrolls while parsing, so the stop must name the parse stage; got {stop.Stage?.ToString() ?? "no stage"}: {stop.Message}");
        Assert.True(elapsed < TimeSpan.FromSeconds(20), $"a 2 s limit must end the unrolling within seconds; it took {elapsed.TotalSeconds:F1} s");
    }

    [Fact]
    public async Task An_actual_with_a_long_run_of_spaces_loads_and_runs()
    {
        string design = """
            entity child is port (p : in bit); end;
            architecture a of child is signal q : bit; begin q <= p; end;
            entity top is end;
            architecture a of top is
              signal s, t : bit;
            begin
              s <= not s after 1 ns;
              t <= '1';
              u : entity work.child port map (p => s
            """ + new string(' ', 20000) + "and t);\nend;\n";
        var store = new SandboxProjectStore();
        var project = store.Create("long-actual", retain: false);
        try
        {
            project.WriteFile("top.vhd", design);
            var clock = Stopwatch.StartNew();
            var run = await HeadlessSimulator.RunProjectAsync(project.Path, new HeadlessRunOptions
            {
                EntryPoint = "top", EntryIsExplicit = true, TotalNs = 4, WallTimeoutMs = 60_000,
            });
            clock.Stop();
            Assert.True(run.EngineError is null, $"the design is valid VHDL and must run; engine error: {run.EngineError}");
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20),
                $"an actual with 20000 spaces must load in linear time; it took {clock.Elapsed.TotalSeconds:F1} s");
        }
        finally { store.Delete(project.Id); }
    }

    /// <summary>The message a load of <paramref name="design"/> fails with, and how long it took to fail.</summary>
    private static async Task<(string Error, TimeSpan Elapsed)> LoadFailure(string name, string design, int wallMs)
    {
        var (failure, elapsed) = await LoadException(name, design, wallMs);
        return (failure is null ? "no failure: the load succeeded"
                : failure is Kmila.Frontend.DesignLoadException { InnerException: { } inner } ? inner.Message : failure.Message, elapsed);
    }

    /// <summary>What a run of <paramref name="design"/> throws (null when it loads), and how long it took.</summary>
    private static async Task<(Exception? Failure, TimeSpan Elapsed)> LoadException(string name, string design, int wallMs)
    {
        var store = new SandboxProjectStore();
        var project = store.Create(name, retain: false);
        try
        {
            project.WriteFile("top.vhd", design);
            var clock = Stopwatch.StartNew();
            try
            {
                await HeadlessSimulator.RunProjectAsync(project.Path, new HeadlessRunOptions
                {
                    EntryPoint = "top", EntryIsExplicit = true, TotalNs = 4, WallTimeoutMs = wallMs,
                });
                return (null, clock.Elapsed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return (ex, clock.Elapsed);
            }
        }
        finally { store.Delete(project.Id); }
    }
}
