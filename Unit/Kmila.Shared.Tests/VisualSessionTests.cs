using Interpreter.Vhdl.Analysis;
using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

// UI2-A3: the link between the Visual panel and its side panels drawn in the editor's workbench.
public class VisualSessionTests
{
    private sealed class FakeHost : IVisualSessionHost
    {
        public KvizDoc Doc { get; } = new();
        public KvizComponent? Selected => null;
        public Entity? Entity => null;
        public bool Running => false;
        public Func<string, string>? LiveValue => null;
        public string EmptyHint => "";
        public void AddWidget(string widgetType) { }
        public void BeginWidgetDrag(string widgetType) { }
        public void EndWidgetDrag() { }
        public void Edited() { }
        public void RemoveSelected() { }
        public void Deselect() { }
        public Task PickAsync(KvizComponent widget) => Task.CompletedTask;
        public void SwitchDefaultChanged(string widgetId) { }
    }

    [Fact]
    public void Attaching_a_host_tells_the_side_panels_to_draw_from_it()
    {
        var session = new VisualSession();
        var changes = 0;
        session.Changed += () => changes++;
        var host = new FakeHost();

        session.Attach(host);

        Assert.True(ReferenceEquals(session.Host, host) && changes == 1,
            $"after Attach the session should hold the host and raise Changed once; got host {(session.Host is null ? "none" : "another")} and {changes} change(s)");
    }

    [Fact]
    public void Only_the_attached_host_can_let_go()
    {
        var session = new VisualSession();
        var first = new FakeHost();
        var second = new FakeHost();
        session.Attach(first);
        session.Attach(second);

        session.Detach(first);
        Assert.True(ReferenceEquals(session.Host, second),
            "a panel that was replaced (a project switch mounts a new Visual panel before the old one is disposed) should not detach the new one");

        var changes = 0;
        session.Changed += () => changes++;
        session.Detach(second);
        Assert.True(session.Host is null && changes == 1,
            $"detaching the attached host should leave none and raise Changed once; got host {(session.Host is null ? "none" : "still set")} and {changes} change(s)");
    }

    [Fact]
    public void Asking_for_the_inspector_reaches_whoever_shows_it()
    {
        var session = new VisualSession();
        var asked = 0;
        session.InspectorWanted += () => asked++;

        session.WantInspector();

        Assert.True(asked == 1, $"WantInspector should raise InspectorWanted once (the editor reveals the workbench's inspector); it was raised {asked} time(s)");
    }
}
