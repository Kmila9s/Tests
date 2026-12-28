using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-C6: a pause or resume asked from outside the Visual (the rail, a project card) goes through
/// <see cref="VisualRunRegistry"/>, which says so with <see cref="VisualRunRegistry.PauseChanged"/>: the Visual only
/// redraws on a frame, and none comes while paused, so its transport kept saying «Pause».
/// </summary>
public class VisualRunRegistryTests
{
    private const string Lamp = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity lamp is
          port (sw : in std_logic; led : out std_logic);
        end entity;
        architecture rtl of lamp is
        begin
          led <= sw;
        end architecture;
        """;

    [Fact]
    public void Pause_and_resume_change_the_run_and_say_so_once_each()
    {
        using var run = new VisualRunCoordinator(TestDesigns.LoadTop(Lamp));
        var registry = new VisualRunRegistry();
        registry.Register(7, run);
        var events = new List<int>();
        registry.PauseChanged += events.Add;

        registry.Pause(7);
        Assert.True(run.IsPaused, "Pause(7) should pause the run registered for project 7");
        registry.Pause(7);
        registry.Resume(7);
        Assert.False(run.IsPaused, "Resume(7) should resume it");
        registry.Resume(7);

        Assert.True(events.SequenceEqual([7, 7]),
            $"one PauseChanged for the pause and one for the resume (a repeated pause or resume changes nothing); got [{string.Join(", ", events)}]");
    }

    [Fact]
    public void A_project_without_a_run_changes_nothing_and_says_nothing()
    {
        var registry = new VisualRunRegistry();
        var events = new List<int>();
        registry.PauseChanged += events.Add;

        registry.Pause(3);
        registry.Resume(3);

        Assert.True(events.Count == 0, $"no run for project 3: no PauseChanged expected; got [{string.Join(", ", events)}]");
    }
}
