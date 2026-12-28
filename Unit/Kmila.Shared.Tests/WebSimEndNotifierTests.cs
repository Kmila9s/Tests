using Kmila.Shared.Services;
using Kmila.Shared.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-B B1 (queue P4): the browser notification at the end of a run never throws, and a
/// cancellation that is expected (the page closed or changed, the call was cancelled) is not
/// reported as an unexpected failure. Only a real failure is a warning.
/// </summary>
public class WebSimEndNotifierTests
{
    /// <summary>A JS runtime whose every call throws the given exception.</summary>
    private sealed class ThrowingJs(Exception error) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw error;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw error;
    }

    public static TheoryData<string, Exception, LogLevel> Cases => new()
    {
        { "call cancelled (permission prompt unanswered, circuit closing)", new TaskCanceledException("A task was canceled."), LogLevel.Debug },
        { "circuit disconnected (another project or a reload)", new JSDisconnectedException("circuit gone"), LogLevel.Debug },
        { "static prerender (no JS yet)", new InvalidOperationException("JavaScript interop calls cannot be issued at this time."), LogLevel.Debug },
        { "Notification API unsupported or denied", new JSException("NotAllowedError"), LogLevel.Debug },
        { "any other failure", new FormatException("unexpected"), LogLevel.Warning },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_failure_is_logged_once_at_its_level_and_never_thrown(string situation, Exception error, LogLevel expected)
    {
        var log = new CapturingLogger<WebSimEndNotifier>();
        var notifier = new WebSimEndNotifier(new ThrowingJs(error), log);

        var thrown = await Record.ExceptionAsync(() => notifier.NotifySimEndAsync("Kmila", "done"));

        Assert.True(thrown is null,
            $"{situation}: NotifySimEndAsync must not throw, but threw {thrown?.GetType().Name}: {thrown?.Message}");
        Assert.True(log.Entries.Count == 1 && log.Entries[0].Level == expected && ReferenceEquals(log.Entries[0].Exception, error),
            $"{situation}: expected one {expected} entry carrying the {error.GetType().Name}; got {log.Describe()}");
    }
}
