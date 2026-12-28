using Kmila.Frontend;
using Kmila.Shared.Models.Practice;
using Kmila.Shared.Services.Practice;

namespace Kmila.Shared.Tests;

/// <summary>
/// User decision 2026-12-13 (handoff «Pendientes», UI2-B): an enumerated output is graded by its
/// literal. Before, <c>PracticeEvaluator</c> compared only the chart number, which is null for an
/// enumeration, so any state passed.
/// </summary>
public class PracticeEnumGradingTests
{
    private static string Design(string finalState) => $$"""
        library ieee;
        use ieee.std_logic_1164.all;

        package states_pkg is
          type state_t is (idle, run, done);
        end package;

        library ieee;
        use ieee.std_logic_1164.all;
        use work.states_pkg.all;

        entity enum_out is
          port (state : out state_t);
        end entity;

        architecture rtl of enum_out is
        begin
          process
          begin
            state <= idle;
            wait for 5 ns;
            state <= {{finalState}};
            wait;
          end process;
        end architecture;
        """;

    private static PracticeExercise Exercise() => new(
        Id: "enum-grading",
        Modality: PracticeModality.FromZero,
        Difficulty: PracticeDifficulty.Easy,
        Titles: new(), Summaries: new(), Statements: new(),
        Variants: HdlVariants<PracticeVariant>.FromIds(new Dictionary<string, PracticeVariant>
        {
            [HdlLanguages.Vhdl.Id] = new PracticeVariant(Starter: "", Solution: Design("done")),
        }),
        MatchKind: PracticeMatchKind.FinalValueOnly,
        OutputPortsToCompare: ["state"],
        SampleTimesNs: [],
        TestCases: [new PracticeTestCase("t1", new(), Visible: true, Inputs: [], Duration: TimeSpan.FromMicroseconds(0.1), SystemClockMhz: 100)]);

    [Fact]
    public async Task The_solution_itself_is_solved()
    {
        var verdict = await new PracticeEvaluator().GradeAsync(Exercise(), HdlLanguages.Vhdl, Design("done"));
        Assert.True(verdict.Kind == PracticeVerdictKind.Solved,
            $"the reference solution should grade Solved; got {verdict.Kind}, build error '{verdict.BuildErrorMessage}', " +
            $"tests: {string.Join("; ", verdict.TestResults.Select(r => $"{r.TestCaseId} {r.ErrorClass} {r.FirstMismatchSignal} exp={r.ExpectedAtMismatch} act={r.ActualAtMismatch}"))}");
    }

    [Fact]
    public async Task Another_literal_is_a_wrong_answer_that_names_both_literals()
    {
        var verdict = await new PracticeEvaluator().GradeAsync(Exercise(), HdlLanguages.Vhdl, Design("run"));
        var result = Assert.Single(verdict.TestResults);
        Assert.True(verdict.Kind == PracticeVerdictKind.WrongAnswer,
            $"ending in 'run' instead of 'done' should be a wrong answer; got {verdict.Kind} ({result.ErrorClass}, build '{verdict.BuildErrorMessage}')");
        Assert.True(result.FirstMismatchSignal == "state" && string.Equals(result.ExpectedAtMismatch, "done", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(result.ActualAtMismatch, "run", StringComparison.OrdinalIgnoreCase),
            $"the mismatch should read state: expected 'done', got 'run'; it reads {result.FirstMismatchSignal}: expected '{result.ExpectedAtMismatch}', got '{result.ActualAtMismatch}'");
    }
}
