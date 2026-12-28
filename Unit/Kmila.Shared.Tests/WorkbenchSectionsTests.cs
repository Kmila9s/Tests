using System.Linq;
using BlazorBootstrap;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Tests;

// UI2-A5: the sections of the tree and of the inspector. A section the layout does not place is
// drawn inside its home; taken out, it is a panel like any other; sent home, it is part of it again.
public class WorkbenchSectionsTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private static WorkbenchLayout Factory() => WorkbenchPresets.Create(WbPreset.Factory, Registry);

    private static string Placed(WorkbenchLayout l) =>
        string.Join(" ", l.Zones.Values.SelectMany(WorkbenchOps.Stacks).SelectMany(s => s.Panels).Concat(l.Floats.Select(f => f.Panel)));

    [Fact]
    public void Every_section_starts_at_home()
    {
        var l = Factory();
        var sections = Registry.All.Where(p => p.IsSection).Select(p => p.Id).ToList();
        var away = sections.Where(id => !WorkbenchOps.IsAtHome(l, id, Registry)).ToList();
        Assert.True(sections.Count == 7 && away.Count == 0,
            $"the factory layout should leave the 7 sections (files, resources, selection, problem, simulation, stimuli, steps) in their homes; registered {sections.Count} ({string.Join(" ", sections)}), placed out of home: «{string.Join(" ", away)}»; layout places «{Placed(l)}»");
    }

    [Fact]
    public void A_section_taken_out_is_a_panel_and_going_home_takes_it_back()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Simulation, new WbDropZone(WbZone.Left), Registry);
        Assert.True(!WorkbenchOps.IsAtHome(l, WbPanelIds.Simulation, Registry) && WorkbenchOps.Locate(l, WbPanelIds.Simulation)?.Zone == WbZone.Left,
            $"the simulation moved to the left column should be a panel there, out of the inspector; layout places «{Placed(l)}»");

        var back = WorkbenchOps.SendHome(l, WbPanelIds.Simulation, Registry);
        Assert.True(WorkbenchOps.IsAtHome(back, WbPanelIds.Simulation, Registry) && WorkbenchOps.Locate(back, WbPanelIds.Inspector) is not null,
            $"sent home, the simulation should leave the layout (drawn in the inspector again) and the inspector stay placed; layout places «{Placed(back)}»");
        Assert.True(WorkbenchLayoutJson.Same(back, Factory()),
            $"taking a section out and sending it home should give the layout it started from; got «{WorkbenchLayoutJson.Write(back)}»");
    }

    [Fact]
    public void A_section_survives_the_saved_layout_where_it_was_placed()
    {
        var l = WorkbenchOps.Move(Factory(), WbPanelIds.Files, new WbDropFloat(0.1, 0.1, 0.3, 0.5), Registry);
        var (read, problem) = WorkbenchLayoutJson.Read(WorkbenchLayoutJson.Write(l), Registry);
        Assert.True(read is not null && WorkbenchOps.Locate(read, WbPanelIds.Files)?.Float is not null,
            $"a floating section should read back floating; problem {problem?.Reason ?? "none"}, layout places «{(read is null ? "nothing" : Placed(read))}»");
    }

    [Fact]
    public void Going_home_is_only_for_sections_and_a_section_at_home_stays_the_same_layout()
    {
        var l = Factory();
        var ex = Assert.Throws<ArgumentException>(() => WorkbenchOps.SendHome(l, WbPanelIds.Waves, Registry));
        Assert.True(ex.Message.Contains("'waves'") && ex.Message.Contains("not a section"),
            $"sending a panel that is not a section home should say which panel and why; got «{ex.Message}»");
        Assert.True(ReferenceEquals(WorkbenchOps.SendHome(l, WbPanelIds.Files, Registry), l),
            "sending home a section that already is at home should change nothing (the same layout back, so no draft starts)");
    }

    [Fact]
    public void Hiding_a_section_is_per_view_like_a_panel()
    {
        var l = WorkbenchOps.SetShown(Factory(), EditorView.Code, WbPanelIds.Resources, false, Registry);
        Assert.True(!WorkbenchOps.IsShown(l, EditorView.Code, WbPanelIds.Resources, Registry)
                    && WorkbenchOps.IsShown(l, EditorView.Blocks, WbPanelIds.Resources, Registry),
            $"the resources hidden in Code should still show in Blocks; hidden: {string.Join(" ; ", l.Hidden.Select(h => $"{h.Key}: {string.Join(" ", h.Value)}"))}");
    }

    [Fact]
    public void A_section_needs_a_registered_home()
    {
        var ex = Assert.Throws<ArgumentException>(() => new WorkbenchPanelRegistry(
        [
            new(WbPanelIds.Design, "T", IconName.Diagram3, WbZone.Left),
            new("orphan", "T", IconName.Box, WbZone.Left, Home: "nowhere"),
        ]));
        Assert.True(ex.Message.Contains("'orphan'") && ex.Message.Contains("'nowhere'"),
            $"a section whose home is not registered should be refused naming both; got «{ex.Message}»");
    }
}
