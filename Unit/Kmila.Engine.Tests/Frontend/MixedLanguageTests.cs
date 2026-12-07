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
        public IReadOnlyList<string> DeclaredLibraryUnits(string source) => _vhdl.DeclaredLibraryUnits(source);
        public string? LibraryUnitText(string source, string name) => _vhdl.LibraryUnitText(source, name);
        public IReadOnlyList<string> DiscoverSources(string root, bool recursive = true) =>
            Directory.EnumerateFiles(root, "*.kvt", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).ToList();
        public void ScanSources(Interpreter.Services.DesignContext load, IEnumerable<string> files, Action<string>? log = null) => _vhdl.ScanSources(load, files, log);
        public ParsedUnit ParseSource(string source, CancellationToken ct = default) => _vhdl.ParseSource(source, ct);
        public ParsedUnit ParseSource(Interpreter.Services.DesignContext load, string source, CancellationToken ct = default) => _vhdl.ParseSource(load, source, ct);
        public ParsedUnit ParseFile(string path, CancellationToken ct = default) => _vhdl.ParseFile(path, ct);
        public ParsedUnit ParseFile(Interpreter.Services.DesignContext load, string path, CancellationToken ct = default) => _vhdl.ParseFile(load, path, ct);
        public Interpreter.Services.Entity? PickTop(IEnumerable<Interpreter.Services.Entity> entities, string? entry) => _vhdl.PickTop(entities, entry);
        public ParsedUnit? SpecializeUnit(Interpreter.Services.DesignContext load, string source, string unit, IReadOnlyDictionary<string, string> generics, CancellationToken ct = default) =>
            _vhdl.SpecializeUnit(load, source, unit, generics, ct);
        public string? ElaborateSource(IReadOnlyList<string> files, string entry) => _vhdl.ElaborateSource(files, entry);
        public string? ElaborateSource(Interpreter.Services.DesignContext load, IReadOnlyList<string> files, string entry) => _vhdl.ElaborateSource(load, files, entry);
        public ParsedUnit? Flatten(DesignResult design, string top, CancellationToken ct = default) => _vhdl.Flatten(design, top, ct);
        public Interpreter.Ir.IrValue ParseValue(Interpreter.Ir.IrSignal signal, Interpreter.Ir.IrPath? part, string text) => _vhdl.ParseValue(signal, part, text);
        public Interpreter.Ir.IrPortRef? ResolvePort(Interpreter.Ir.IrDesign design, string path) => _vhdl.ResolvePort(design, path);
        // The VHDL front-end's library scan reads .vhd/.vhdl files only: this language names its own units.
        public string? ResolveEntityName(IReadOnlyList<string> files, string entry) =>
            files.Any(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), $@"\bentity\s+{entry}\s+is\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                ? entry : null;
        public Task<IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary>?> PrepareLibrariesAsync(
            LibraryCompiler.Services.LibraryCompiler? compiler, IReadOnlyList<string> sources, CancellationToken ct = default) =>
            _vhdl.PrepareLibrariesAsync(compiler, sources, ct);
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
        using var registration = Frontends.RegisterForTesting(TestLanguage, new TestFrontend());
        var dir = Directory.CreateTempSubdirectory("kmila-mixed-").FullName;
        try
        {
            string top = Path.Combine(dir, "top.vhdl"), other = Path.Combine(dir, "other.kvt");
            File.WriteAllText(top, Vhdl);
            File.WriteAllText(other, Other);
            IReadOnlyList<string> files = [top, other];

            var frontend = Frontends.ForSources(files);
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
}
