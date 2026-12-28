using System.Diagnostics;
using Kmila.Frontend;
using Kmila.Shared.Models.Practice;
using Kmila.Shared.Services.Practice;

namespace Kmila.Shared.Tests;

/// <summary>
/// 2026-12-25 (KmilaWeb's audit, the UI's queue): /practice grades with a time limit, and the limit stops the run itself.
/// Before, <c>PracticeEvaluator</c> cancelled only its wait for the history while the runner went on to the end, so a
/// design that runs for hours kept a server core busy after the page had given up.
/// </summary>
public class PracticeGradingLimitTests
{
    // A clock that toggles every femtosecond for an hour of simulated time: it would run far longer than the test.
    private const string Endless = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity endless is
          port (q : out std_logic);
        end entity;

        architecture rtl of endless is
        begin
          process
            variable v : std_logic := '0';
          begin
            v := not v;
            q <= v;
            wait for 1 fs;
          end process;
        end architecture;
        """;

    private static PracticeExercise Exercise() => new(
        Id: "grading-limit",
        Modality: PracticeModality.FromZero,
        Difficulty: PracticeDifficulty.Easy,
        Titles: new(), Summaries: new(), Statements: new(),
        Variants: HdlVariants<PracticeVariant>.FromIds(new Dictionary<string, PracticeVariant>
        {
            [HdlLanguages.Vhdl.Id] = new PracticeVariant(Starter: "", Solution: Endless),
        }),
        MatchKind: PracticeMatchKind.FinalValueOnly,
        OutputPortsToCompare: ["q"],
        SampleTimesNs: [],
        TestCases: [new PracticeTestCase("t1", new(), Visible: true, Inputs: [], Duration: TimeSpan.FromHours(1), SystemClockMhz: 100)]);

    [Fact]
    public async Task A_cancelled_grading_stops_its_run_and_ends_soon()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var clock = Stopwatch.StartNew();
        var grading = new PracticeEvaluator().GradeAsync(Exercise(), HdlLanguages.Vhdl, Endless, limit.Token);
        Exception? thrown = null;
        PracticeAttemptVerdict? verdict = null;
        try { verdict = await grading.WaitAsync(TimeSpan.FromSeconds(30)); }
        catch (Exception e) { thrown = e; }
        clock.Stop();
        Assert.True(thrown is OperationCanceledException,
            $"a grading cancelled after 1 s must end with OperationCanceledException once its run stopped; after {clock.Elapsed.TotalSeconds:F1} s it ended with {thrown?.GetType().Name ?? "no exception"}: {thrown?.Message}; verdict {verdict?.Kind}: {verdict?.BuildErrorMessage} {verdict?.BuildErrorDetail} {string.Join("; ", verdict?.TestResults.Select(t => $"{t.TestCaseId} {t.ErrorClass}") ?? [])}");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15),
            $"the run should stop within seconds of the cancellation; grading took {clock.Elapsed.TotalSeconds:F1} s");
    }

    // Agrees with the solution below for its first microsecond, then never ends.
    private const string EndlessLater = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity endless is
          port (q : out std_logic);
        end entity;

        architecture rtl of endless is
        begin
          process
            variable v : std_logic := '1';
          begin
            q <= '1';
            wait for 1 us;
            loop
              v := not v;
              q <= v;
              wait for 1 fs;
            end loop;
          end process;
        end architecture;
        """;

    private const string Constant = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity endless is
          port (q : out std_logic);
        end entity;

        architecture rtl of endless is
        begin
          q <= '1';
        end architecture;
        """;

    private static PracticeExercise TwoTests(string solution) => Exercise() with
    {
        Variants = HdlVariants<PracticeVariant>.FromIds(new Dictionary<string, PracticeVariant>
        {
            [HdlLanguages.Vhdl.Id] = new PracticeVariant(Starter: "", Solution: solution),
        }),
        TestCases =
        [
            new PracticeTestCase("short", new(), Visible: true, Inputs: [], Duration: TimeSpan.FromMicroseconds(0.1), SystemClockMhz: 100),
            new PracticeTestCase("hour", new(), Visible: true, Inputs: [], Duration: TimeSpan.FromHours(1), SystemClockMhz: 100),
        ],
    };

    private static string Shown(PracticeAttemptVerdict v) =>
        $"{v.Kind} in {v.TotalDurationMs} ms: {string.Join("; ", v.TestResults.Select(t => $"{t.TestCaseId} {(t.Passed ? "passed" : t.ErrorClass)}"))} {v.BuildErrorMessage} {v.BuildErrorDetail}";

    [Fact]
    public async Task A_grading_past_its_time_limit_keeps_what_it_graded_and_names_the_test_it_stopped_in()
    {
        var verdict = await new PracticeEvaluator().GradeAsync(TwoTests(Constant), HdlLanguages.Vhdl, EndlessLater,
            timeLimit: TimeSpan.FromSeconds(3)).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(verdict.Kind == PracticeVerdictKind.Timeout
                && verdict.TestResults is [{ TestCaseId: "short", Passed: true }, { TestCaseId: "hour", Passed: false, ErrorClass: PracticeEvaluator.TimeoutClass }],
            $"the attempt agrees with the solution in «short» and never ends in «hour», so a Timeout with «short passed; hour timeout» is expected; got {Shown(verdict)}");
    }

    [Fact]
    public async Task A_time_limit_spent_in_the_canonical_solution_does_not_blame_the_attempt()
    {
        var verdict = await new PracticeEvaluator().GradeAsync(TwoTests(EndlessLater), HdlLanguages.Vhdl, Constant,
            timeLimit: TimeSpan.FromSeconds(3)).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(verdict.Kind == PracticeVerdictKind.Timeout
                && verdict.TestResults is [{ TestCaseId: "short", Passed: true }, { TestCaseId: "hour", Passed: false, ErrorClass: PracticeEvaluator.ExpectedTimeoutClass }],
            $"the solution never ends in «hour», so a Timeout with «short passed; hour expected-timeout» is expected; got {Shown(verdict)}");
    }
}
