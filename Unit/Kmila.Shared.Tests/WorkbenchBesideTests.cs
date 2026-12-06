using System.Linq;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Tests;

// UI2-A6: two views of the canvas side by side. The main view rules the panels it has; a panel
// only the second view has follows that view; the canvas's room and its two parts are cells.
public class WorkbenchBesideTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private static WorkbenchLayout Factory() => WorkbenchPresets.Create(WbPreset.Factory, Registry);

    private static WorkbenchFrame Frame(WorkbenchLayout l, EditorView view) =>
        WorkbenchGeometry.Compute(l, view, Registry, _ => true, panels => panels[0], false, null);

    private static string Panels(WorkbenchFrame f) => string.Join(" ", f.Stacks.SelectMany(s => s.Panels));

    [Fact]
    public void The_second_views_own_panels_come_with_it()
    {
        var l = WorkbenchOps.SetBeside(Factory(), EditorView.Visual, Registry);
        var f = Frame(l, EditorView.Code);
        Assert.True(f.Stacks.Any(s => s.Panels.Contains(WbPanelIds.Widgets)) && f.Stacks.Any(s => s.Panels.Contains(WbPanelIds.Inspector)),
            $"with the Visual beside the code, the Visual's palette should join the code's inspector; panels on show «{Panels(f)}»");
    }

    [Fact]
    public void The_main_view_rules_the_panels_it_has_and_the_second_view_the_rest()
    {
        var l = WorkbenchOps.SetBeside(Factory(), EditorView.Visual, Registry);
        l = WorkbenchOps.SetShown(l, EditorView.Visual, WbPanelIds.Design, false, Registry);
        l = WorkbenchOps.SetShown(l, EditorView.Visual, WbPanelIds.Widgets, false, Registry);
        Assert.True(WorkbenchOps.IsShown(l, EditorView.Code, EditorView.Visual, WbPanelIds.Design, Registry),
            "the tree is the code's panel too: hidden only in Visual, it should stay with the code as the main view");
        Assert.True(!WorkbenchOps.IsShown(l, EditorView.Code, EditorView.Visual, WbPanelIds.Widgets, Registry),
            "the palette is only the Visual's: hidden in Visual, it should stay hidden with the Visual beside the code");
        Assert.True(!WorkbenchOps.IsShown(l, EditorView.Code, null, WbPanelIds.Widgets, Registry),
            "without the Visual on show the palette has no view to belong to");
    }

    [Fact]
    public void The_view_beside_is_none_when_it_is_the_main_one()
    {
        var l = WorkbenchOps.SetBeside(Factory(), EditorView.Blocks, Registry);
        Assert.True(WorkbenchOps.BesideOf(l, EditorView.Code) == EditorView.Blocks && WorkbenchOps.BesideOf(l, EditorView.Blocks) is null,
            $"Blocks beside should show next to the code, and not next to itself; got {WorkbenchOps.BesideOf(l, EditorView.Code)} and {WorkbenchOps.BesideOf(l, EditorView.Blocks)}");
    }

    [Fact]
    public void The_canvas_and_its_two_parts_are_cells_for_the_script()
    {
        var one = Frame(Factory(), EditorView.Code);
        Assert.True(one.Cells.ContainsKey(WorkbenchFrame.CanvasCell) && !one.Cells.ContainsKey(WorkbenchFrame.CanvasMainCell),
            $"one view: the canvas's room should be a cell (drops measure it), without parts; cells {string.Join(", ", one.Cells.Keys)}");

        var two = Frame(WorkbenchOps.SetBeside(Factory(), EditorView.Blocks, Registry), EditorView.Code);
        var main = two.Cells[WorkbenchFrame.CanvasMainCell];
        var beside = two.Cells[WorkbenchFrame.CanvasBesideCell];
        Assert.True(main.X + main.W == beside.X && main.Y == beside.Y,
            $"side by side, the two parts should meet where the divider is; main «{main.Style}», beside «{beside.Style}»");
    }
}
