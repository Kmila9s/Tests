using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>
/// C25 (v3.2.5): a design whose sources are in more than one language is analysed file by file
/// with each language's front-end and loaded by the front-end of its top unit's language (before:
/// «Mixed-language designs are not supported»). Proven with a test language whose front-end is
/// VHDL's under another extension; the real second language arrives with SystemVerilog (Phase 3).
/// </summary>
public class MixedLanguageTests
{
    private static readonly HdlLanguage TestLanguage = new("kvt", "Kmila test HDL", [".kvt"], "--", "plaintext", false);

    /// <summary>A front-end for <see cref="TestLanguage"/>: VHDL's, reporting the test language.</summary>
    private sealed class TestFrontend : IHdlFrontend
    {
        private readonly IHdlFrontend _vhdl = new VhdlFrontend();
        public HdlLanguage Language => TestLanguage;
        // Loads its files as the VHDL they are, under the VHDL front-end's extension (a translation, as a
        // real second front-end lowers its own language).
        public DesignResult LoadDesign(DesignRequest request, CancellationToken ct = default)
        {
            var dir = Directory.CreateTempSubdirectory("kmila-kvt-").FullName;
            var copies = (request.Files ?? []).Select(f =>
            {
                string copy = Path.Combine(dir, Path.GetFileNameWithoutExtension(f) + ".vhdl");
                File.Copy(f, copy);
                return copy;
            }).ToList();
            try { return _vhdl.LoadDesign(request with { Root = dir, Files = copies }, ct); }
            finally { Directory.Delete(dir, recursive: true); }
        }
        public bool DeclaresTop(string source, string name) => _vhdl.DeclaresTop(source, name);
        public IReadOnlyList<string> DeclaredLibraryUnits(string source) => _vhdl.DeclaredLibraryUnits(source);
        public string? LibraryUnitText(string source, string name) => _vhdl.LibraryUnitText(source, name);
        public IReadOnlyList<string> DiscoverSources(string root, bool recursive = true) =>
            Directory.EnumerateFiles(root, "*.kvt", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).ToList();
        public void ScanSources(DesignLoad load, IEnumerable<string> files, Action<string>? log = null) => _vhdl.ScanSources(load, files, log);
        public ParsedUnit ParseSource(string source, CancellationToken ct = default) => _vhdl.ParseSource(source, ct);
        public ParsedUnit ParseSource(DesignLoad load, string source, CancellationToken ct = default) => _vhdl.ParseSource(load, source, ct);
        public ParsedUnit ParseFile(DesignLoad load, string path, CancellationToken ct = default) => _vhdl.ParseFile(load, path, ct);
        public DesignUnit? PickTop(IEnumerable<DesignUnit> units, string? entry) => _vhdl.PickTop(units, entry);
        public IReadOnlyList<DesignUnit> Roots(IEnumerable<DesignUnit> units) => _vhdl.Roots(units);
        public Interpreter.Vhdl.Analysis.Entity? PickTop(IEnumerable<Interpreter.Vhdl.Analysis.Entity> entities, string? entry) => _vhdl.PickTop(entities, entry);
        public ParsedUnit? SpecializeUnit(DesignLoad load, string source, string unit, IReadOnlyDictionary<string, string> generics, CancellationToken ct = default) =>
            _vhdl.SpecializeUnit(load, source, unit, generics, ct);
        public string? ElaborateSource(IReadOnlyList<string> files, string entry) => _vhdl.ElaborateSource(files, entry);
        public ParsedUnit? Flatten(DesignResult design, string top, CancellationToken ct = default) => _vhdl.Flatten(design, top, ct);
        public Interpreter.Ir.IrValue ParseValue(Interpreter.Ir.IrSignal signal, Interpreter.Ir.IrPath? part, string text) => _vhdl.ParseValue(signal, part, text);
        public Interpreter.Ir.IrPortRef? ResolvePort(Interpreter.Ir.IrDesign design, string path) => _vhdl.ResolvePort(design, path);
        public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(IReadOnlyList<string> files, CancellationToken ct = default) =>
            _vhdl.AnalyzeEach(files, ct);
    }

    private const string Vhdl = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity top is
          port (a : in std_logic; y : out std_logic);
        end entity;
        architecture rtl of top is
        begin
          y <= not a;
        end architecture;
        """;

    private const string Other = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity other is
          port (a, b : in std_logic; y : out std_logic);
        end entity;
        architecture rtl of other is
        begin
          y <= a and b;
        end architecture;
        """;

    [Fact]
    public void A_design_in_two_languages_is_analysed_per_file_and_loaded_by_its_tops_language()
    {
        var registry = HdlRegistry.Default.With(TestLanguage, new TestFrontend());
        var dir = Directory.CreateTempSubdirectory("kmila-mixed-").FullName;
        try
        {
            string top = Path.Combine(dir, "top.vhdl"), other = Path.Combine(dir, "other.kvt");
            File.WriteAllText(top, Vhdl);
            File.WriteAllText(other, Other);
            IReadOnlyList<string> files = [top, other];

            var frontend = registry.ForSources(files);
            var analyzed = frontend.AnalyzeEach(files);
            Assert.True(analyzed.Count == 2 && analyzed.All(a => a.Unit.Error is null),
                $"both files must be analysed by their own front-end without error; got {analyzed.Count}: " +
                string.Join("; ", analyzed.Select(a => $"{Path.GetFileName(a.File)} → {a.Unit.Error?.Message ?? "ok"}")));

            foreach (var (entry, ports) in new[] { ("top", 2), ("other", 3) })
            {
                var design = frontend.LoadDesign(new DesignRequest { Root = dir, Files = files, Entry = entry });
                Assert.True(design.Error is null && design.Ir is { } ir && ir.Name.Equals(entry, StringComparison.OrdinalIgnoreCase) && ir.Ports.Count == ports,
                    $"loading \"{entry}\" must give its own design ({ports} ports) from its language's front-end; " +
                    $"error: {design.Error?.Message ?? "none"}, design: {design.Ir?.Name ?? "none"} with {design.Ir?.Ports.Count} ports");
            }
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private const string GenericPackage = """
        package gp is
          generic (N : natural);
          constant W : natural := N;
        end package;
        """;

    private const string TopOfGenericInstance = """
        package p8 is new work.gp generic map (N => 8);

        library ieee;
        use ieee.std_logic_1164.all;
        use work.p8.all;
        entity top is
          port (a : in std_logic_vector(W - 1 downto 0); y : out std_logic_vector(W - 1 downto 0));
        end entity;
        architecture rtl of top is
        begin
          y <= not a;
        end architecture;
        """;

    [Fact]
    public void A_mixed_design_whose_top_instantiates_a_generic_package_of_another_file_loads_once()
    {
        // v3.3.1 A4 (S5): the owner of the top is found from the text (DeclaresTop), so the design is scanned once, by its
        // owner's load. Before, a throw-away load analysed top.vhdl without the generic packages collected and
        // the instance of work.gp escaped as a ParserException.
        var registry = HdlRegistry.Default.With(TestLanguage, new TestFrontend());
        var dir = Directory.CreateTempSubdirectory("kmila-mixed-gp-").FullName;
        try
        {
            string gp = Path.Combine(dir, "gp.vhdl"), top = Path.Combine(dir, "top.vhdl"), other = Path.Combine(dir, "other.kvt");
            File.WriteAllText(gp, GenericPackage);
            File.WriteAllText(top, TopOfGenericInstance);
            File.WriteAllText(other, Other);
            IReadOnlyList<string> files = [top, gp, other]; // the instance before its generic package: the scan must collect first

            var design = registry.ForSources(files).LoadDesign(new DesignRequest { Root = dir, Files = files, Entry = "top" });
            Assert.True(design.Error is null && design.Ir is { } ir && ir.Name.Equals("top", StringComparison.OrdinalIgnoreCase)
                        && ir.Ports.Count == 2 && ir.Ports.All(p => p.Width == 8),
                $"loading \"top\" (ports of width W = 8 from work.p8, an instance of the generic package of gp.vhdl) must give " +
                $"its design; error: {design.Error?.GetType().Name}: {design.Error?.Message ?? "none"}, design: {design.Ir?.Name ?? "none"} " +
                $"with ports {string.Join(", ", design.Ir?.Ports.Select(p => $"{p.Name}[{p.Width}]") ?? [])}");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
