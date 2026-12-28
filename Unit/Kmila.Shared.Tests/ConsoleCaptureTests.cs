using Kmila.CLI.Simulation;

namespace Kmila.Shared.Tests;

/// <summary>
/// The console is the process's: another thread may write while a command reads what it captured (2026-12-28, seen as
/// «Index was out of range (chunkLength)» in kmila-mcp's tools). Not in parallel with the other tests: it swaps the console.
/// </summary>
[Collection(Engine.TextioConfinedCollection.Name)]
public sealed class ConsoleCaptureTests
{
    [Fact]
    public async Task Reading_while_others_write_neither_fails_nor_loses_text()
    {
        const int writers = 4, lines = 5_000;
        var before = Console.Out;
        using (var console = ConsoleCapture.Start())
        {
            var writing = Task.WhenAll(Enumerable.Range(0, writers).Select(w => Task.Run(() =>
            {
                for (int i = 0; i < lines; i++) console.WriteLine($"{w}:{i}");
            })));
            int reads = 0;
            do { _ = console.Text; reads++; } while (!writing.IsCompleted);
            await writing;
            int got = console.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
            Assert.True(got == writers * lines, $"{writers} threads wrote {lines} lines each: expected {writers * lines}, captured {got} ({reads} reads meanwhile)");
        }
        Assert.True(ReferenceEquals(before, Console.Out), "the console should be given back when the capture ends");
    }
}
