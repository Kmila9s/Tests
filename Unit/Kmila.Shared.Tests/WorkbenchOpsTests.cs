using System.Linq;
using BlazorBootstrap;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Tests;

// UI2-A1: the workbench layout's operations. Each one works on a copy and leaves a whole layout:
// every registered panel once, no empty stack, shares that add up, the canvas keeps its room.
public class WorkbenchOpsTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private static WorkbenchLayout Factory() => WorkbenchPresets.Create(WbPreset.Factory, Registry);

    /// <summary>The layout as one line per zone, e.g. «Left: [widgets design]», for messages and comparisons.</summary>
    private static string Shape(WorkbenchLayout l) =>
        string.Join(" ; ", l.Zones.Select(z => $"{z.Key}: {Node(z.Value)}"))
        + (l.Floats.Count > 0 ? " ; float: " + string.Join(" ", l.Floats.Select(f => f.Panel)) : "");

    private static string Node(WbNode n) => n switch
    {
        WbStack s => "[" + string.Join(" ", s.Panels) + "]",
        WbSplit sp => (sp.Axis == WbAxis.Row ? "row(" : "col(") + string.Join(", ", sp.Children.Select(Node)) + ")",
        _ => "?",
    };

    private static void AssertWhole(WorkbenchLayout l, string context)
    {
        var placed = l.Zones.Values.SelectMany(WorkbenchOps.Stacks).SelectMany(s => s.Panels)
            .Concat(l.Floats.Select(f => f.Panel)).ToList();
        // UI2-A5: a section the layout does not place is drawn in its home, so only the panels must be placed;
        // a section placed is placed once, like a panel.
        var placedSections = placed.Where(id => Registry.Find(id)?.IsSection == true).ToList();
        var expected = Registry.All.Where(p => !p.IsSection).Select(p => p.Id).Concat(placedSections.Distinct()).Order().ToList();
        Assert.True(placed.Order().SequenceEqual(expected),
            $"{context}: every registered panel (and every section taken out of its home) should be placed exactly once.\n  expected: {string.Join(" ", expected)}\n  placed:   {string.Join(" ", placed.Order())}\n  layout:   {Shape(l)}");
        foreach (var split in l.Zones.Values.SelectMany(Splits))
            Assert.True(Math.Abs(split.Sizes.Sum() - 1) < 0.001 && split.Sizes.Count == split.Children.Count,
                $"{context}: a split's shares should add up to 1, one per part; got [{string.Join(", ", split.Sizes)}] for {split.Children.Count} parts in {Shape(l)}");
    }

    private static IEnumerable<WbSplit> Splits(WbNode n) =>
        n is WbSplit sp ? sp.Children.SelectMany(Splits).Prepend(sp) : [];

    [Fact]
    public void The_factory_layout_is_the_editor_as_it_comes()
    {
        var l = Factory();
        Assert.True(Shape(l) == "Left: [widgets design] ; Right: [inspector visual-inspector] ; Bottom: [waves problems output]",
            $"the factory layout should put the tree (with the Visual's widgets as a tab) on the left, the inspectors on the right and the timeline below; got «{Shape(l)}»");
        AssertWhole(l, "factory");
    }

    [Fact]
    public void Moving_a_panel_to_another_zone_takes_it_out_of_its_old_place()
    {
        var before = Factory();
        var l = WorkbenchOps.Move(before, WbPanelIds.Inspector, new WbDropZone(WbZone.Bottom), Registry);
        Assert.True(Shape(l) == "Left: [widgets design] ; Right: [visual-inspector] ; Bottom: [waves problems output inspector]",
            $"the inspector should become the last tab of the bottom zone; got «{Shape(l)}»");
        Assert.True(Shape(before) == Shape(Factory()), $"Move should leave the given layout untouched; it became «{Shape(before)}»");
        AssertWhole(l, "inspector moved to the bottom");
    }

    [Theory]
    [InlineData(WbEdge.End, "Bottom: row([waves problems output], [design])")]
    [InlineData(WbEdge.Start, "Bottom: row([design], [waves problems output])")]
    [InlineData(WbEdge.Top, "Bottom: col([design], [waves problems output])")]
    [InlineData(WbEdge.Bottom, "Bottom: col([waves problems output], [design])")]
    [InlineData(WbEdge.Center, "Bottom: [waves design problems output]")]
    public void Dropping_on_a_panel_splits_its_stack_at_that_edge_or_joins_it(WbEdge edge, string expectedBottom)
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Design, new WbDropPanel(WbPanelIds.Waves, edge), Registry);
        var bottom = $"Bottom: {Node(l.Zones[WbZone.Bottom])}";
        Assert.True(bottom == expectedBottom, $"dropping the tree on the waves' {edge} edge: expected «{expectedBottom}», got «{bottom}» (layout {Shape(l)})");
        AssertWhole(l, $"design dropped at {edge} of waves");
    }

    [Fact]
    public void A_zone_left_empty_disappears_and_comes_back_when_a_panel_lands_in_it()
    {
        var l = Factory();
        l = WorkbenchOps.Move(l, WbPanelIds.Inspector, new WbDropZone(WbZone.Left), Registry);
        l = WorkbenchOps.Move(l, WbPanelIds.VisualInspector, new WbDropZone(WbZone.Left), Registry);
        Assert.False(l.Zones.ContainsKey(WbZone.Right), $"with both inspectors moved away the right zone should have no entry; got «{Shape(l)}»");
        l = WorkbenchOps.Move(l, WbPanelIds.Output, new WbDropZone(WbZone.Right), Registry);
        Assert.True(l.Zones.TryGetValue(WbZone.Right, out var right) && Node(right) == "[output]",
            $"dropping the output on the empty right zone should give it a stack of its own; got «{Shape(l)}»");
        AssertWhole(l, "right zone emptied and refilled");
    }

    [Fact]
    public void Splitting_twice_on_the_same_axis_gives_one_flat_split_with_proportional_shares()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Problems, new WbDropPanel(WbPanelIds.Waves, WbEdge.End), Registry);
        l = WorkbenchOps.Move(l, WbPanelIds.Output, new WbDropPanel(WbPanelIds.Problems, WbEdge.End), Registry);
        var bottom = Node(l.Zones[WbZone.Bottom]);
        Assert.True(bottom == "row([waves], [problems], [output])", $"two splits on the same axis should flatten into one; got «{bottom}»");
        var shares = ((WbSplit)l.Zones[WbZone.Bottom]).Sizes;
        Assert.True(shares.SequenceEqual([0.5, 0.25, 0.25]),
            $"the second split should halve the share of the part it split; got [{string.Join(", ", shares)}]");
    }

    [Fact]
    public void A_floating_panel_leaves_its_stack_and_docks_back()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Waves, new WbDropFloat(0.9, 0.1, 0.5, 0.05), Registry);
        var f = Assert.Single(l.Floats);
        Assert.True(f.Panel == WbPanelIds.Waves && f.W == 0.5 && f.H == WorkbenchOps.MinFloat && f.X == 0.5 && f.Y == 0.1,
            $"the float should keep its width, grow to the minimum height and be pulled back inside; got {f.Panel} x={f.X} y={f.Y} w={f.W} h={f.H}");
        AssertWhole(l, "waves floating");
        l = WorkbenchOps.Move(l, WbPanelIds.Waves, new WbDropPanel(WbPanelIds.Problems, WbEdge.Center), Registry);
        Assert.True(l.Floats.Count == 0 && Node(l.Zones[WbZone.Bottom]) == "[problems waves output]",
            $"docking the waves next to the problems should end the float; got «{Shape(l)}»");
    }

    [Fact]
    public void Dropping_a_panel_on_itself_or_on_its_own_stack_changes_nothing()
    {
        var l = Factory();
        Assert.Same(l, WorkbenchOps.Move(l, WbPanelIds.Waves, new WbDropPanel(WbPanelIds.Waves, WbEdge.End), Registry));
        Assert.Same(l, WorkbenchOps.Move(l, WbPanelIds.Waves, new WbDropPanel(WbPanelIds.Output, WbEdge.Center), Registry));
    }

    [Fact]
    public void Hiding_is_per_view()
    {
        var l = WorkbenchOps.SetShown(Factory(), EditorView.Visual, WbPanelIds.Design, false, Registry);
        Assert.False(WorkbenchOps.IsShown(l, EditorView.Visual, WbPanelIds.Design, Registry), "the tree hidden in Visual should not show there");
        Assert.True(WorkbenchOps.IsShown(l, EditorView.Code, WbPanelIds.Design, Registry), "hiding the tree in Visual should leave it in Code");
        Assert.False(WorkbenchOps.IsShown(l, EditorView.Code, WbPanelIds.Widgets, Registry), "the widget palette exists only in Visual");
        l = WorkbenchOps.SetShown(l, EditorView.Visual, WbPanelIds.Design, true, Registry);
        Assert.False(l.Hidden.ContainsKey(EditorView.Visual), $"showing it again should leave no empty list behind; got [{string.Join(", ", l.Hidden.Keys)}]");
    }

    [Theory]
    [InlineData(WbZone.Left, 0.9, 0.45)]
    [InlineData(WbZone.Left, 0.01, 0.12)]
    [InlineData(WbZone.Bottom, 0.95, 0.7)]
    [InlineData(WbZone.Bottom, double.NaN, 0.32)]
    public void Zone_sizes_stay_within_their_limits(WbZone zone, double asked, double expected)
    {
        var l = WorkbenchOps.SetZoneSize(Factory(), zone, asked, Registry);
        Assert.True(Math.Abs(l.Sizes[zone] - expected) < 1e-9, $"asking {asked} for the {zone} zone should give {expected}; got {l.Sizes[zone]}");
    }

    [Fact]
    public void Widening_one_column_narrows_the_other_so_the_canvas_keeps_its_room()
    {
        var l = WorkbenchOps.SetZoneSize(Factory(), WbZone.Right, 0.4, Registry);
        l = WorkbenchOps.SetZoneSize(l, WbZone.Left, 0.4, Registry);
        Assert.True(Math.Abs(l.Sizes[WbZone.Left] - 0.4) < 1e-9 && Math.Abs(l.Sizes[WbZone.Right] - 0.2) < 1e-9,
            $"the left column asked for 0.4 should keep it and the right should give way to 0.2 (both at most {WorkbenchOps.MaxSides}); got left {l.Sizes[WbZone.Left]}, right {l.Sizes[WbZone.Right]}");
    }

    [Fact]
    public void Shares_are_set_by_path_and_a_wrong_path_says_where_it_fails()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Output, new WbDropPanel(WbPanelIds.Waves, WbEdge.End), Registry);
        l = WorkbenchOps.SetShares(l, WbZone.Bottom, [], [0.7, 0.3], Registry);
        var shares = ((WbSplit)l.Zones[WbZone.Bottom]).Sizes;
        Assert.True(shares.SequenceEqual([0.7, 0.3]), $"the bottom split's shares should be [0.7, 0.3]; got [{string.Join(", ", shares)}]");
        var ex = Assert.Throws<ArgumentException>(() => WorkbenchOps.SetShares(l, WbZone.Bottom, [0], [0.5, 0.5], Registry));
        Assert.True(ex.Message.Contains("leads to a stack"), $"a path that ends on a stack should say so; got «{ex.Message}»");
    }

    [Fact]
    public void Normalize_drops_unknown_and_repeated_panels_and_adds_the_missing_ones()
    {
        var l = new WorkbenchLayout
        {
            Zones =
            {
                [WbZone.Right] = new WbSplit
                {
                    Axis = WbAxis.Column,
                    Children = [new WbStack { Panels = ["waves", "gone-panel", "waves"] }, new WbStack { Panels = [] }],
                    Sizes = [double.NaN, 1],
                },
            },
            Hidden = { [EditorView.Code] = ["gone-panel", "design", "design"] },
        };
        WorkbenchOps.Normalize(l, Registry);
        Assert.True(Node(l.Zones[WbZone.Right]) == "[waves inspector visual-inspector]",
            $"the right zone should keep the waves once, lose the unknown panel and the empty stack, and gain its missing panels; got «{Shape(l)}»");
        Assert.True(l.Hidden[EditorView.Code].SequenceEqual(["design"]),
            $"the hidden list should keep only known panels, once; got [{string.Join(", ", l.Hidden[EditorView.Code])}]");
        AssertWhole(l, "normalized from a broken layout");
    }

    [Fact]
    public void Presets_are_whole_and_focus_hides_every_panel_in_every_view()
    {
        foreach (var preset in Enum.GetValues<WbPreset>())
            AssertWhole(WorkbenchPresets.Create(preset, Registry), $"preset {preset}");
        var focus = WorkbenchPresets.Create(WbPreset.Focus, Registry);
        foreach (var view in Enum.GetValues<EditorView>())
        {
            var shown = Registry.All.Where(p => WorkbenchOps.IsShown(focus, view, p.Id, Registry)).Select(p => p.Id).ToList();
            Assert.True(shown.Count == 0, $"the focus preset should show no panel in {view}; it shows {string.Join(", ", shown)}");
        }
    }

    [Fact]
    public void A_panel_id_registered_twice_is_refused_with_its_name()
    {
        var ex = Assert.Throws<ArgumentException>(() => new WorkbenchPanelRegistry(
        [
            new("same", "K", IconName.Grid, WbZone.Left),
            new("same", "K", IconName.Grid, WbZone.Right),
        ]));
        Assert.True(ex.Message.Contains("'same'"), $"the message should name the repeated id; got «{ex.Message}»");
    }
}
