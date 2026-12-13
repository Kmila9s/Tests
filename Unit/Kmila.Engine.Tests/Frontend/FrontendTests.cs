using Interpreter.Services;
using Kmila.Frontend;

namespace Kmila.Engine.Tests.Frontend;

/// <summary>Contract tests for the language-neutral HDL front-end (Kmila.Frontend).</summary>
public sealed class FrontendTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kmila-fe-" + Guid.NewGuid().ToString("N"));

    public FrontendTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException) { /* best effort: a leftover temporary file is harmless */ }
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private const string AndGate = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity and2 is
          port (a, b : in std_logic; y : out std_logic);
        end entity;
        architecture rtl of and2 is
        begin
          y <= a and b;
        end architecture;
        """;

    private const string StructuralTop = """
        library ieee;
        use ieee.std_logic_1164.all;
        entity top is
          port (x, z : in std_logic; q : out std_logic);
        end top;
        architecture structural of top is
          component and2 port (a, b : in std_logic; y : out std_logic); end component;
        begin
          u0 : and2 port map (a => x, b => z, y => q);
        end structural;
        """;

    [Theory]
    [InlineData("design.vhd", true)]
    [InlineData("DESIGN.VHDL", true)]
    [InlineData("notes.md", false)]
    [InlineData("_elaborated_top.vhd", false)]
    public void Registry_classifies_sources(string file, bool isSource) =>
        Assert.Equal(isSource, HdlLanguages.IsHdlSource(file));

    [Fact]
    public void Registry_resolves_language_by_path_and_id()
    {
        Assert.Same(HdlLanguages.Vhdl, HdlLanguages.FromPath("a/b/c.vhdl"));
        Assert.Same(HdlLanguages.Vhdl, HdlLanguages.FromId("VHDL"));
        Assert.Null(HdlLanguages.FromPath("c.txt"));
        Assert.Equal(".vhdl,.vhd", HdlLanguages.AcceptList());
    }

    [Fact]
    public void ForSources_rejects_when_no_hdl_source()
    {
        Assert.Throws<NotSupportedException>(() => Frontends.ForSources(["readme.md", "x.kviz"]));
    }

    [Fact]
    public void LoadDesign_picks_entry_file_and_top()
    {
        Write("and2.vhd", AndGate);
        Write("top.vhd", StructuralTop);
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir, Entry = "top" });

        Assert.Null(design.Error);
        Assert.Equal("top", design.Top?.Name);
        Assert.EndsWith("top.vhd", design.SourcePath);
        Assert.Equal(2, design.Sources.Count);
    }

    [Fact]
    public void LoadDesign_elaborates_in_memory_without_writing_into_the_project()
    {
        Write("and2.vhd", AndGate);
        Write("top.vhd", StructuralTop);
        var before = Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Length;

        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(
            new DesignRequest { Root = _dir, Entry = "top", Elaborate = true });

        Assert.Null(design.Error);
        Assert.True(design.Elaborated, "expected (design.Elaborated) to hold in FrontendTests");
        Assert.Equal(before, Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Length);
    }

    /// <summary>
    /// GAP-ELAB-001 (closed in v3.0.4): every IEEE 1076-1993 entity closer
    /// form, and a component declaration without the optional <c>is</c>,
    /// must still let the elaborator flatten the hierarchy.
    /// </summary>
    [Theory]
    [InlineData("end top;")]
    [InlineData("end entity;")]
    [InlineData("end entity top;")]
    [InlineData("end;")]
    public void LoadDesign_elaborates_every_entity_closer_form(string closer)
    {
        Write("and2.vhd", AndGate);
        Write("top.vhd", StructuralTop.Replace("end top;", closer));
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(
            new DesignRequest { Root = _dir, Entry = "top", Elaborate = true });

        Assert.Null(design.Error);
        Assert.True(design.Elaborated, "expected (design.Elaborated) to hold in FrontendTests");
        Assert.Equal("top", design.Top?.Name);
    }

    [Fact]
    public void LoadDesign_starts_from_clean_registries()
    {
        Write("and2.vhd", AndGate);
        // Dirty the registries of the calling code the way a previous design would (v3.2.7 C3: the caller's own load).
        var caller = new Interpreter.Services.DesignContext();
        caller.Entities.ScanFile(Write("other/leftover.vhd", AndGate.Replace("and2", "leftover")));
        Directory.Delete(Path.Combine(_dir, "other"), recursive: true);
        Assert.NotNull(caller.Entities.GetEntity("leftover"));

        var first = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        // v3.2.7 C1: the load has registries of its own (it no longer clears a global one).
        Assert.True(first.Context.Entities.GetEntity("leftover") is null,
            "the load must not see an entity left by earlier work (\"leftover\"): its registries start empty");
        Assert.True(caller.Entities.GetEntity("leftover") is not null,
            "a load must not clear the registries of the code that called it (\"leftover\" is gone from the caller's context)");

        var second = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        Assert.Equal(first.Entities.Select(e => e.Name), second.Entities.Select(e => e.Name));
    }

    /// <summary>
    /// PENDIENTES_MOTOR M6 (repro <c>handoffs/repros_ui/M6_nand2_revision_correcta.vhd</c>): a design whose check finds an
    /// error loads and runs (execution is permissive), and <see cref="DesignResult.CheckErrors"/> gives that error, as
    /// <c>kmila check</c> does (11:10, BROKEN-STATEMENT; GHDL rejects the file); a clean design has none.
    /// </summary>
    [Fact]
    public void CheckErrors_lists_what_a_check_rejects_while_the_design_still_loads()
    {
        Write("half_adder.vhd", """
            library ieee;
            use ieee.std_logic_1164.all;

            entity half_adder is
              port (a, b : in std_logic; s, c : out std_logic);
            end entity;

            architecture rtl of half_adder is
            begin
              s <= a xor b;
              c <= a nand2 b;
            end architecture;
            """);
        var broken = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        Assert.True(broken.Error is null, $"the design must still load (execution is permissive); it failed with: {broken.Error?.Message}");
        var errors = broken.CheckErrors;
        Assert.True(errors.Count == 1 && errors[0].Line == 11 && errors[0].Code == "BROKEN-STATEMENT",
            "half_adder.vhd line 11 `c <= a nand2 b;`: expected one check error at line 11 (BROKEN-STATEMENT, as kmila check gives it); got: "
            + (errors.Count == 0 ? "none" : string.Join("; ", errors.Select(d => d.Format("half_adder.vhd")))));

        File.Delete(Path.Combine(_dir, "half_adder.vhd"));
        Write("and2.vhd", AndGate);
        var clean = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        Assert.True(clean.CheckErrors.Count == 0,
            "and2.vhd is valid VHDL (GHDL accepts it): expected no check errors; got: " + string.Join("; ", clean.CheckErrors.Select(d => d.Format("and2.vhd"))));
    }

    [Fact]
    public void A_load_does_not_see_the_functions_of_the_previous_one()
    {
        // Before v3.2.7 C1 the registry was global and its Clear kept every function of the earlier design
        // (RegisterFunction tagged it with a package): a later load still «knew» it.
        Write("with_fn.vhd", """
            entity with_fn is port (a : in bit; y : out bit); end entity;
            architecture rtl of with_fn is
              function leftover_fn (x : bit) return bit is begin return not x; end function;
            begin
              y <= leftover_fn(a);
            end architecture;
            """);
        var first = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        first.ThrowIfFailed();
        Assert.True(first.Context.Functions.IsKnown("leftover_fn"), "the load that declares leftover_fn must know it");
        File.Delete(Path.Combine(_dir, "with_fn.vhd"));

        Write("and2.vhd", AndGate);
        var second = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        second.ThrowIfFailed();
        Assert.True(!second.Context.Functions.IsKnown("leftover_fn"),
            "a later load of other sources must not know leftover_fn, a function of the earlier design");
    }

    [Fact]
    public void LoadDesign_keeps_diagnostics_when_the_parse_fails()
    {
        // An architecture whose entity does not exist: nothing to run (rule 26 keeps it an error).
        Write("bad.vhd", """
            architecture rtl of missing is
            begin
            end architecture;
            """);
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });

        Assert.NotNull(design.Error);
        Assert.NotNull(design.Unit);
        Assert.ThrowsAny<Exception>(design.ThrowIfFailed);
        // Hosts append build errors to the same list the editor publishes.
        design.Diagnostics.Add(new global::Parser.Models.Diagnostic { Message = "host" });
        Assert.Contains(design.Diagnostics, d => d.Message == "host");
    }

    [Fact]
    public void LoadDesign_reports_missing_sources_without_throwing()
    {
        var design = Frontends.For(HdlLanguages.Vhdl).LoadDesign(new DesignRequest { Root = _dir });
        Assert.IsType<InvalidOperationException>(design.Error);
        Assert.Empty(design.Entities);
    }

    [Fact]
    public void A_registered_language_without_frontend_is_rejected()
    {
        var fake = new HdlLanguage("fakehdl", "FakeHDL", [".fk"], "//", "plaintext", true);
        var registry = HdlRegistry.Default.With(fake);
        Assert.Same(fake, registry.FromPath("x.fk"));
        Assert.Throws<NotSupportedException>(() => registry.For(fake));
        Assert.Null(HdlLanguages.FromPath("x.fk"));
    }

    /// <summary>
    /// G21 (v3.1.4): without elaboration (editor, <c>kmila check</c>) an architecture
    /// whose entity lives in another file — and an entity whose architecture does —
    /// parses with the project's other files as companions.
    /// </summary>
    [Fact]
    public void AnalyzeEach_resolves_units_split_across_files()
    {
        var ent = Write("a_and2_ent.vhd", """
            library ieee; use ieee.std_logic_1164.all;
            entity and2 is port (a, b : in std_logic; y : out std_logic); end entity;
            """);
        var arch = Write("b_and2_arch.vhd", """
            library ieee; use ieee.std_logic_1164.all;
            architecture rtl of and2 is begin y <= a and b; end architecture;
            """);
        var analyzed = Frontends.ForPath(ent).AnalyzeEach([ent, arch]);
        Assert.All(analyzed, a => Assert.Null(a.Unit.Error));
        Assert.All(analyzed, a => Assert.NotNull(Assert.Single(a.Unit.Entities, e => e.Name == "and2").Architecture));
    }

    /// <summary>G21: an architecture with no entity anywhere is an error at its line, not a bare exception.</summary>
    [Fact]
    public void An_architecture_without_its_entity_is_a_located_error()
    {
        var arch = Write("orphan.vhd", "library ieee; use ieee.std_logic_1164.all;\narchitecture rtl of ghost is begin end architecture;\n");
        var error = Frontends.ForPath(arch).AnalyzeEach([arch]).Single().Unit.Error;
        var located = Assert.IsAssignableFrom<global::Parser.Models.ParserException>(error);
        Assert.Contains("entity \"ghost\" not found", located.Message);
        Assert.Equal(2, located.Line);
    }

    /// <summary>
    /// G20/G24 without elaboration: a <c>component</c>/<c>configuration</c> instance
    /// and a configuration declaration (nested <c>end for;</c>) parse.
    /// </summary>
    [Fact]
    public void Component_and_configuration_units_parse_without_elaboration()
    {
        var path = Write("cfg.vhd", AndGate + """

            library ieee; use ieee.std_logic_1164.all;
            entity top is port (x, z : in std_logic; q, r : out std_logic); end top;
            architecture structural of top is
              component and2 port (a, b : in std_logic; y : out std_logic); end component;
              for u0 : and2 use entity work.and2(rtl);
            begin
              u0 : component and2 port map (a => x, b => z, y => q);
              u1 : configuration work.cfg_and port map (a => x, b => z, y => r);
            end structural;

            configuration cfg_and of and2 is
              for rtl
              end for;
            end configuration;

            configuration cfg_top of top is
              for structural
                for u0 : and2 use entity work.and2(rtl); end for;
              end for;
            end cfg_top;
            """);
        var unit = Frontends.ForPath(path).AnalyzeEach([path]).Single().Unit;
        Assert.Null(unit.Error);
        Assert.NotNull(Assert.Single(unit.Entities, e => e.Name == "top").Architecture);
    }

    [Fact]
    public void What_the_parser_skips_reaches_the_diagnostics_at_its_line_and_name()
    {
        // v3.2.5 H: a construct the parser only stubs (a subtype, an attribute) is reported in the
        // unit's diagnostics — the editor's markers and kmila check — placed on its name.
        const string source = """
            library ieee;
            use ieee.std_logic_1164.all;
            entity skipdemo is
              port (a : in std_logic; y : out std_logic);
            end entity;
            architecture rtl of skipdemo is
              subtype small_t is integer range 0 to 7;
              signal s : std_logic;
            begin
              s <= a;
              y <= s;
            end architecture;
            """;
        var path = Write("skipdemo.vhdl", source);
        var unit = Frontends.ForPath(path).AnalyzeEach([path]).Single().Unit;
        Assert.True(unit.Error is null, $"the design should parse: {unit.Error}");
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("skipdemo.vhdl")));
        var notice = unit.Diagnostics.SingleOrDefault(d => d.Code == "VHD-SUBTYPE-DROPPED");
        Assert.True(notice is not null, $"expected one VHD-SUBTYPE-DROPPED diagnostic; the unit has:\n{shown}");
        int expectedColumn = source.Split('\n')[6].IndexOf("small_t", StringComparison.Ordinal) + 1;
        Assert.True(notice!.Severity == global::Parser.Models.DiagnosticSeverity.Info && notice.Line == 7 && notice.StartColumn == expectedColumn,
            $"expected an info at 7:{expectedColumn} (on 'small_t'), got {notice.Severity} at {notice.Line}:{notice.StartColumn}\n{shown}");
    }

    [Fact]
    public void A_call_no_overload_accepts_runs_and_says_GHDL_rejects_it_listing_the_candidates()
    {
        // G110 + rule 26 (v3.2.5): dbl(integer) and dbl(std_logic_vector) exist; dbl(true) matches
        // neither. GHDL: «no overloaded function found matching "dbl"»; Kmila runs the last one of
        // the call's arity and says so (an error only for the strict validator).
        const string source = """
            library ieee;
            use ieee.std_logic_1164.all;
            entity g110x is
            end entity;
            architecture sim of g110x is
              function dbl(x : integer) return integer is
              begin
                return 2 * x;
              end function;
              function dbl(x : std_logic_vector(3 downto 0)) return std_logic_vector is
              begin
                return x(2 downto 0) & '0';
              end function;
              signal n : integer := 0;
            begin
              n <= dbl(true);
            end architecture;
            """;
        var path = Write("g110x.vhdl", source);
        var unit = Frontends.ForPath(path).AnalyzeEach([path]).Single().Unit;
        Assert.True(unit.Error is null, $"rule 26: the design must load and run; it failed with: {unit.Error?.Message}");
        var notice = unit.Diagnostics.SingleOrDefault(d => d.Code == "GHDL-OVERLOAD");
        string shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("g110x.vhdl")));
        Assert.True(notice is { GhdlRejects: true }, $"expected one GHDL-OVERLOAD notice marked GhdlRejects; the unit has:\n{shown}");
        string message = notice!.Message;
        Assert.True(message.Contains("no overloaded function found matching \"dbl\"", StringComparison.Ordinal) && message.Contains("dbl(INTEGER)", StringComparison.Ordinal)
                    && message.Contains("dbl(STD_LOGIC_VECTOR)", StringComparison.Ordinal),
            $"the notice should quote GHDL and name both declared overloads; it says: {message}");
        Assert.True(notice.AsValidated().Severity == global::Parser.Models.DiagnosticSeverity.Error,
            $"kmila check must report it as an error, got {notice.AsValidated().Severity}");
    }

    [Fact]
    public void Every_declaration_of_a_generate_and_a_block_inside_it_is_read()
    {
        // C2 (v3.2.5 I7i): a generate's subtype, constant, function and signal, and a block with its own
        // signal inside the generate, are read by the analysis (kmila check, synthesis) — before, the
        // subtype was left out (VHD-LEFT-OUT) and the function read as broken text.
        var unit = EngineFixture.AnalyzeSource(""""
-- C2: declarations inside a generate, a block inside a generate, and case-generate.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity c2 is
  generic (MODE : natural := 1);
end entity;

architecture sim of c2 is
  type nibbles_t is array (0 to 1) of std_logic_vector(3 downto 0);
  signal a   : std_logic_vector(7 downto 0) := x"3C";
  signal y   : nibbles_t;
  signal z   : std_logic_vector(1 downto 0);
  signal sel : std_logic_vector(3 downto 0);
begin
  g : for i in 0 to 1 generate
    subtype nib_t is std_logic_vector(3 downto 0);
    constant K : natural := i + 1;
    function inc(v : nib_t) return nib_t is
    begin
      return std_logic_vector(unsigned(v) + K);
    end function;
    signal t : nib_t;
  begin
    t <= inc(a(4 * i + 3 downto 4 * i));
    b : block
      signal u : std_logic;
    begin
      u <= t(0);
      z(i) <= u;
    end block;
    y(i) <= t;
  end generate;

  c : case MODE generate
    when 0 =>
      sel <= a(3 downto 0);
    when 1 =>
      sel <= a(7 downto 4);
    when others =>
      sel <= (others => '0');
  end generate;

  process
  begin
    wait for 1 ns;
    a <= x"A5";
    wait;
  end process;
end architecture;
"""");
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("c2.vhdl")));
        Assert.True(unit.Error is null && unit.Diagnostics.All(d => d.Code == "VHD-CASE-GENERATE"),
            $"expected only the case-generate info; error: {unit.Error?.Message}; diagnostics:\n{(shown.Length == 0 ? "(none)" : shown)}");
    }

    [Fact]
    public void An_entity_whose_end_closes_the_port_line_is_found_by_its_architecture()
    {
        // v3.2.5 (strict_scan of the I closure): `y : out std_logic); end ci;` closed the entity on the port's
        // line and the line scanner missed it — the architecture then reported «entity "ci" not found».
        var unit = EngineFixture.AnalyzeSource("""
            library ieee; use ieee.std_logic_1164.all;
            entity ci is port (a : in std_logic;
              y : out std_logic); end ci;
            architecture aa of ci is begin
              y <= a;
            end aa;
            """);
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format("ci.vhdl")));
        Assert.True(unit.Error is null && unit.Entities.Any(e => e.Name == "ci" && e.Architecture is not null),
            $"the entity ci and its architecture must load; error: {unit.Error?.Message ?? "none"}; diagnostics:\n{(shown.Length == 0 ? "(none)" : shown)}");
    }
}
