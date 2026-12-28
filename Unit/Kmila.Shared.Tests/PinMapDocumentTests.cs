using Kmila.Shared.Services.Board;

namespace Kmila.Shared.Tests;

/// <summary>UI2-G2 (P21): the pin map as the «Placa» tab edits it, in place, keeping what it does not show.</summary>
public sealed class PinMapDocumentTests
{
    private static readonly BoardBlockType Uart = new("kmila_uart", "a UART", [new("tx", true), new("rx", false)]);

    private static readonly BoardDesign Probe = new("probe",
        [new("clk", true, false, 1, 0, 0), new("leds", false, true, 3, 0, 2), new("n_rst", true, false, 1, 0, 0)],
        [new("u_uart", "kmila_uart"), new("u_sub", "counter")]);

    [Fact]
    public void A_new_map_has_a_binding_per_bit_the_clock_on_the_timer_and_each_block_with_its_pins()
    {
        var map = PinMapDocument.New("esp32-devkitc", Probe, [Uart], "clk");
        Assert.Equal("esp32-devkitc", map.Board);
        Assert.True(map.Bindings.Select(b => $"{b.Port}:{b.Dir}").SequenceEqual(["leds[0]:out", "leds[1]:out", "leds[2]:out", "n_rst:in"]),
            $"one binding per bit of every port but the clock, with its direction; got {string.Join(", ", map.Bindings.Select(b => $"{b.Port}:{b.Dir}"))}");
        Assert.True(map.Clock is { Port: "clk", Source: "timer", Hz: 1 }, $"the clock on the board's timer at 1 Hz; got {map.Clock}");
        Assert.True(map.BlockPins.Select(p => $"{p.Instance}.{p.Role}").SequenceEqual(["u_uart.tx", "u_uart.rx"]),
            $"only the kmila_* instance, with its pins to choose; got {string.Join(", ", map.BlockPins.Select(p => $"{p.Instance}.{p.Role}"))}");
    }

    [Fact]
    public void Editing_a_pin_keeps_what_the_tab_does_not_show()
    {
        var (map, error) = PinMapDocument.Parse("""
            { "board": "esp32-devkitc",
              "bindings": [ { "port": "n_rst", "pin": "", "dir": "in", "activeLow": true, "pull": "up" } ],
              "clock": { "port": "clk", "source": "timer", "hz": 2 },
              "displays": [ { "type": "seven-segment" } ] }
            """);
        Assert.True(map is not null, $"the map should parse; error: {error}");
        map!.SetBindingPin(0, "BOOT");
        map.SetBlockPin("u_uart", "tx", "GPIO4");
        map.SetClockHz(4);
        string text = map.ToText();
        var (again, _) = PinMapDocument.Parse(text);
        Assert.True(again!.Bindings[0].Pin == "BOOT" && again.Clock!.Hz == 4 && again.BlockPins.Single() == new MapBlockPin("u_uart", "tx", "GPIO4"),
            $"the edits should be saved; got:\n{text}");
        foreach (string kept in new[] { "\"activeLow\": true", "\"pull\": \"up\"", "\"displays\"", "\"seven-segment\"" })
            Assert.True(text.Contains(kept, StringComparison.Ordinal), $"the map should keep {kept}, which the tab does not show; got:\n{text}");
    }

    [Theory]
    [InlineData("{ \"board\": ", "not valid JSON")]
    [InlineData("{ \"bindings\": [] }", "no \"board\"")]
    [InlineData("[1, 2]", "no \"board\"")]
    public void What_is_not_a_map_says_why(string json, string why)
    {
        var (map, error) = PinMapDocument.Parse(json);
        Assert.True(map is null && error is not null && error.Contains(why, StringComparison.Ordinal),
            $"'{json}' is not a pin map and the reason should say \"{why}\"; got map={map is not null}, error={error}");
        Assert.False(PinMapDocument.IsPinMap(json), $"'{json}' should not be listed as a pin map");
    }
}
