using Interpreter.Services;
using Kmila.Frontend;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests.Engine;

// v3.2.4 C: the statements of a function or procedure keep the lines the user wrote. Before C
// a body was re-tokenized as one line, so every error inside it said «Line 1», a breakpoint on
// a line of a procedure never fired and the active line showed line 1. Each design here is run
// verbatim; the expected line of each error is GHDL 6's (written next to the design). A body
// of another file (a package body) cites that file; while it runs, breakpoints and the active
// line see the line of the call in the calling file (decision of the user, 2026-11-29).
public class SubprogramLinesTests
{
    // Repro `repros_gaps_2026-11-16/v324/lineas_subprograma`. GHDL: «index (4) out of bounds
    // (0 to 3) at lineas.vhdl:17». The range text is J's (v3.2.4); this pins the line.
    private const string LineasVhdl = """
        -- A run-time error inside a procedure body: the error must cite the line in the body
        -- (GHDL: lineas.vhdl:17), not line 1.
        library ieee;
        use ieee.std_logic_1164.all;

        entity lineas is
        end entity;

        architecture sim of lineas is
          type arr is array (0 to 3) of integer;
          signal mem : arr := (others => 0);

          procedure poke(signal m : inout arr; constant i : in integer) is
            variable k : integer;
          begin
            k := i + 1;
            m(k) <= 7;
          end procedure;
        begin
          process
          begin
            poke(mem, 1);
            wait for 1 ns;
            poke(mem, 3);
            wait;
          end process;
        end architecture;
        """;

    // GHDL: «index (4) out of bounds (0 to 3) at fn_line.vhdl:14» (the line in the function, not the call's, 24).
    private const string FunctionVhdl = """
        -- A run-time error inside a function: it cites the line in the function body.
        library ieee;
        use ieee.std_logic_1164.all;

        entity fn_line is
        end entity;

        architecture sim of fn_line is
          type arr is array (0 to 3) of integer;

          function mark(i : integer) return integer is
            variable v : arr := (others => 0);
          begin
            v(i) := 1;
            return v(0);
          end function;

          signal y : integer := 0;
        begin
          process
          begin
            y <= mark(1);
            wait for 1 ns;
            y <= mark(4);
            wait;
          end process;
        end architecture;
        """;

    // GHDL: «index (4) out of bounds (0 to 3) at pkg.vhd:15».
    private const string PackageVhd = """
        -- A package whose procedure body is in this file.
        library ieee;
        use ieee.std_logic_1164.all;

        package helpers is
          type arr is array (0 to 3) of integer;
          procedure poke(signal m : inout arr; constant i : in integer);
        end package;

        package body helpers is

          procedure poke(signal m : inout arr; constant i : in integer) is
          begin
            if i > 2 then
              m(i + 1) <= 9;
            else
              m(i) <= 5;
            end if;
          end procedure;

        end package body;
        """;

    private const string PackageCallerVhd = """
        -- Calls a procedure of a package body in another file.
        library ieee;
        use ieee.std_logic_1164.all;
        use work.helpers.all;

        entity tb is
        end entity;

        architecture sim of tb is
          signal mem : arr := (others => 0);
        begin
          process
          begin
            poke(mem, 1);
            wait for 1 ns;
            poke(mem, 3);
            wait;
          end process;
        end architecture;
        """;

    // GHDL: «index (4) out of bounds (0 to 3) at child.vhd:15» (instance .top(sim).u1@child(rtl)).
    private const string ChildVhd = """
        -- A child entity whose architecture declares the failing procedure.
        library ieee;
        use ieee.std_logic_1164.all;

        entity child is
          port (start : in std_logic);
        end entity;

        architecture rtl of child is
          type arr is array (0 to 3) of integer;
          signal mem : arr := (others => 0);

          procedure poke(signal m : inout arr; constant i : in integer) is
          begin
            m(i) <= 7;
          end procedure;
        begin
          process
          begin
            poke(mem, 2);
            wait for 1 ns;
            poke(mem, 4);
            wait;
          end process;
        end architecture;
        """;

    private const string TopVhd = """
        -- Instantiates the child: the design is elaborated (flattened) before it runs.
        library ieee;
        use ieee.std_logic_1164.all;

        entity top is
        end entity;

        architecture sim of top is
          signal go : std_logic := '0';
        begin
          u1 : entity work.child port map (start => go);
        end architecture;
        """;

    // Accepted by GHDL 6 (no error). `if up` is line 13; the assignments are lines 14 and 16.
    private const string BreakpointVhdl = """
        -- Breakpoints inside a procedure: the branch taken and the assignment report their own lines.
        library ieee;
        use ieee.std_logic_1164.all;

        entity bp_proc is
        end entity;

        architecture sim of bp_proc is
          signal q : integer := 0;

          procedure step(signal s : inout integer; constant up : in boolean) is
          begin
            if up then
              s <= s + 1;
            else
              s <= s - 1;
            end if;
          end procedure;
        begin
          process
          begin
            step(q, true);
            wait for 1 ns;
            step(q, false);
            wait;
          end process;
        end architecture;
        """;

    // Accepted by GHDL 6. The body's lines (12–16) are lines of steps.vhd; the calls are lines 17 and 20 of caller.vhd.
    private const string StepsVhd = """
        -- A package body in its own file: its lines are not lines of the calling file.
        library ieee;
        use ieee.std_logic_1164.all;

        package steps is
          procedure step(signal s : inout integer; constant up : in boolean);
        end package;

        package body steps is
          procedure step(signal s : inout integer; constant up : in boolean) is
          begin
            if up then
              s <= s + 1;
            else
              s <= s - 1;
            end if;
          end procedure;
        end package body;
        """;

    private const string StepsCallerVhd = """
        -- Calls a procedure of a package body in another file; while it runs,
        -- breakpoints and the active line see the line of the call.
        library ieee;
        use ieee.std_logic_1164.all;
        use work.steps.all;

        entity caller is
        end entity;

        architecture sim of caller is
          signal q : integer := 0;
        begin
          process
          begin
            wait for 1 ns;
            -- first call
            step(q, true);
            wait for 1 ns;
            -- second call
            step(q, false);
            wait;
          end process;
        end architecture;
        """;

    [Fact]
    public async Task An_error_in_a_procedure_cites_its_line_in_the_body()
    {
        var run = await EngineHarness.RunAllowingEngineErrorAsync(LineasVhdl, "lineas", 20);
        AssertError(run.EngineError, "lineas.vhdl (repro lineas_subprograma; GHDL: lineas.vhdl:17)",
            "index (4) out of bounds", "at Line 17");
    }

    [Fact]
    public async Task An_error_in_a_function_cites_its_line_in_the_body_not_the_call()
    {
        var run = await EngineHarness.RunAllowingEngineErrorAsync(FunctionVhdl, "fn_line", 20);
        AssertError(run.EngineError, "fn_line.vhdl (GHDL: fn_line.vhdl:14; the call is line 24)",
            "index (4) out of bounds", "at Line 14");
    }

    [Fact]
    public async Task An_error_in_a_package_body_of_another_file_cites_that_file_and_line()
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["pkg.vhd"] = PackageVhd, ["tb.vhd"] = PackageCallerVhd }, "tb", 20,
            order: ["pkg.vhd", "tb.vhd"]);
        AssertError(run.EngineError, "pkg.vhd + tb.vhd (GHDL: pkg.vhd:15)",
            "index (4) out of bounds", "at Line 15 in pkg.vhd");
    }

    [Fact]
    public async Task An_error_in_a_procedure_of_an_instantiated_child_cites_the_childs_file_and_line()
    {
        var run = await EngineHarness.RunFilesAsync(
            new Dictionary<string, string> { ["child.vhd"] = ChildVhd, ["top.vhd"] = TopVhd }, "top", 20,
            order: ["child.vhd", "top.vhd"]);
        AssertError(run.EngineError, "child.vhd + top.vhd, elaborated (GHDL: child.vhd:15)",
            "index (4) out of bounds", "at Line 15 in child.vhd");
    }

    [Fact]
    public async Task Breakpoint_lines_inside_a_procedure_are_the_lines_of_its_body()
    {
        var lines = await RunWithLinesAsync([("bp_proc.vhdl", BreakpointVhdl)], "bp_proc", "q", 5);

        // `if up` (line 13) is the branch taken by the first call; the else branch has no line of its own.
        Assert.True(lines.Conditions.Contains(13),
            $"bp_proc.vhdl: the branch `if up` (line 13) inside procedure step was taken by the first call; " +
            $"lines reported by OnConditionEvaluated: [{string.Join(", ", lines.Conditions)}]");
        AssertDriverLines(lines.Drivers, [14, 16],
            "bp_proc.vhdl: q is assigned by `s <= s + 1` (line 14) at 0 ns and `s <= s - 1` (line 16) at 1 ns");
    }

    [Fact]
    public async Task Lines_inside_a_package_body_of_another_file_are_reported_as_the_line_of_the_call()
    {
        var lines = await RunWithLinesAsync([("steps.vhd", StepsVhd), ("caller.vhd", StepsCallerVhd)], "caller", "q", 5);

        Assert.True(lines.Conditions.SequenceEqual([17, 20]),
            $"steps.vhd + caller.vhd: each branch taken inside step (steps.vhd lines 12/14) must be reported as " +
            $"its call's line in caller.vhd, [17, 20]; reported: [{string.Join(", ", lines.Conditions)}]");
        AssertDriverLines(lines.Drivers, [17, 20],
            "steps.vhd + caller.vhd: q is assigned inside step (steps.vhd lines 13/15) by the calls at caller.vhd lines 17 and 20");
    }

    /// <summary>Fails with the case, the error and what it should contain when <paramref name="error"/> lacks a fragment.</summary>
    private static void AssertError(string? error, string context, params string[] fragments)
    {
        if (error is null)
            throw new Xunit.Sdk.XunitException($"{context}: expected a run-time error containing [{string.Join(" | ", fragments)}], but the run ended without error");
        foreach (var fragment in fragments)
            if (!error.Contains(fragment, StringComparison.Ordinal))
                throw new Xunit.Sdk.XunitException($"{context}: the error should contain «{fragment}»; it was: {error}");
    }

    /// <summary>Fails with the case and both lists when the lines that drove the signal are not <paramref name="expected"/>.</summary>
    private static void AssertDriverLines(IReadOnlyList<int> actual, int[] expected, string context)
    {
        if (!actual.SequenceEqual(expected))
            throw new Xunit.Sdk.XunitException(
                $"{context}: expected the changes to record lines [{string.Join(", ", expected)}]; recorded: [{string.Join(", ", actual)}]");
    }

    /// <summary>
    /// Runs <paramref name="files"/> the way the app does (front-end, stimulus, runner) and returns the lines
    /// <c>OnConditionEvaluated</c> reported, in order, and the line recorded with each change of <paramref name="signal"/>
    /// after its initial value.
    /// </summary>
    private static async Task<(List<int> Conditions, List<int> Drivers)> RunWithLinesAsync(
        IEnumerable<(string Name, string Content)> files, string entry, string signal, int totalNs)
    {
        var design = TestDesigns.Load(HdlLanguages.Vhdl, files, entry);
        design.ThrowIfFailed();
        var ir = design.Ir ?? throw new Xunit.Sdk.XunitException($"{entry}: the front-end returned no design for the entity");
        var config = StimulusBuilder.BuildConfig(ir, portMoments: null, totalNs: totalNs);
        var conditions = new List<int>();
        var runner = new SimulationRunner();
        try
        {
            runner.OnEngineReady += engine => engine.OnConditionEvaluated += line => { lock (conditions) conditions.Add(line); };
            await runner.RunAsync(config);
            if (runner.Error is { } error) throw new Xunit.Sdk.XunitException($"{entry}: the run failed: {error}");
            var target = ir.Objects.FirstOrDefault(o => o.Name.Equals(signal, StringComparison.OrdinalIgnoreCase))
                ?? throw new Xunit.Sdk.XunitException($"{entry}: no signal \"{signal}\" in [{string.Join(", ", ir.Objects.Select(o => o.Name))}]");
            var drivers = runner.Engine!.History.GetSignalHistoryDetailed(target)
                .Where(sample => sample.SourceLine > 0).Select(sample => sample.SourceLine).ToList();
            return (conditions, drivers);
        }
        finally { runner.Dispose(); }
    }
}
