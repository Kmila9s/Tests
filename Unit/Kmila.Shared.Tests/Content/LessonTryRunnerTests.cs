using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests.Content;

/// <summary>
/// «Try it» in a lesson (UI1-G): the shipped samples simulate with their own stimulus and give
/// waves; broken code and a broken stimulus come back with the reason, never as an empty panel.
/// </summary>
public class LessonTryRunnerTests
{
    private static async Task<(LessonSampleSource Source, LessonSampleConfig? Config)> SampleOf(string moduleId, string lessonId)
    {
        var pair = await ContentRoot.Lessons.GetLessonAsync(moduleId, lessonId);
        Assert.True(pair is not null, $"lesson {moduleId}/{lessonId} is not in wwwroot/Learn/manifest.json");
        var sample = pair!.Value.Lesson.Sample;
        Assert.True(sample?.ByLanguage.Preferred is not null, $"lesson {moduleId}/{lessonId} has no sample");
        return (sample!.ByLanguage.Preferred!.Value.Payload, sample.Config);
    }

    [Theory]
    [InlineData("combinational", "03-full-adder")]
    [InlineData("sequential", "02-d-ff")]
    public async Task A_shipped_sample_simulates_with_its_stimulus(string moduleId, string lessonId)
    {
        var (source, config) = await SampleOf(moduleId, lessonId);
        var result = await LessonTryRunner.RunAsync(source.FileName, source.Content, config, NullLogger.Instance);

        Assert.True(result.Failure == LessonTryFailure.None,
            $"{moduleId}/{lessonId} ({source.FileName}): expected a clean run, got {result.Failure}: {result.Detail}");
        Assert.True(result.Waves is { Signals.Count: > 0 },
            $"{moduleId}/{lessonId}: the run gave no signals");
        foreach (var port in config!.Ports)
            Assert.True(result.Waves!.Signals.Any(s => s.Name.EndsWith(port.Name, StringComparison.OrdinalIgnoreCase)),
                $"{moduleId}/{lessonId}: port «{port.Name}» of the stimulus has no wave; signals: {string.Join(", ", result.Waves.Signals.Select(s => s.Name))}");
    }

    [Fact]
    public async Task Broken_code_says_why_it_did_not_load()
    {
        var (source, config) = await SampleOf("combinational", "03-full-adder");
        var broken = source.Content.Replace("end", "ennd", StringComparison.OrdinalIgnoreCase);

        var result = await LessonTryRunner.RunAsync(source.FileName, broken, config, NullLogger.Instance);

        Assert.True(result.Failure == LessonTryFailure.Design, $"expected a load failure for broken code, got {result.Failure}: {result.Detail}");
        Assert.True(result.Waves is null, "a design that does not load has no waves");
        Assert.False(string.IsNullOrWhiteSpace(result.Detail), "the failure must carry the front-end's message (what and where)");
    }

    [Fact]
    public async Task A_broken_statement_runs_and_says_where_it_is()
    {
        // User decision 2026-12-13: a broken statement still runs (rule 26), but never silently.
        var (source, config) = await SampleOf("combinational", "03-full-adder");
        var broken = source.Content.Replace("cout <= t(4);", "cout <= t(4) and ;", StringComparison.Ordinal);
        Assert.True(broken != source.Content, $"the sample {source.FileName} no longer has «cout <= t(4);» to break");
        var line = broken.Split('\n').ToList().FindIndex(l => l.Contains("t(4) and ;", StringComparison.Ordinal)) + 1;

        var result = await LessonTryRunner.RunAsync(source.FileName, broken, config, NullLogger.Instance);

        Assert.True(result.Failure == LessonTryFailure.None && result.Waves is { Signals.Count: > 0 },
            $"a broken statement should still run and give waves (rule 26); got {result.Failure}: {result.Detail}");
        var notices = result.Notices ?? [];
        Assert.True(notices.Any(n => n.StartsWith($"{source.FileName}:{line}:", StringComparison.Ordinal)),
            $"the run should carry a notice at {source.FileName}:{line}; notices: [{string.Join(" | ", notices)}]");
    }

    [Fact]
    public async Task An_unknown_time_unit_is_named_before_running()
    {
        var (source, _) = await SampleOf("combinational", "03-full-adder");
        var config = new LessonSampleConfig { Time = 40, Scale = "PARSECS" };

        var result = await LessonTryRunner.RunAsync(source.FileName, source.Content, config, NullLogger.Instance);

        Assert.True(result.Failure == LessonTryFailure.BadScale && result.Detail == "PARSECS",
            $"expected BadScale naming «PARSECS», got {result.Failure}: «{result.Detail}»");
    }
}
