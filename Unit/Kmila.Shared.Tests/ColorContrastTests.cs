using System.Globalization;
using System.Text.RegularExpressions;
using Interpreter.Synthesis;
using Interpreter.Synthesis.Layout;
using Kmila.CLI.Services;
using Kmila.Shared.Components.Schematic;
using Kmila.Shared.Models;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-I4: every text the schematic computes a colour for reads at ≥ 4.5:1 (WCAG AA) on the fill it sits on,
/// whatever hue the palette draws — on screen (the palette) and in the exported SVG. Theme tokens are measured
/// by Tests/ui/contrast.mjs.
/// </summary>
public class ColorContrastTests
{
    private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    [Fact]
    public void Ratios_and_parsing_match_WCAG()
    {
        Assert.True(Math.Abs(ColorContrast.Ratio("#000", "#ffffff") - 21) < 1e-9,
            $"black on white should be 21:1; got {ColorContrast.Ratio("#000", "#ffffff"):0.###}");
        Assert.True(Math.Abs(ColorContrast.Ratio("hsl(0 100% 50%)", "#ff0000") - 1) < 1e-9,
            "hsl(0 100% 50%) should parse as #ff0000 (ratio 1:1 with it)");
        Assert.True(Math.Abs(ColorContrast.Ratio("rgb(255 255 255)", "hsl(0, 0%, 100%)") - 1) < 1e-9,
            "rgb() and comma-separated hsl() should parse alike");
        var err = Assert.Throws<ArgumentException>(() => ColorContrast.TextOn("var(--schematic-cell-bg)"));
        Assert.True(err.Message.Contains("var(--schematic-cell-bg)", StringComparison.Ordinal) && err.Message.Contains("hsl(", StringComparison.Ordinal),
            $"an unmeasurable colour should be named in the error, with what is accepted; got «{err.Message}»");
    }

    [Fact]
    public void TextOn_reads_on_every_colour_of_the_HSL_wheel()
    {
        var bad = new List<string>();
        for (int h = 0; h < 360; h += 5)
            for (int s = 0; s <= 100; s += 10)
                for (int l = 0; l <= 100; l += 5)
                {
                    string bg = $"hsl({h} {s}% {l}%)";
                    string text = ColorContrast.TextOn(bg);
                    double r = ColorContrast.Ratio(bg, text);
                    if (r < ColorContrast.MinimumText) bad.Add($"{bg} → {text} {r:0.00}:1");
                }
        Assert.True(bad.Count == 0, $"TextOn should reach {ColorContrast.MinimumText}:1 on every colour; {bad.Count} do not: {string.Join("; ", bad.Take(10))}");
    }

    private const string Counter = """
        library ieee;
        use ieee.std_logic_1164.all;
        use ieee.numeric_std.all;
        entity cnt is
          port (clk, rst, en : in std_logic; q : out unsigned(3 downto 0); full : out std_logic);
        end entity;
        architecture rtl of cnt is
          signal r : unsigned(3 downto 0) := (others => '0');
        begin
          process (clk) begin
            if rising_edge(clk) then
              if rst = '1' then r <= (others => '0');
              elsif en = '1' then r <= r + 1;
              end if;
            end if;
          end process;
          q <= r;
          full <= '1' when r = 15 and en = '1' else '0';
        end architecture;
        """;

    private static Netlist CounterNetlist()
    {
        string dir = Path.Combine(Path.GetTempPath(), "kmila-contrast-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "cnt.vhd");
            File.WriteAllText(file, Counter);
            return SynthService.Synthesize(file, [], "cnt", elaborate: false).Netlist;
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void The_palette_text_reads_on_its_fill_for_200_seeds()
    {
        var netlist = CounterNetlist();
        Assert.True(netlist.Cells.Count > 3, $"the counter should synthesize to several cells; got {netlist.Cells.Count}");
        var bad = new List<string>();
        for (int seed = 0; seed < 200; seed++)
        {
            var palette = SchematicColourPalette.Generate(netlist, new Random(seed));
            foreach (var (id, c) in palette.Cells)
            {
                double onBody = ColorContrast.Ratio(c.Body, c.Label), onStroke = ColorContrast.Ratio(c.Stroke, c.OnStroke);
                if (onBody < ColorContrast.MinimumText) bad.Add($"seed {seed} cell {id}: label {c.Label} on body {c.Body} {onBody:0.00}:1");
                if (onStroke < ColorContrast.MinimumText) bad.Add($"seed {seed} cell {id}: header text {c.OnStroke} on {c.Stroke} {onStroke:0.00}:1");
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} palette texts are below {ColorContrast.MinimumText}:1: {string.Join("; ", bad.Take(10))}");
    }

    [Theory]
    [InlineData(SchematicRenderMode.Rtl)]
    [InlineData(SchematicRenderMode.Nodes)]
    [InlineData(SchematicRenderMode.Grouped)]
    public void A_colour_export_with_light_cells_has_no_light_text(SchematicRenderMode mode)
    {
        var netlist = CounterNetlist();
        var display = mode == SchematicRenderMode.Raw ? netlist : SchematicSimplifier.SimplifyNetlist(netlist);
        LaidOutNetlist layout = mode.IsBlock()
            ? LayeredLayout.Layout(BlockGraphBuilder.Build(display), groupAware: false, sizeOf: SchematicCellSizing.Block)
            : LayeredLayout.Layout(display, groupAware: true, sizeOf: SchematicCellSizing.GateLevel);
        // Every cell pale yellow: the header that used to carry fixed white text is light too.
        var light = new SchematicColourPalette();
        foreach (var c in layout.Netlist.Cells)
        {
            const string body = "hsl(55 90% 85%)", stroke = "hsl(55 90% 70%)";
            light.Cells[c.Id] = new SchematicCellColours(body, stroke, ColorContrast.TextOn(body), ColorContrast.TextOn(stroke));
        }
        var req = new SchematicExportRequest { Mode = mode, ColorMode = SchematicExportColorMode.Color, Background = SchematicExportBackground.White };
        string svg = SchematicExporter.BuildSvg(SelectionFilter.Full(layout), req, "cnt", light);

        var lightTexts = Regex.Matches(svg, "<text[^>]*fill=\"([^\"]+)\"[^>]*>([^<]*)<")
            .Select(m => (Fill: m.Groups[1].Value, Text: m.Groups[2].Value))
            .Where(t => ColorContrast.CanParse(t.Fill) && ColorContrast.Ratio(t.Fill, "#ffffff") < ColorContrast.MinimumText)
            .ToList();
        Assert.True(lightTexts.Count == 0,
            $"{mode}: with light cells on a white page no text should be light; got {string.Join("; ", lightTexts.Take(8).Select(t => $"«{t.Text}» {t.Fill}"))}");
        Assert.True(svg.Contains(ColorContrast.TextOn("hsl(55 90% 85%)"), StringComparison.Ordinal),
            $"{mode}: the export should draw the cells' text with the palette's computed colour");
    }

    /// <summary>The Grouped containers' tints at their 9 % alpha over each canvas (the export's white and
    /// dark pages, the app's light and dark canvas) with the title colour each one uses.</summary>
    [Theory]
    [InlineData("#ffffff", "#1f2937")] // export, white page
    [InlineData("#0f172a", "#f1f5f9")] // export, dark page
    [InlineData("#fcfdfe", "#0f172a")] // app, light canvas, --text-strong
    [InlineData("#0b1220", "#f8fafc")] // app, dark canvas, --text-strong
    public void Group_titles_read_on_every_group_tint(string canvas, string title)
    {
        var bad = new List<string>();
        foreach (var hue in BlockSkins.GroupHues)
        {
            var rgb = hue.Split(',').Select(v => int.Parse(v, Ci)).ToArray();
            int Mix(int i, int c) => (int)Math.Round(rgb[i] * 0.09 + c * 0.91);
            int cv = Convert.ToInt32(canvas[1..], 16);
            string tint = $"rgb({Mix(0, (cv >> 16) & 255)} {Mix(1, (cv >> 8) & 255)} {Mix(2, cv & 255)})";
            double r = ColorContrast.Ratio(tint, title);
            if (r < ColorContrast.MinimumText) bad.Add($"rgba({hue},.09) over {canvas} = {tint}: {r:0.00}:1");
        }
        Assert.True(bad.Count == 0, $"group titles {title} should reach 4.5:1 on every tint; {string.Join("; ", bad)}");
    }

    [Fact]
    public void Note_text_reads_on_its_colour()
    {
        foreach (var hex in new[] { "#fde68a", "#60a5fa", "#ef4444", "#22c55e", "#a855f7", "#0f172a", "#e2e8f0", "#f97316" })
        {
            string text = AnnotationSkins.ReadableTextColor(hex);
            double r = ColorContrast.Ratio(hex, text);
            Assert.True(r >= ColorContrast.MinimumText, $"a note coloured {hex} gets text {text} at {r.ToString("0.00", Ci)}:1; it should reach 4.5");
        }
    }
}
