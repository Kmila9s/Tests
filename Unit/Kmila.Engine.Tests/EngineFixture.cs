using Kmila.Frontend;

namespace Kmila.Engine.Tests;

/// <summary>
/// Single place where engine tests run the production front-end: clean
/// registries, scan the file's declarations, parse it.
/// </summary>
public static class EngineFixture
{
    public static string FixturePath(params string[] parts) =>
        Path.Combine([AppContext.BaseDirectory, "Fixtures", .. parts]);

    /// <summary>
    /// The evaluation a test that builds objects by hand runs them in (v3.2.7 C3a: evaluating takes its context
    /// explicitly): outside any run — every object holds its own value — with the registries of
    /// <paramref name="design"/>, the load the objects were read in.
    /// </summary>
    internal static global::Interpreter.Ir.Values.EvalContext Evaluation(Interpreter.Vhdl.Analysis.DesignContext design) =>
        global::Interpreter.Ir.Values.EvalContext.Elaboration(design);

    /// <summary><see cref="Evaluation(Interpreter.Vhdl.Analysis.DesignContext)"/> for objects that read no registry (a new, empty load).</summary>
    internal static global::Interpreter.Ir.Values.EvalContext Evaluation() => Evaluation(new Interpreter.Vhdl.Analysis.DesignContext());

    /// <summary>The analysis of objects built by hand (v3.2.7 C3): <paramref name="objects"/> visible, in a new, empty load.</summary>
    /// <summary>
    /// A run of <paramref name="signals"/> alone (v3.3.1 D: a scheduler writes only the cells of a run's store): each
    /// signal lowered to the IR, a store holding their values and <paramref name="scheduler"/> attached to it with IEEE 1164.
    /// </summary>
    internal static (global::Interpreter.Ir.Values.EvalContext Ctx, global::Interpreter.Ir.SignalStore Store, IReadOnlyDictionary<global::Parser.Models.Variable, global::Interpreter.Ir.IrSignal> Signals)
        Run(global::Interpreter.Engine.SignalScheduler scheduler, Interpreter.Vhdl.Analysis.DesignContext design, params global::Parser.Models.Variable[] signals)
    {
        var cells = new Dictionary<global::Interpreter.Ir.IrSignal, global::Parser.Models.Variable>();
        var bySignal = new Dictionary<global::Parser.Models.Variable, global::Interpreter.Ir.IrSignal>(ReferenceEqualityComparer.Instance);
        foreach (var v in signals)
        {
            var ir = global::Interpreter.Vhdl.Lowering.VhdlTypes.SignalOf(v, global::Interpreter.Ir.IrObjectKind.Signal);
            cells[ir] = v;
            bySignal[v] = ir;
        }
        var store = global::Interpreter.Ir.SignalStore.Start(new Interpreter.Vhdl.Lowering.DesignCells(cells, cells.Keys), cells.Keys);
        scheduler.Attach(store, global::Interpreter.Vhdl.Semantics.Std1164.Instance);
        var ctx = new global::Interpreter.Ir.Values.EvalContext(design, new global::Interpreter.Engine.SimulationContext(), store, strict: false);
        return (ctx, store, bySignal);
    }

    internal static Interpreter.Vhdl.Analysis.AnalysisScope Scope(params global::Parser.Models.Variable[] objects) =>
        new(new Interpreter.Vhdl.Analysis.DesignContext(), objects);

    /// <summary>
    /// Analyses one HDL file the way <c>kmila check</c> does and returns the
    /// parsed unit. Throws the original parse exception when it fails.
    /// </summary>
    public static ParsedUnit Parse(string path)
    {
        var unit = Analyze(path);
        unit.ThrowIfFailed();
        return unit;
    }

    /// <summary>Analyses one HDL file like <c>kmila check</c>; a failure stays in <see cref="ParsedUnit.Error"/>.</summary>
    public static ParsedUnit Analyze(string path) =>
        Frontends.ForPath(path).AnalyzeEach([path]).Single().Unit;

    /// <summary>
    /// Rule 26 (v3.2.5 I): <paramref name="unit"/> (<paramref name="name"/>) loaded without an
    /// error and has a conformance diagnostic at <paramref name="line"/> whose message says
    /// <paramref name="cause"/> and that the strict validator (<c>kmila check</c>) reports as an
    /// error. Fails with every diagnostic of the unit.
    /// </summary>
    public static global::Parser.Models.Diagnostic AssertGhdlRejected(ParsedUnit unit, string name, int line, string cause)
    {
        Assert.True(unit.Error is null, $"rule 26: {name} must load and run; it failed: {unit.Error?.Message}");
        var notice = unit.Diagnostics.FirstOrDefault(d => d.GhdlRejects && d.Line == line && d.Message.Contains(cause, StringComparison.Ordinal));
        var shown = string.Join("\n", unit.Diagnostics.Select(d => d.Format(name)));
        Assert.True(notice is not null && notice.AsValidated().Severity == global::Parser.Models.DiagnosticSeverity.Error,
            $"{name}: expected a conformance diagnostic saying \"{cause}\" at line {line} (an error for kmila check); the unit has:\n{(shown.Length == 0 ? "(none)" : shown)}");
        return notice!;
    }

    /// <summary>The IEEE <c>library</c>/<c>use</c> clauses (std_logic_1164 and numeric_std) the synthesis tests start with.</summary>
    public const string IeeeLibraries = "library ieee;\nuse ieee.std_logic_1164.all;\nuse ieee.numeric_std.all;\n";

    /// <summary>A unit <c>t</c> with <paramref name="ports"/>, <paramref name="decls"/> and the concurrent <paramref name="body"/>, after <see cref="IeeeLibraries"/>.</summary>
    public static string EntityT(string ports, string body, string decls = "") =>
        $"{IeeeLibraries}entity t is port ({ports}); end entity;\narchitecture rtl of t is\n{decls}\nbegin\n{body}\nend architecture;\n";

    /// <summary><see cref="Analyze(string)"/> over source text (written to a temporary <c>.vhdl</c> file).</summary>
    public static ParsedUnit AnalyzeSource(string vhdl)
    {
        var dir = Directory.CreateTempSubdirectory("kmila-engine-").FullName;
        try
        {
            var path = Path.Combine(dir, "design.vhdl");
            File.WriteAllText(path, vhdl);
            return Analyze(path);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
