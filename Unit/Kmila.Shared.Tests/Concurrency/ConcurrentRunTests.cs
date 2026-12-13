using Kmila.Shared.Services.Api;
using Kmila.TestKit;

namespace Kmila.Shared.Tests.Concurrency;

/// <summary>
/// v3.2.7 C7d: loads and runs share nothing (each load has its own <c>DesignContext</c>, each run its own
/// store), so they run at once with no lock. Every run in parallel gives the same VCD as the same run alone.
/// The bench and the fixtures prove it over their cases with <c>SimulatorBench trace --parallel</c>; these
/// tests prove it where it is most likely to break: designs with the same names and other bodies, and one
/// simulator shared by concurrent requests, as <c>kmila serve</c> shares it.
/// </summary>
public class ConcurrentRunTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("kmila-concurrency-").FullName;
    private readonly SandboxProjectStore _store;
    private readonly HeadlessSimulator _sim;

    public ConcurrentRunTests()
    {
        _store = new SandboxProjectStore(_root);
        _sim = new HeadlessSimulator(_store);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// A package function <c>step</c>, an entity <c>acc</c> that adds it on each clock edge and a testbench
    /// <c>tb</c>: every variant has the same names, only the body of <c>step</c> (and so the waveform) differs.
    /// </summary>
    private static string Design(int increment) => $$"""
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;

        package steps is
          function step(v : unsigned) return unsigned;
        end package;

        package body steps is
          function step(v : unsigned) return unsigned is
          begin
            return v + {{increment}};
          end function;
        end package body;

        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        use work.steps.all;

        entity acc is
          port (clk : in std_logic; q : out unsigned(7 downto 0));
        end entity;

        architecture rtl of acc is
          signal r : unsigned(7 downto 0) := (others => '0');
        begin
          process (clk)
          begin
            if rising_edge(clk) then
              r <= step(r);
            end if;
          end process;
          q <= r;
        end architecture;

        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;

        entity tb is
        end entity;

        architecture sim of tb is
          signal clk : std_logic := '0';
          signal q : unsigned(7 downto 0);
        begin
          clk <= not clk after 5 ns;
          dut : entity work.acc port map (clk => clk, q => q);
        end architecture;
        """;

    /// <summary>
    /// Simulates <paramref name="increment"/>'s design for <paramref name="durationNs"/> in a project of its own: its VCD
    /// without the <c>$date</c> block, the only part that changes between identical runs.
    /// </summary>
    private async Task<string> RunAsync(int increment, int durationNs)
    {
        var project = _store.Create(null, retain: false);
        try
        {
            project.WriteFile("design.vhdl", Design(increment));
            var response = await _sim.RunAsync(new SimulateRequest
            {
                ProjectId = project.Id, EntryPoint = "tb", Duration = durationNs, Strict = true,
            });
            Assert.True(response.Error is null,
                $"the design with step +{increment} ({durationNs} ns) must simulate; error: {response.Error}");
            return GoldenHashes.WithoutDate(response.Vcd);
        }
        finally { _store.Delete(project.Id); }
    }

    /// <summary>
    /// A long run while other loads analyse and run, in a loop, designs with the same entity, package and
    /// function names but another body of <c>step</c>: the long run's VCD is the one it gives alone, and so is
    /// each other run's (no name, registry or cache leaks from one load into another).
    /// </summary>
    [Fact]
    public async Task A_long_run_gives_its_own_waveform_while_designs_with_the_same_names_load_beside_it()
    {
        const int LongNs = 50_000, ShortNs = 400;
        string alone = await RunAsync(1, LongNs);
        var aloneShort = new Dictionary<int, string>();
        foreach (int inc in new[] { 2, 3, 5 }) aloneShort[inc] = await RunAsync(inc, ShortNs);

        var longRun = Task.Run(() => RunAsync(1, LongNs));
        var others = Enumerable.Range(0, Math.Max(2, Environment.ProcessorCount - 1)).Select(worker => Task.Run(async () =>
        {
            var wrong = new List<string>();
            int runs = 0;
            // At least a few runs each, and keep loading while the long run lasts.
            while (runs < 3 || !longRun.IsCompleted)
            {
                int inc = new[] { 2, 3, 5 }[(worker + runs) % 3];
                if (await RunAsync(inc, ShortNs) != aloneShort[inc]) wrong.Add($"worker {worker}, run {runs}: step +{inc}");
                runs++;
            }
            return (runs, wrong);
        })).ToList();

        string beside = await longRun;
        var results = await Task.WhenAll(others);
        Assert.True(beside == alone,
            $"the {LongNs} ns run of step +1 gave another VCD while {results.Sum(r => r.runs)} other loads with the same names ran " +
            $"({alone.Length} characters alone, {beside.Length} beside them; first difference at {FirstDifference(alone, beside)})");
        var wrongRuns = results.SelectMany(r => r.wrong).ToList();
        Assert.True(wrongRuns.Count == 0,
            $"{wrongRuns.Count} of {results.Sum(r => r.runs)} short runs beside the long one gave another VCD than alone: {string.Join("; ", wrongRuns.Take(10))}");
    }

    /// <summary>
    /// One <see cref="HeadlessSimulator"/> and one store serve every request, as in <c>kmila serve</c>
    /// (<c>ApiHost</c> handles each request on its own task): requests at once give what they give one by one.
    /// </summary>
    [Fact]
    public async Task Concurrent_requests_to_one_simulator_give_what_they_give_one_by_one()
    {
        int[] increments = [.. Enumerable.Range(1, Math.Max(4, Environment.ProcessorCount * 2)).Select(i => i % 7 + 1)];
        var serial = new List<string>();
        foreach (int inc in increments) serial.Add(await RunAsync(inc, 1_000));

        var concurrent = await Task.WhenAll(increments.Select(inc => Task.Run(() => RunAsync(inc, 1_000))));

        var different = increments.Select((inc, i) => (inc, i)).Where(x => concurrent[x.i] != serial[x.i])
            .Select(x => $"request {x.i} (step +{x.inc}): first difference at {FirstDifference(serial[x.i], concurrent[x.i])}").ToList();
        Assert.True(different.Count == 0,
            $"{different.Count} of {increments.Length} concurrent requests gave another VCD than one by one: {string.Join("; ", different)}");
    }

    /// <summary>Where two texts first differ: the character index and a few characters of each, for the message.</summary>
    private static string FirstDifference(string expected, string actual)
    {
        int i = 0;
        while (i < expected.Length && i < actual.Length && expected[i] == actual[i]) i++;
        static string Around(string s, int at) => s.Length <= at ? "<end>" : s.Substring(at, Math.Min(40, s.Length - at)).ReplaceLineEndings("⏎");
        return i == expected.Length && i == actual.Length ? "none" : $"character {i}: expected \"{Around(expected, i)}\", got \"{Around(actual, i)}\"";
    }
}
