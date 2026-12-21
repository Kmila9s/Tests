using Kmila.Shared.Services.Files;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

/// <summary>UI2-F: the one folder watcher of the app folds a burst of changes into one debounced notification.</summary>
public sealed class FolderWatcherTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_watch_{Guid.NewGuid():N}");

    public FolderWatcherTests() => Directory.CreateDirectory(Path.Combine(_root, "rtl"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[FolderWatcherTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    [Fact]
    public async Task A_burst_of_writes_in_a_subfolder_raises_one_notification()
    {
        int fired = 0;
        using var watcher = FolderWatcher.Start([_root], includeSubdirectories: true, TimeSpan.FromMilliseconds(300),
            () => Interlocked.Increment(ref fired), NullLogger.Instance, nameof(FolderWatcherTests));
        Assert.True(watcher is not null, "outside the browser a watcher should start");

        for (int i = 0; i < 5; i++) File.WriteAllText(Path.Combine(_root, "rtl", $"f{i}.vhd"), $"-- {i}");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref fired) == 0 && DateTime.UtcNow < deadline) await Task.Delay(50);
        await Task.Delay(1000);

        Assert.True(Volatile.Read(ref fired) == 1, $"five quick writes should notify once after the pause; notified {fired} time(s)");
    }

    [Fact]
    public async Task Nothing_is_raised_after_it_is_disposed()
    {
        int fired = 0;
        var watcher = FolderWatcher.Start([_root], includeSubdirectories: true, TimeSpan.FromMilliseconds(300),
            () => Interlocked.Increment(ref fired), NullLogger.Instance, nameof(FolderWatcherTests));
        watcher!.Dispose();
        File.WriteAllText(Path.Combine(_root, "late.vhd"), "-- late");
        await Task.Delay(1000);
        Assert.True(Volatile.Read(ref fired) == 0, $"a disposed watcher should stay quiet; notified {fired} time(s)");
    }
}
