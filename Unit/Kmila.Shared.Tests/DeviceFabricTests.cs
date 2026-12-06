using System.IO;
using System.Linq;
using System.Text.Json;
using Interpreter.Synthesis;
using Kmila.Shared.Models;

namespace Kmila.Shared.Tests;

// The device catalog's fabric profiles (v3.2.6 L1). The resource estimate reads what a family's
// fabric offers (LUT inputs, carry chain, flip-flop pins, block RAM, multipliers) from the
// device JSON, never from the family's name: every bundled device declares the block, and the
// iCE40 HX one is the profile `lutcheck` compares with yosys synth_ice40.
public class DeviceFabricTests
{
    private static readonly string DevicesDir = Path.Combine(AppContext.BaseDirectory, "Devices");

    private static (string File, FPGA Device)[] Devices() => Directory.GetFiles(DevicesDir, "*.json")
        .OrderBy(f => f, StringComparer.Ordinal)
        .Select(f => (Path.GetFileName(f), JsonSerializer.Deserialize<FPGA>(File.ReadAllText(f))
            ?? throw new InvalidDataException($"{f} deserializes to null: it is not a device JSON")))
        .ToArray();

    [Fact]
    public void Every_bundled_device_declares_its_fabric()
    {
        var devices = Devices();
        Assert.True(devices.Length == 34, $"expected the 34 bundled devices in {DevicesDir}, found {devices.Length}");
        var missing = devices.Where(d => d.Device.Fabric is null).Select(d => d.File).ToList();
        Assert.True(missing.Count == 0, $"devices without a 'fabric' block (they would fall back to the generic profile): {string.Join(", ", missing)}");
        foreach (var (file, device) in devices)
        {
            var profile = device.FabricProfile();
            Assert.True(profile.LutInputs is 4 or 6, $"{file}: lut_inputs = {profile.LutInputs}, expected 4 or 6 (the bundled families)");
            Assert.True(profile.BramBits > 0, $"{file}: bram_bits = {profile.BramBits}, expected the size of one block RAM (every bundled family has one)");
            bool hasDsp = device.Resources?.DspSlices is > 0;
            Assert.True(hasDsp == profile.DspWidth > 0,
                $"{file}: dsp_width = {profile.DspWidth} but the device declares {device.Resources?.DspSlices} DSP slices; a family with multipliers has a width, one without has 0");
        }
    }

    [Fact]
    public void Ice40_hx_devices_match_the_profile_lutcheck_compares_with_yosys()
    {
        var hx = Devices().Where(d => d.Device.Family == "iCE40 HX").ToList();
        Assert.True(hx.Count == 3, $"expected iCE40HX1K/4K/8K, found {hx.Count}: {string.Join(", ", hx.Select(d => d.File))}");
        foreach (var (file, device) in hx)
            Assert.True(device.FabricProfile() == FabricProfile.Ice40Hx,
                $"{file}: its fabric profile {device.FabricProfile()} differs from FabricProfile.Ice40Hx {FabricProfile.Ice40Hx}, the profile lutcheck compares with yosys synth_ice40");
    }

    [Fact]
    public void A_device_without_a_fabric_block_uses_the_generic_profile()
    {
        var device = new FPGA { Model = "custom", Family = "custom" };
        Assert.True(device.FabricProfile() == FabricProfile.Default,
            $"a device without a 'fabric' block gave {device.FabricProfile()}, expected the generic profile {FabricProfile.Default}");
    }

    [Fact]
    public void A_fabric_block_without_lut_inputs_is_reported_with_the_family_and_the_fix()
    {
        var device = new FPGA { Model = "custom", Family = "MyFamily", Fabric = new FPGAFabric() };
        var ex = Assert.Throws<InvalidOperationException>(() => device.FabricProfile());
        Assert.True(ex.Message.Contains("MyFamily", StringComparison.Ordinal) && ex.Message.Contains("lut_inputs = 0", StringComparison.Ordinal),
            $"the error must name the family and the value it read; it said: {ex.Message}");
    }
}
