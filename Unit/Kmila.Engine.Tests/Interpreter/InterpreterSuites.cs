namespace Interpreter.Tests;

/// <summary>
/// The Interpreter's engine suites (v3.0.10: moved out of the shipping assembly,
/// where they ran as <c>Interpreter --test-delta</c>). Each suite prints its own
/// checks and returns its failure count; a suite passes with zero failures, and a
/// failing one reports what it printed.
/// </summary>
/// <remarks>
/// The suites print to the process console, which <see cref="Passes(Func{Task{int}})"/> redirects to report a
/// failure with what the suite printed: the console is the process's own, so these run alone (the
/// <see cref="ConsoleCapture"/> collection), not beside the rest of the assembly, which runs in parallel
/// since v3.2.7 C7d.
/// </remarks>
[Collection(ConsoleCapture.Name)]
public class InterpreterSuites
{
    [Fact] public Task DeltaCycleEngine() => Passes(DeltaCycleEngineTests.RunAllTests);
    [Fact] public Task IEEELibraryLoader() => Passes(IEEELibraryLoaderTests.RunAllTests);
    [Fact] public Task LibraryCompiler() => Passes(LibraryCompilerTests.RunAllTests);
    [Fact] public Task IEEEPrimitives() => Passes(IEEEPrimitivesTests.RunAllTests);
    [Fact] public Task IEEELoweringEndToEnd() => Passes(IEEELoweringEndToEndTests.RunAllTests);
    [Fact] public Task NestedIEEECall() => Passes(NestedIEEECallTests.RunAllTests);
    [Fact] public Task CaseSelectorExpression() => Passes(CaseSelectorExpressionTests.RunAllTests);
    [Fact] public Task PortStrictness() => Passes(PortStrictnessTests.RunAllTests);
    [Fact] public Task SyntaxStrictness() => Passes(SyntaxStrictnessTests.RunAllTests);
    [Fact] public Task BlockStatement() => Passes(BlockStatementTests.RunAllTests);

    private static Task Passes(Func<int> suite) => Passes(() => Task.FromResult(suite()));

    /// <summary>Runs <paramref name="suite"/> with the console captured (no other test runs meanwhile) and asserts zero failures.</summary>
    private static async Task Passes(Func<Task<int>> suite)
    {
        var console = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int failures;
        try { failures = await suite(); }
        finally { Console.SetOut(console); }
        Assert.True(failures == 0, $"{failures} failure(s):\n{output}");
    }
}

/// <summary>Tests that redirect the process console: they run with no other test beside them.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleCapture
{
    /// <summary>The collection's name.</summary>
    public const string Name = "console capture";
}
