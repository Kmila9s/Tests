using System.IO;
using System.Linq;
using Interpreter.Synthesis;
using Kmila.Shared.Models;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

// UI1 L (rule 28): the Editor's resource estimate uses the target FPGA's fabric. The build reads
// the hierarchy on the fabric it was given, and ProgramBuilder.HierarchyFor answers for another
// fabric (the FPGA changed after the build) by reading the same sources again for it, without a
// new build. A 6-input AND is the probe: two 4-input LUTs, one 6-input LUT.
public class BuildFabricTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity and6 is
            port (a, b, c, d, e, f : in std_logic; y : out std_logic);
        end entity;

        architecture rtl of and6 is
        begin
            y <= a and b and c and d and e and f;
        end architecture;
        """;

    private static readonly FabricProfile Lut6 = FabricProfile.Default with { Family = "lut6 probe", LutInputs = 6 };

    [Fact]
    public async Task The_build_estimates_on_its_fabric_and_another_fabric_is_read_again_for_it()
    {
        var project = Path.Combine(Path.GetTempPath(), $"kmila_fabric_{Guid.NewGuid():N}");
        Directory.CreateDirectory(project);
        try
        {
            File.WriteAllText(Path.Combine(project, "and6.vhd"), Design);
            using var builder = new ProgramBuilder();
            var file = new ProjectFile { FileName = "and6.vhd", Project = new Project { BasePath = project } };
            Assert.True(await builder.BuildAsync(file, fabric: FabricProfile.Default),
                $"the project should build; diagnostics: [{string.Join(" | ", builder.Design?.Diagnostics.Select(d => d.Message) ?? [])}]");

            var built = builder.Hierarchy ?? throw new Xunit.Sdk.XunitException("a successful build should leave its hierarchy");
            Assert.True(ReferenceEquals(builder.HierarchyFor(FabricProfile.Default), built),
                "on the build's own fabric HierarchyFor should give the build's hierarchy, not read the sources again");

            var other = builder.HierarchyFor(Lut6) ?? throw new Xunit.Sdk.XunitException("HierarchyFor(LUT6) gave null after a build");
            Assert.False(ReferenceEquals(other, built), "on another fabric HierarchyFor should read the sources again for it");
            Assert.True(ReferenceEquals(builder.HierarchyFor(Lut6), other), "the hierarchy for the other fabric should be kept, not read on every call");

            var top = built.Find("and6") ?? throw new Xunit.Sdk.XunitException("the build's hierarchy has no unit 'and6'");
            int luts4 = built.HierarchicalOf(top).LUTs, luts6 = other.HierarchicalOf(top).LUTs;
            Assert.True(luts4 == 2 && luts6 == 1,
                $"a 6-input AND should take 2 LUTs on 4-input LUTs and 1 on 6-input LUTs; got LUT4={luts4}, LUT6={luts6}");

            Assert.True(await builder.BuildAsync(file, fabric: Lut6), "the second build should succeed");
            Assert.True(ReferenceEquals(builder.HierarchyFor(Lut6), builder.Hierarchy),
                "after building on LUT6 its hierarchy is the build's own (the one read for the earlier FPGA change is dropped)");
        }
        finally
        {
            try { Directory.Delete(project, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary folder is harmless */ }
        }
    }

    [Fact]
    public async Task Another_fabric_prices_the_build_units_without_reading_the_sources_again()
    {
        var project = Path.Combine(Path.GetTempPath(), $"kmila_fabric_{Guid.NewGuid():N}");
        Directory.CreateDirectory(project);
        try
        {
            string source = Path.Combine(project, "and6.vhd");
            File.WriteAllText(source, Design);
            using var builder = new ProgramBuilder();
            var file = new ProjectFile { FileName = "and6.vhd", Project = new Project { BasePath = project } };
            Assert.True(await builder.BuildAsync(file, fabric: FabricProfile.Default),
                $"the project should build; diagnostics: [{string.Join(" | ", builder.Design?.Diagnostics.Select(d => d.Message) ?? [])}]");

            // v3.2.8 S6: the fabric only prices the netlists, so the build's units serve any FPGA.
            File.Delete(source);
            var other = builder.HierarchyFor(Lut6) ?? throw new Xunit.Sdk.XunitException("HierarchyFor(LUT6) gave null after a build");
            var top = other.Find("and6")
                ?? throw new Xunit.Sdk.XunitException($"with the source gone, the LUT6 hierarchy should still have the build's unit 'and6'; it has [{string.Join(", ", other.Units.Select(u => u.Entity.Name))}] and diagnostics [{string.Join(" | ", other.Diagnostics.Select(d => d.Message))}]");
            int luts6 = other.HierarchicalOf(top).LUTs;
            Assert.True(luts6 == 1, $"a 6-input AND priced on 6-input LUTs should take 1 LUT; got {luts6}");
        }
        finally
        {
            try { Directory.Delete(project, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary folder is harmless */ }
        }
    }
}
