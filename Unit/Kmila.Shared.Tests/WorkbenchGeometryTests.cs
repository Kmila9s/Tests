using System.Linq;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Tests;

// UI2-A2: where the wide workbench puts each thing for one view. The geometry is pure, so the
// boxes are checked as the CSS the component writes (percentages plus header heights).
public class WorkbenchGeometryTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private static WorkbenchLayout Factory() => WorkbenchPresets.Create(WbPreset.Factory, Registry);

    private static WorkbenchFrame Frame(WorkbenchLayout l, EditorView view = EditorView.Code,
        Func<string, bool>? has = null, bool folded = false, string? maximized = null) =>
        WorkbenchGeometry.Compute(l, view, Registry, has ?? (_ => true), panels => panels[0], folded, maximized);

    private static string Stacks(WorkbenchFrame f) =>
        string.Join(" ; ", f.Stacks.Select(s => $"{s.Zone?.ToString() ?? "float"}: [{string.Join(" ", s.Panels)}]"));

    private static string Dividers(WorkbenchFrame f) =>
        string.Join(" ; ", f.Dividers.Select(d => $"{d.Kind} {d.Zone?.ToString() ?? "canvas"} {d.Axis}"));

    [Fact]
    public void The_factory_frame_of_the_code_view_keeps_the_tree_inspector_and_timeline_around_the_canvas()
    {
        var f = Frame(Factory());
        Assert.True(Stacks(f) == "Left: [design] ; Right: [inspector] ; Bottom: [waves problems output]",
            $"the Code view should show the tree on the left, the inspector on the right and the timeline's three tabs below (the Visual's panels are not in Code); got «{Stacks(f)}»");
        Assert.True(f.Canvas.Style == "inset-inline-start:calc(1 * var(--wb-left) + 0.5 * var(--wb-gap));inset-block-start:0%;"
                                     + "inline-size:calc(100% + -1 * var(--wb-left) + -1 * var(--wb-right) + -1 * var(--wb-gap));"
                                     + "block-size:calc(100% + -1 * var(--wb-bottom) + -0.5 * var(--wb-gap))",
            $"the canvas should take what the three zones leave, less half a divider's gutter on each of its three dividers; got «{f.Canvas.Style}»");
        var vars = WorkbenchGeometry.ZoneSizes(Factory());
        Assert.True(vars == "--wb-left:max(16%, var(--wb-left-min));--wb-right:max(20%, var(--wb-right-min));--wb-bottom:max(32%, var(--wb-bottom-min))",
            $"each zone's size should be its fraction (left 16 %, right 20 %, bottom 32 %) never under its floor; got «{vars}»");
        Assert.True(Dividers(f) == "Zone Left Row ; Zone Right Row ; Zone Bottom Column",
            $"each zone on show should have one divider against the canvas; got «{Dividers(f)}»");
        Assert.True(f.Zones.SetEquals([WbZone.Left, WbZone.Right, WbZone.Bottom]),
            $"all three zones should be on show; got {string.Join(", ", f.Zones)}");
    }

    [Fact]
    public void Each_divider_sits_in_a_gutter_that_both_sides_leave_free()
    {
        var f = Frame(Factory());
        var left = f.Stacks.Single(s => s.Zone == WbZone.Left).Box;
        var right = f.Stacks.Single(s => s.Zone == WbZone.Right).Box;
        var bottom = f.Stacks.Single(s => s.Zone == WbZone.Bottom).Box;
        Assert.True(left.W.Css == "calc(1 * var(--wb-left) + -0.5 * var(--wb-gap))"
                    && f.Canvas.X.Css == "calc(1 * var(--wb-left) + 0.5 * var(--wb-gap))",
            $"the left column should end half a gutter before its divider and the canvas start half a gutter after it; got column width «{left.W.Css}», canvas start «{f.Canvas.X.Css}»");
        Assert.True(right.X.Css == "calc(100% + -1 * var(--wb-right) + 0.5 * var(--wb-gap))",
            $"the right column should start half a gutter after its divider; got «{right.X.Css}»");
        Assert.True(bottom.Y.Css == "calc(100% + -1 * var(--wb-bottom) + 0.5 * var(--wb-gap))"
                    && left.H.Css == "calc(100% + -1 * var(--wb-bottom) + -0.5 * var(--wb-gap))",
            $"the bottom zone should start half a gutter below its divider and the columns end half a gutter above it; got bottom top «{bottom.Y.Css}», column height «{left.H.Css}»");
    }

    [Fact]
    public void A_zone_with_every_panel_hidden_gives_its_room_to_the_canvas()
    {
        var l = WorkbenchOps.SetShown(Factory(), EditorView.Code, WbPanelIds.Design, false, Registry);
        var f = Frame(l);
        Assert.True(!f.Zones.Contains(WbZone.Left) && f.Canvas.X.Css == "0%" && f.Canvas.W.Css == "calc(100% + -1 * var(--wb-right) + -0.5 * var(--wb-gap))",
            $"with the tree hidden in Code the left zone should go and the canvas start at the edge, as wide as the right column leaves; got zones {string.Join(", ", f.Zones)}, canvas «{f.Canvas.Style}»");
        Assert.True(!f.Dividers.Any(d => d.Zone == WbZone.Left),
            $"a zone that is not on show should have no divider; got «{Dividers(f)}»");

        var blocks = Frame(l, EditorView.Blocks);
        Assert.True(blocks.Zones.Contains(WbZone.Left),
            $"hiding is per view: the tree hidden in Code should still be on show in Blocks; got zones {string.Join(", ", blocks.Zones)}");
    }

    [Fact]
    public void A_panel_without_content_is_left_out_like_a_hidden_one()
    {
        var f = Frame(Factory(), has: id => id != WbPanelIds.Inspector);
        Assert.True(!f.Zones.Contains(WbZone.Right) && f.Canvas.W.Css == "calc(100% + -1 * var(--wb-left) + -0.5 * var(--wb-gap))",
            $"with no inspector content the right zone should go and the canvas reach the end; got zones {string.Join(", ", f.Zones)}, canvas «{f.Canvas.Style}»");
    }

    [Fact]
    public void A_folded_bottom_is_one_header_high_and_has_no_divider()
    {
        var f = Frame(Factory(), folded: true);
        var bottom = f.Stacks.Single(s => s.Zone == WbZone.Bottom);
        Assert.True(bottom.Folded && bottom.Box.H.Css == "calc(1 * var(--wb-head))",
            $"the folded bottom stack should be marked folded and one header high; got folded={bottom.Folded}, height «{bottom.Box.H.Css}»");
        Assert.True(f.Canvas.H.Css == "calc(100% + -1 * var(--wb-head))",
            $"the canvas should take everything above the folded header; got «{f.Canvas.H.Css}»");
        Assert.True(!f.Dividers.Any(d => d.Zone == WbZone.Bottom),
            $"a folded bottom cannot be resized, so it should have no divider; got «{Dividers(f)}»");
    }

    [Fact]
    public void A_maximized_panel_fills_the_workbench_alone()
    {
        var f = Frame(Factory(), maximized: WbPanelIds.Waves);
        Assert.True(Stacks(f) == "Bottom: [waves]" && f.Stacks[0].Box == WbRect.Whole && f.Dividers.Count == 0,
            $"maximizing the waves should leave one stack with only the waves over the whole workbench and no dividers; got «{Stacks(f)}», box «{f.Stacks.FirstOrDefault()?.Box.Style}», dividers «{Dividers(f)}»");

        var hidden = WorkbenchOps.SetShown(Factory(), EditorView.Code, WbPanelIds.Waves, false, Registry);
        var g = Frame(hidden, maximized: WbPanelIds.Waves);
        Assert.True(g.Stacks.Count > 1,
            $"a maximized panel that is hidden in this view should not empty the workbench; got «{Stacks(g)}»");
    }

    [Fact]
    public void A_split_zone_has_a_share_divider_between_its_parts()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Problems, new WbDropPanel(WbPanelIds.Waves, WbEdge.End), Registry);
        var f = Frame(l);
        var share = f.Dividers.Where(d => d.Kind == WbDividerKind.Share).ToList();
        Assert.True(share.Count == 1 && share[0].Zone == WbZone.Bottom && share[0].Axis == WbAxis.Row && share[0].Index == 0,
            $"the bottom split side by side should have one share divider after its first part; got «{Dividers(f)}»");
        Assert.True(f.Cells.ContainsKey(share[0].CellA) && f.Cells.ContainsKey(share[0].CellB),
            $"the divider's two cells should be in the frame for the script to measure; cells {string.Join(", ", f.Cells.Keys)}, divider {share[0].CellA} | {share[0].CellB}");
        var bottoms = f.Stacks.Where(s => s.Zone == WbZone.Bottom).ToList();
        Assert.True(bottoms.Count == 2 && bottoms[0].Box.Y == bottoms[1].Box.Y && bottoms[0].Box.H == bottoms[1].Box.H,
            $"the two bottom stacks should sit side by side at the same height; got «{string.Join(" | ", bottoms.Select(b => b.Box.Style))}»");
    }

    [Fact]
    public void A_second_view_beside_the_canvas_splits_it_and_the_same_view_is_not_shown_twice()
    {
        var l = WorkbenchOps.SetBeside(Factory(), EditorView.Visual, Registry);
        var f = Frame(l);
        Assert.True(f.Beside is { } b && b.W == f.Canvas.W && f.Dividers.Any(d => d.Kind == WbDividerKind.Canvas),
            $"the Visual beside the Code should split the canvas in two equal halves with a divider; got canvas «{f.Canvas.Style}», beside «{f.Beside?.Style}», dividers «{Dividers(f)}»");

        var same = Frame(l, EditorView.Visual);
        Assert.True(same.Beside is null && !same.Dividers.Any(d => d.Kind == WbDividerKind.Canvas),
            $"with the Visual itself on show it should not appear beside itself; got beside «{same.Beside?.Style}», dividers «{Dividers(same)}»");
    }
}
