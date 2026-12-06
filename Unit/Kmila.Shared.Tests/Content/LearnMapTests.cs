using Kmila.Shared.Models;

namespace Kmila.Shared.Tests.Content;

/// <summary>
/// The map of the Learn catalog (UI1-G): the prerequisites the manifest declares are sound, every
/// module lands on a step after the ones it requires, and a card's state follows its progress.
/// </summary>
public class LearnMapTests
{
    private static LessonModule Module(string id, params string[] requires) => new() { Id = id, Requires = [.. requires] };

    [Fact]
    public async Task The_shipped_manifest_has_sound_prerequisites()
    {
        var manifest = await ContentRoot.Lessons.GetManifestAsync();
        var problems = LearnMap.Check(manifest.Modules);
        Assert.True(problems.Count == 0,
            "wwwroot/Learn/manifest.json declares broken prerequisites («requires»):\n  " + string.Join("\n  ", problems));
    }

    [Fact]
    public async Task Every_shipped_module_sits_after_what_it_requires()
    {
        var manifest = await ContentRoot.Lessons.GetManifestAsync();
        var steps = LearnMap.StepsOf(manifest.Modules);
        foreach (var m in manifest.Modules)
            foreach (var r in m.Requires)
                Assert.True(steps[m.Id] > steps[r],
                    $"module «{m.Id}» is on step {steps[m.Id]} but requires «{r}», which is on step {steps[r]}; it must come later");
    }

    [Fact]
    public void A_module_goes_one_step_after_its_latest_requirement()
    {
        var steps = LearnMap.StepsOf([Module("a"), Module("b", "a"), Module("c", "a"), Module("d", "b", "a"), Module("e")]);
        var expected = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2, ["c"] = 2, ["d"] = 3, ["e"] = 1 };
        foreach (var (id, step) in expected)
            Assert.True(steps[id] == step, $"module «{id}»: expected step {step}, got {steps[id]}");
    }

    [Fact]
    public void Broken_prerequisites_are_named_and_do_not_hang_the_map()
    {
        IReadOnlyList<LessonModule> modules = [Module("a", "c"), Module("b", "a"), Module("c", "b"), Module("d", "d"), Module("e", "nope")];

        var problems = LearnMap.Check(modules);
        Assert.True(problems.Any(p => p.Contains("cycle") && p.Contains("a") && p.Contains("b") && p.Contains("c")),
            "the cycle a → c → b → a must be reported; got:\n  " + string.Join("\n  ", problems));
        Assert.True(problems.Any(p => p.Contains("«d» requires itself")),
            "«d» requiring itself must be reported; got:\n  " + string.Join("\n  ", problems));
        Assert.True(problems.Any(p => p.Contains("«e» requires «nope»")),
            "«e» requiring an unknown module must be reported; got:\n  " + string.Join("\n  ", problems));

        var steps = LearnMap.StepsOf(modules);
        Assert.True(steps.Count == modules.Count, $"every module needs a step even with a broken map; got {steps.Count} of {modules.Count}");
        Assert.True(steps["d"] == 1 && steps["e"] == 1, $"a self or unknown requirement counts for nothing: d={steps["d"]}, e={steps["e"]}");
    }

    [Theory]
    [InlineData(0, 4, false, LearnCardState.NotStarted)]
    [InlineData(0, 4, true, LearnCardState.Ready)]
    [InlineData(1, 4, false, LearnCardState.InProgress)]
    [InlineData(4, 4, false, LearnCardState.Done)]
    [InlineData(0, 0, true, LearnCardState.Ready)]
    public void A_card_state_follows_progress_then_requirements(int done, int total, bool met, LearnCardState expected)
    {
        var state = LearnMap.StateOf(done, total, met);
        Assert.True(state == expected, $"{done} of {total} done, requirements met = {met}: expected {expected}, got {state}");
    }
}
