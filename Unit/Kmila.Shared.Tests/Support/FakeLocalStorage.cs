using Microsoft.JSInterop;

namespace Kmila.Shared.Tests.Support;

/// <summary>
/// The page's localStorage for services that keep preferences through <c>SafeJs</c> (UI2-A7): get,
/// set and remove on a dictionary. <see cref="Refuse"/> makes every write fail as a full or
/// blocked storage does in a browser.
/// </summary>
public sealed class FakeLocalStorage : IJSRuntime
{
    public Dictionary<string, string> Items { get; } = [];

    /// <summary>Writes throw, as a browser does when the site may not keep data.</summary>
    public bool Refuse { get; set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        var key = (string)args![0]!;
        switch (identifier)
        {
            case "localStorage.getItem":
                return new((TValue)(object?)Items.GetValueOrDefault(key)!);
            case "localStorage.setItem":
                if (Refuse) throw new JSException("QuotaExceededError: the storage refused the write (test)");
                Items[key] = (string)args[1]!;
                return new(default(TValue)!);
            case "localStorage.removeItem":
                Items.Remove(key);
                return new(default(TValue)!);
            default:
                throw new NotSupportedException($"FakeLocalStorage only knows localStorage get/set/remove; the code under test called «{identifier}».");
        }
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
