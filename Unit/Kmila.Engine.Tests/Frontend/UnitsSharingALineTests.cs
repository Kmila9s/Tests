using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>M22: a design unit may follow another statement on its line, as GHDL accepts; a comment with the same words is not one.</summary>
public sealed class UnitsSharingALineTests : IDisposable
{
    private const string Ieee = "library ieee; use ieee.std_logic_1164.all;";
    private const string Ports = "port (a : in std_logic; y : out std_logic); end;";
    private const string Body = "\narchitecture r of t is begin y <= a; end;\n";

    private readonly string _folder = Directory.CreateTempSubdirectory("kmila-shared-line-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("after use", Ieee + " entity t is " + Ports + Body)]
    [InlineData("everything on one line", Ieee + " entity t is " + Ports + " architecture r of t is begin y <= a; end;")]
    [InlineData("after an architecture", Ieee + "\nentity h is " + Ports + "\narchitecture r of h is begin y <= a; end; " + Ieee + " entity t is " + Ports + Body)]
    [InlineData("a package after use", Ieee + " package p is constant c : std_logic := '1'; end;\nuse work.p.all; " + Ieee + " entity t is " + Ports
        + "\narchitecture r of t is begin y <= a and c; end;\n")]
    public void A_unit_that_shares_its_line_loads(string what, string source)
    {
        string path = Path.Combine(_folder, "t.vhd");
        File.WriteAllText(path, source);
        var result = new VhdlFrontend().LoadDesign(new DesignRequest { Files = [path], Entry = "t", EntryIsExplicit = true });
        var failure = Record.Exception(result.ThrowIfFailed);
        Assert.True(failure is null, $"{what}: GHDL accepts this source and Kmila does not load it: {failure?.Message}\n{source}");
        var errors = result.Diagnostics.Where(d => d.Message.Contains("not found", StringComparison.Ordinal)).Select(d => d.Message).ToList();
        Assert.True(errors.Count == 0, $"{what}: every unit is in the file, but the load says: {string.Join("; ", errors)}\n{source}");
    }

    [Fact]
    public void A_package_that_shares_its_line_is_declared_and_its_text_found()
    {
        const string Package = "package p is constant c : integer := 1; end p;";
        var names = new VhdlFrontend().DeclaredLibraryUnits("-- old; package q is\n" + Ieee + " " + Package);
        Assert.True(names.SequenceEqual(["p"]), $"expected only \"p\" (\"q\" is in a comment); got: {string.Join(", ", names)}");
        string? text = new VhdlFrontend().LibraryUnitText("-- old; package p is\n" + Ieee + " " + Package, "p");
        Assert.True(text?.Trim() == Package, $"expected \"{Package}\"; got \"{text}\"");
    }
}
