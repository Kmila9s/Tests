using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Waveform;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// UI1-D3: one trace geometry for the waveform viewer and the exported image, in
// two styles. Kmila's style must draw what the viewer drew before; the classic
// style draws a bus as one hexagon per value (GTKWave/Surfer look).
// ─────────────────────────────────────────────────────────────────────────────
public class WaveTraceGeometryTests
{
    private static readonly TracePaint Paint = new(Stroke: "#3c82f6", Text: "#111111", Unknown: "#f59e0b", Error: "#dc2626");

    private static WaveformSignal Bit(string name, params (long T, double? V)[] changes) => new()
    {
        Name = name,
        DataType = "std_logic",
        PortType = "IN",
        Transitions = changes.Select(c => WaveformTransition.AtFs(WaveformData.StartOfNs(c.T), c.V, null)).ToList(),
    };

    private static WaveformSignal Bus(string name, params (long T, double? V, string Label)[] changes) => new()
    {
        Name = name,
        DataType = "std_logic_vector",
        BitWidth = 4,
        PortType = "OUT",
        Transitions = changes.Select(c => WaveformTransition.AtFs(WaveformData.StartOfNs(c.T), c.V, c.Label)).ToList(),
    };

    /// <summary>Draws the whole run [0, endNs] in a 400×40 box, as the viewer does (entry = first change).</summary>
    private static string Draw(WaveStyle style, WaveformSignal s, long endNs = 40, double width = 400, double height = 40)
    {
        var sb = new StringBuilder();
        var entry = s.Transitions[0];
        var inside = s.Transitions.Where(t => t.TimeNs > 0 && t.TimeNs <= endNs).ToList();
        WaveTraceGeometry.AppendTraceFs(sb, style, s, entry, haveEntry: entry.TimeNs <= 0, inside, 0, WaveformData.StartOfNs(endNs),
            new TraceBox(0, 0, width, height), Paint, t => t.Label);
        return sb.ToString();
    }

    private static void AssertHas(string svg, string part, string because) =>
        Assert.True(svg.Contains(part, StringComparison.Ordinal),
            $"{because}\n  expected to find: {part}\n  in the SVG:       {svg}");

    private static int Count(string svg, string part) => Regex.Matches(svg, Regex.Escape(part)).Count;

    [Fact]
    public void Kmila_style_draws_a_bit_as_the_viewer_did()
    {
        // 0 → 1 at 10 ns → 0 at 20 ns over 40 ns in 400 units: the old viewer's path, vertex by vertex.
        var svg = Draw(WaveStyle.Kmila, Bit("a", (0, 0), (10, 1), (20, 0)));
        AssertHas(svg, "d=\"M 0 36 L 100 36 L 100 4 L 200 4 L 200 36 L 400 36 \"",
            "Kmila style: step at the levels 4 (1) and 36 (0) of a 40-unit row, ending at the right edge");
        AssertHas(svg, "stroke=\"#3c82f6\" stroke-width=\"2\"", "Kmila style: the signal's colour, 2 units wide");
    }

    [Fact]
    public void Kmila_style_writes_nothing_for_repeated_levels()
    {
        // A decimated window repeats a level (first/min/max/last of a pixel column): no extra vertices.
        var svg = Draw(WaveStyle.Kmila, Bit("a", (0, 0), (5, 0), (10, 1), (15, 1), (20, 0)));
        AssertHas(svg, "d=\"M 0 36 L 100 36 L 100 4 L 200 4 L 200 36 L 400 36 \"",
            "repeated 0 at 5 ns and 1 at 15 ns must not add vertices");
    }

    [Fact]
    public void Kmila_style_draws_an_undefined_bit_dashed()
    {
        var svg = Draw(WaveStyle.Kmila, Bit("a", (0, null), (10, 1)));
        AssertHas(svg, "stroke=\"#f59e0b\" stroke-width=\"2\" stroke-dasharray=\"4 3\"", "undefined stretch: dashed, in the Unknown colour");
    }

    [Fact]
    public void Kmila_style_draws_a_bus_as_a_line_with_its_values()
    {
        var svg = Draw(WaveStyle.Kmila, Bus("q", (0, 0, "0x0"), (10, 1, "0x1")));
        AssertHas(svg, "L 97 20 L 100 4 L 103 20", "Kmila bus: a pinch at the change (10 ns → x 100)");
        AssertHas(svg, "x=\"50\" y=\"24\"", "the leading value is centred in its plateau (0..100)");
        AssertHas(svg, ">0x0</text>", "the leading value is written");
        AssertHas(svg, "x=\"250\" y=\"24\"", "the second value is centred in 100..400");
        Assert.True(Count(svg, "fill-opacity=\"0.12\"") == 0, $"Kmila style draws no hexagons; SVG: {svg}");
    }

    [Fact]
    public void Classic_style_draws_one_hexagon_per_bus_value_with_the_value_inside()
    {
        // 0x0 then 0x1, with a repeated 0x1 (decimation) that must merge into the same hexagon.
        var svg = Draw(WaveStyle.Classic, Bus("q", (0, 0, "0x0"), (10, 1, "0x1"), (25, 1, "0x1")));
        Assert.True(Count(svg, "fill-opacity=\"0.12\"") == 2,
            $"expected 2 hexagons (0x0 and 0x1, the repeated 0x1 merged), found {Count(svg, "fill-opacity=\"0.12\"")}; SVG: {svg}");
        AssertHas(svg, "M 0 20 L 4 7.6 L 96 7.6 L 100 20 L 96 32.4 L 4 32.4 Z",
            "first hexagon: 0..100 with a chamfer of min(4, width/3) = 4, top and bottom at 19 % of the 40-unit height");
        AssertHas(svg, ">0x0</text>", "the value is written inside its hexagon");
        AssertHas(svg, ">0x1</text>", "the second value is written inside its hexagon");
    }

    private static WaveformSignal Enum(string name, params (long T, string Literal)[] changes) => new()
    {
        Name = name,
        DataType = "enum",
        BitWidth = 2,
        PortType = "INTERNAL",
        Transitions = changes.Select(c => WaveformTransition.AtFs(WaveformData.StartOfNs(c.T), null, c.Literal)).ToList(),
    };

    [Theory]
    [InlineData(WaveStyle.Kmila)]
    [InlineData(WaveStyle.Classic)]
    public void An_enumeration_is_drawn_as_a_lane_with_its_literals_never_as_undefined(WaveStyle style)
    {
        // UI2-B3: an enumeration has no chart number; its literal says its value.
        var svg = Draw(style, Enum("state", (0, "idle"), (10, "run")));
        AssertHas(svg, ">idle</text>", $"{style}: the first literal is written as declared");
        AssertHas(svg, ">run</text>", $"{style}: the second literal is written as declared");
        Assert.True(!svg.Contains("#dc2626", StringComparison.Ordinal) && !svg.Contains("#f59e0b", StringComparison.Ordinal),
            $"{style}: a value with a literal is known, so nothing is drawn in the Error or Unknown colour; SVG: {svg}");
    }

    [Theory]
    [InlineData(WaveStyle.Kmila)]
    [InlineData(WaveStyle.Classic)]
    public void A_literal_wider_than_its_plateau_is_not_written(WaveStyle style)
    {
        // UI2-B3: 40 ns over 100 units → 2.5 units per ns. «wait_for_grant» (14 characters) does not
        // fit in the 25-unit plateau 10..20 ns, so it is not written over its neighbours; «idle»
        // fits in the 25 units before it (Kmila style needs at least 24) and «run» in the 50 after.
        var s = Enum("state", (0, "idle"), (10, "wait_for_grant"), (20, "run"));
        var svg = Draw(style, s, endNs: 40, width: 100);
        Assert.True(!svg.Contains(">wait_for_grant</text>", StringComparison.Ordinal),
            $"{style}: a 14-character literal is not written in a 25-unit plateau; SVG: {svg}");
        AssertHas(svg, ">run</text>", $"{style}: a literal that fits its plateau is still written");
    }

    [Fact]
    public void Classic_style_outlines_an_undefined_value_in_the_error_colour()
    {
        var svg = Draw(WaveStyle.Classic, Bus("q", (0, null, "UUUU"), (20, 3, "0x3")));
        AssertHas(svg, "fill=\"none\" stroke=\"#dc2626\" stroke-width=\"1.3\" stroke-dasharray=\"3 3\"",
            "undefined value: no fill, dashed outline in the Error colour");
        AssertHas(svg, "fill=\"#dc2626\">UUUU</text>", "its text is in the Error colour too");
    }

    [Fact]
    public void Classic_style_merges_values_too_dense_to_read_into_a_block()
    {
        // 40 values in 40 ns over 40 units: 1 unit each, under the 3-unit limit.
        var changes = Enumerable.Range(0, 40).Select(i => ((long)i, (double?)(i % 16), $"0x{i % 16:X}")).ToArray();
        var svg = Draw(WaveStyle.Classic, Bus("q", changes), endNs: 40, width: 40);
        AssertHas(svg, "fill-opacity=\"0.35\"", "dense values become one filled block");
        Assert.True(Count(svg, "fill-opacity=\"0.12\"") == 0,
            $"no hexagon is drawn for values 1 unit wide; found {Count(svg, "fill-opacity=\"0.12\"")}; SVG: {svg}");
    }

    [Fact]
    public void Classic_style_fills_under_a_one_but_not_under_a_clock()
    {
        var data = Bit("a", (0, 0), (10, 1), (20, 0));
        AssertHas(Draw(WaveStyle.Classic, data), "fill-opacity=\"0.1\"", "a 1 of a data bit has a faint fill");

        var clk = Bit("clk", (0, 0), (10, 1), (20, 0));
        var svg = Draw(WaveStyle.Classic, clk);
        Assert.False(svg.Contains("fill-opacity=\"0.1\"", StringComparison.Ordinal),
            $"a clock gets no fill (it would only flicker); SVG: {svg}");
        AssertHas(svg, "stroke-width=\"1.6\"", "classic bits are drawn thinner (1.6)");
    }

    [Fact]
    public void Coordinates_use_a_dot_whatever_the_culture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-MX");
            var svg = Draw(WaveStyle.Classic, Bus("q", (0, 0, "0x0"), (10, 1, "0x1")));
            AssertHas(svg, "L 4 7.6", "SVG coordinates need a decimal point, not the culture's comma");
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Colours_follow_the_direction_and_in_classic_style_buses_keep_theirs()
    {
        var bus = Bus("q", (0, 0, "0x0"));
        Assert.True(WaveTraceGeometry.ColorFor(bus, WaveStyle.Kmila) == "#a855f7",
            $"Kmila style: every bus is purple; got {WaveTraceGeometry.ColorFor(bus, WaveStyle.Kmila)}");
        Assert.True(WaveTraceGeometry.ColorFor(bus, WaveStyle.Classic) == "#f59e0b",
            $"classic style: an OUT bus is amber like any output; got {WaveTraceGeometry.ColorFor(bus, WaveStyle.Classic)}");
        var clk = Bit("clk", (0, 0));
        Assert.True(WaveTraceGeometry.ColorFor(clk, WaveStyle.Classic) == "#10b981",
            $"a clock is green in both styles; got {WaveTraceGeometry.ColorFor(clk, WaveStyle.Classic)}");
    }

    [Fact]
    public void The_exported_image_follows_the_style_and_the_number_base()
    {
        var data = new WaveformData
        {
            TotalFs = 40 * 1_000_000UL,
            Signals = { Bus("q", (0, 0, "0x0"), (10, 9, "0x9")) },
        };

        var kmila = WaveformExporter.BuildSvgFs(data, 0, WaveformData.StartOfNs(40), 400, includeClock: true, title: "t");
        AssertHas(kmila, ">0x9</text>", "by default the export writes the stored label");
        Assert.True(Count(kmila, "fill-opacity=\"0.12\"") == 0, $"by default the export uses Kmila's style; SVG: {kmila}");

        var classic = WaveformExporter.BuildSvgFs(data, 0, WaveformData.StartOfNs(40), 400, includeClock: true, title: "t",
            style: WaveStyle.Classic, label: (_, t) => t.Value is { } v ? ((int)v).ToString(CultureInfo.InvariantCulture) : null);
        Assert.True(Count(classic, "fill-opacity=\"0.12\"") == 2,
            $"classic export: one hexagon per value; found {Count(classic, "fill-opacity=\"0.12\"")}; SVG: {classic}");
        AssertHas(classic, ">9</text>", "the export writes the value in the base the viewer shows (decimal here)");
    }
}
