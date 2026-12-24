using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Tests;

// UI2-A1: a stored layout is read back as it was written, and one that cannot be used says why
// and where (rule 25), so the editor can tell the user instead of silently falling back.
public class WorkbenchLayoutJsonTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    [Fact]
    public void Every_preset_is_read_back_as_it_was_written()
    {
        foreach (var preset in Enum.GetValues<WbPreset>())
        {
            var layout = WorkbenchPresets.Create(preset, Registry);
            var json = WorkbenchLayoutJson.Write(layout);
            var (back, problem) = WorkbenchLayoutJson.Read(json, Registry);
            Assert.True(problem is null, $"preset {preset} should read back without a problem; got {problem}");
            var again = WorkbenchLayoutJson.Write(back!);
            Assert.True(again == json, $"preset {preset} should write the same JSON after a round trip.\n--- written ---\n{json}\n--- read back ---\n{again}");
        }
    }

    [Fact]
    public void Broken_json_gives_the_line_and_the_position_where_it_breaks()
    {
        const string json = "{\n  \"version\": 1,\n  \"zones\": {\n    \"left\": { \"kind\": \"stack\", \"panels\": [\"design\" }\n  }\n}";
        var (layout, problem) = WorkbenchLayoutJson.Read(json, Registry);
        Assert.True(layout is null && problem is { Failure: WorkbenchLayoutFailure.NotJson, Line: 4 },
            $"a missing «]» on line 4 should be reported as broken JSON on line 4; got layout={(layout is null ? "null" : "a layout")}, problem={problem}");
        Assert.True(problem!.Position > 1 && !problem.Reason.Contains("LineNumber"),
            $"the problem should give a position in the line and a reason without the parser's own location tail; got position {problem.Position}, reason «{problem.Reason}»");
    }

    [Fact]
    public void An_unknown_node_kind_is_not_a_layout_and_says_so()
    {
        const string json = "{ \"zones\": { \"left\": { \"kind\": \"grid\", \"panels\": [] } } }";
        var (layout, problem) = WorkbenchLayoutJson.Read(json, Registry);
        Assert.True(layout is null && problem is { Failure: WorkbenchLayoutFailure.NotJson } && problem.Reason.Length > 0,
            $"a node of kind «grid» should be refused with a reason; got layout={(layout is null ? "null" : "a layout")}, problem={problem}");
    }

    [Fact]
    public void A_layout_from_a_newer_Kmila_is_refused_with_both_versions()
    {
        var (layout, problem) = WorkbenchLayoutJson.Read("{ \"version\": 99 }", Registry);
        Assert.True(layout is null && problem is { Failure: WorkbenchLayoutFailure.NewerVersion } && problem.Reason.Contains("99")
                    && problem.Reason.Contains(WorkbenchLayout.CurrentVersion.ToString()),
            $"format 99 should be refused naming 99 and the version this build reads ({WorkbenchLayout.CurrentVersion}); got {problem}");
    }

    [Fact]
    public void A_hand_written_layout_with_kind_last_and_missing_panels_is_completed()
    {
        const string json = """
            { "zones": { "bottom": { "panels": ["output"], "kind": "stack" } },
              "hidden": { "visual": ["design"] }, "canvas": { "beside": "circuit", "split": 2 } }
            """;
        var (layout, problem) = WorkbenchLayoutJson.Read(json, Registry);
        Assert.True(problem is null, $"the layout should be readable; got {problem}");
        var bottom = (WbStack)layout!.Zones[WbZone.Bottom];
        Assert.True(bottom.Panels.First() == WbPanelIds.Output && bottom.Panels.Contains(WbPanelIds.Waves),
            $"the bottom should keep the output first and gain the waves it lacked; got [{string.Join(" ", bottom.Panels)}]");
        Assert.True(layout.Canvas.Beside == EditorView.Circuit && layout.Canvas.Split == 1 - WorkbenchOps.MinShare,
            $"the canvas should show the circuit beside, with the share pulled into range; got beside={layout.Canvas.Beside}, split={layout.Canvas.Split}");
        Assert.False(WorkbenchOps.IsShown(layout, EditorView.Visual, WbPanelIds.Design, Registry), "the tree should stay hidden in Visual");
    }

    // UI2-I7: Code and Blocks became one «Editor» view in the bar, but the stored arrangements keep their
    // "blocks" entries (rule 36: user data is only ever added to); they are read as before.
    [Fact]
    public void A_layout_saved_with_blocks_before_the_editor_view_is_read_the_same()
    {
        const string json = """
            { "version": 1, "hidden": { "blocks": ["inspector"], "code": ["output"] }, "canvas": { "beside": "blocks", "split": 0.5 } }
            """;
        var (layout, problem) = WorkbenchLayoutJson.Read(json, Registry);
        Assert.True(problem is null, $"a layout with «blocks» entries should still be readable; got {problem}");
        Assert.True(layout!.Canvas.Beside == EditorView.Blocks,
            $"«beside: blocks» should still mean Blocks beside the main view; got {layout.Canvas.Beside}");
        Assert.False(WorkbenchOps.IsShown(layout, EditorView.Blocks, WbPanelIds.Inspector, Registry),
            "the inspector hidden in Blocks should stay hidden there");
        Assert.True(WorkbenchOps.IsShown(layout, EditorView.Code, WbPanelIds.Inspector, Registry),
            "and Code keeps its own arrangement (the inspector shown)");
    }
}
