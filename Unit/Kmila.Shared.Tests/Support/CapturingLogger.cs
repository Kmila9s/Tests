using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Tests.Support;

/// <summary>
/// A logger that keeps every entry (level, message and exception), so a test can assert at which
/// level a service reported something (UI2-B B1).
/// </summary>
public sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>One logged entry.</summary>
    public sealed record Entry(LogLevel Level, string Message, Exception? Exception);

    public List<Entry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Entries.Add(new Entry(logLevel, formatter(state, exception), exception));

    /// <summary>The entries as text, for an assertion message.</summary>
    public string Describe() => Entries.Count == 0
        ? "(nothing logged)"
        : string.Join("; ", Entries.Select(e => $"{e.Level}: {e.Message} [{e.Exception?.GetType().Name ?? "no exception"}]"));
}
