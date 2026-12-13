using System.Text.RegularExpressions;
using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI1-E: the Visual editor's widget kinds (<see cref="KvizWidgetKinds"/>, the one place that
/// names them and says what a new one starts as) and the transport's steps through a run's
/// frames (<see cref="FrameRing.Neighbor"/>, <see cref="VisualRunCoordinator.Show"/>).
/// </summary>
public class VisualEditorTests
{
    // ── Widget kinds ───────────────────────────────────────────────────────

    public static TheoryData<string> Kinds()
    {
        var data = new TheoryData<string>();
        foreach (var k in KvizWidgetKinds.All) data.Add(k.Type);
        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_new_widget_has_pins_in_both_modes_and_starts_raw(string type)
    {
        var kind = KvizWidgetKinds.Of(type);
        Assert.True(kind is not null, $"KvizWidgetKinds.Of(\"{type}\") returned null although All lists it");
        var c = kind!.Spawn();

        var simple = KvizWidgetCatalog.PinsOf(c, advanced: false).Select(p => p.Name).ToList();
        var advanced = KvizWidgetCatalog.PinsOf(c, advanced: true).Select(p => p.Name).ToList();
        Assert.True(simple.Count > 0 && advanced.Count > 0,
            $"a new «{type}» must have pins to wire; KvizWidgetCatalog gives {simple.Count} in Simple and {advanced.Count} in Advanced " +
            "(a type the catalog does not know has none)");

        var mode = KvizWidgetCatalog.StoredMode(c);
        Assert.False(KvizWidgetCatalog.IsExpertMode(type, mode),
            $"a new «{type}» must start on its raw, pin-level mode so beginners wire real device pins; it starts on the Expert mode «{mode}»");
        Assert.True(c.Bindings.Count == 0, $"a new «{type}» must start unwired; it has {c.Bindings.Count} bindings: {string.Join(", ", c.Bindings.Keys)}");
        Assert.True(KvizWidgetCatalog.Sanitize(new KvizDoc { Components = [c] }, advanced: false) == 0,
            $"sanitizing a new «{type}» must drop nothing");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_new_widget_gets_a_fresh_id_with_its_kind_prefix(string type)
    {
        var kind = KvizWidgetKinds.Of(type)!;
        var a = kind.Spawn();
        var b = kind.Spawn();

        Assert.True(Regex.IsMatch(a.Id, $"^{Regex.Escape(kind.IdPrefix)}-[0-9a-f]{{6}}$"),
            $"a new «{type}» id must be «{kind.IdPrefix}-» and six hex digits; got «{a.Id}»");
        Assert.True(a.Id != b.Id, $"two new «{type}» widgets got the same id «{a.Id}»");
        Assert.True((a.Position.X, a.Position.Y) == (kind.X, kind.Y),
            $"a new «{type}» must land at its kind's place ({kind.X}, {kind.Y}); it landed at ({a.Position.X}, {a.Position.Y})");
        Assert.True(!ReferenceEquals(a.Config, b.Config) && !ReferenceEquals(a.Position, b.Position),
            $"two new «{type}» widgets must not share their configuration or position objects");
    }

    [Fact]
    public void The_kinds_are_unique_and_fill_every_palette_family()
    {
        var dupes = KvizWidgetKinds.All.GroupBy(k => k.Type).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dupes.Count == 0, $"a widget type is listed twice in KvizWidgetKinds.All: {string.Join(", ", dupes)}");

        var empty = KvizWidgetKinds.Groups.Where(g => KvizWidgetKinds.All.All(k => k.Group != g)).ToList();
        Assert.True(empty.Count == 0, $"every palette family must hold a widget; empty: {string.Join(", ", empty)}");

        Assert.True(KvizWidgetKinds.Of("no-such-widget") is null, "Of() of an unknown type must be null");
        Assert.True(KvizWidgetKinds.IconOf("no-such-widget") == BlazorBootstrap.IconName.Gear,
            $"an unknown type's glyph must be the gear; got {KvizWidgetKinds.IconOf("no-such-widget")}");
    }

    [Fact]
    public void A_widget_is_named_with_what_tells_it_apart()
    {
        // The dictionary lookup echoes its key, with a slot where the real text has one.
        static string T(string key) => key switch
        {
            "VISUAL_WIRING_ROW_LED" => "LED ({0})",
            "VISUAL_WIRING_ROW_BUTTON" => "Button «{0}»",
            _ => key,
        };
        var led = KvizWidgetKinds.Of("led")!.Spawn();
        var button = KvizWidgetKinds.Of("button")!.Spawn();
        var lcd = KvizWidgetKinds.Of("lcd-hd44780")!.Spawn();
        var unknown = new KvizComponent { Id = "x-1", Type = "no-such-widget" };

        var got = (KvizWidgetKinds.DisplayName(led, false, T), KvizWidgetKinds.DisplayName(button, false, T),
                   KvizWidgetKinds.DisplayName(lcd, false, T), KvizWidgetKinds.DisplayName(unknown, false, T));
        var expected = ("LED (VISUAL_MATRIX_COLOR_RED)", "Button «BTN»", "VISUAL_PALETTE_LCD", "no-such-widget");
        Assert.True(got == expected, $"expected the names {expected}; got {got}");
    }

    // ── The transport's steps through the frames ───────────────────────────

    private static FrameRing Ring(int capacity, params ulong[] ticks)
    {
        var ring = new FrameRing(capacity);
        foreach (var t in ticks) ring.Push(new VisualFrame(t, new Dictionary<string, string> { ["q"] = t.ToString() }));
        return ring;
    }

    [Theory]
    // Frames 0, 2, 5, 9: ticks need not be consecutive.
    [InlineData(5UL, -1, 2UL)]
    [InlineData(5UL, +1, 9UL)]
    [InlineData(3UL, -1, 2UL)]   // a tick between two frames
    [InlineData(3UL, +1, 5UL)]
    [InlineData(0UL, -1, null)]  // nothing before the oldest
    [InlineData(9UL, +1, null)]  // nothing after the newest
    [InlineData(12UL, -1, 9UL)]  // past the newest, a step back lands on it
    [InlineData(5UL, 0, null)]   // no direction, no step
    public void A_step_lands_on_the_next_captured_frame(ulong from, int direction, ulong? expected)
    {
        var ring = Ring(10, 0, 2, 5, 9);
        var got = ring.Neighbor(from, direction)?.Tick;
        Assert.True(got == expected,
            $"Neighbor({from}, {direction}) over frames 0, 2, 5, 9: expected {expected?.ToString() ?? "none"}, got {got?.ToString() ?? "none"}");
    }

    [Fact]
    public void A_step_stays_inside_the_frames_the_ring_still_keeps()
    {
        // Capacity 3 after 1..5: the ring keeps 3, 4 and 5.
        var ring = Ring(3, 1, 2, 3, 4, 5);
        var got = (ring.Neighbor(3, -1)?.Tick, ring.Neighbor(4, -1)?.Tick, ring.Neighbor(4, +1)?.Tick, ring.Neighbor(5, +1)?.Tick);
        Assert.True(got == (null, 3UL, 5UL, null),
            $"over the kept frames 3, 4, 5: expected (none, 3, 5, none) for back from 3, back from 4, forward from 4, forward from 5; got {got}");
        Assert.True(new FrameRing(4).Neighbor(0, +1) is null, "an empty ring has no step");
    }

    private const string OneOutput = """
        entity vr_show is
          port (q : out bit);
        end entity;
        architecture a of vr_show is
        begin
          q <= '1';
        end architecture;
        """;

    [Fact]
    public void A_shown_frame_is_what_the_widgets_read_until_resume()
    {
        using var run = new VisualRunCoordinator(TestDesigns.LoadTop(OneOutput));
        var live = run.LatestPortValue("q");

        run.Show(new VisualFrame(7, new Dictionary<string, string> { ["q"] = "0110" }));
        var shown = (run.ShownTick, run.LatestPortValue("q"), run.LatestSlicedValue("q[1]"));
        Assert.True(shown == (7UL, "0110", "1"),
            $"while frame 7 is shown the widgets must read it: expected (7, \"0110\", \"1\") for the tick, q and q[1]; got {shown}");

        run.Resume();
        var after = (run.ShownTick, run.LatestPortValue("q"));
        Assert.True(after == (null, live),
            $"Resume must return the widgets to the live values: expected (none, \"{live}\"); got ({after.Item1?.ToString() ?? "none"}, \"{after.Item2}\")");
    }
}
