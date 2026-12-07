using Kmila.Shared.Services;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;
using Kmila.Shared.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

// UI2-A7: the arrangements the user saves under a name. One that cannot be read is named with
// the reason and kept as it was (never lost in silence) until the user removes it.
public class WorkbenchNamedLayoutsTests
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private static WorkbenchNamedLayouts New(FakeLocalStorage storage) =>
        new(new UserPreferences(new SafeJs(storage, NullLogger<SafeJs>.Instance)), Registry, NullLogger<WorkbenchNamedLayouts>.Instance);

    private static WorkbenchLayout Moved() =>
        WorkbenchOps.Move(WorkbenchPresets.Create(WbPreset.Factory, Registry), WbPanelIds.Output, new WbDropZone(WbZone.Right), Registry);

    [Fact]
    public async Task A_named_arrangement_comes_back_after_a_restart_and_the_same_name_replaces_it()
    {
        var storage = new FakeLocalStorage();
        var named = New(storage);
        Assert.True(await named.SaveAsync("  Depurar ondas  ", Moved()), "saving a named arrangement should be stored");
        Assert.True(await named.SaveAsync("depurar ondas", WorkbenchPresets.Create(WbPreset.Focus, Registry)), "saving the same name again should be stored");

        var again = New(storage);
        await again.LoadAsync();
        Assert.True(again.Names.Count == 1 && again.Get("Depurar ondas") is { } l && WorkbenchLayoutJson.Same(l, WorkbenchPresets.Create(WbPreset.Focus, Registry)),
            $"the name (trimmed, case aside) should hold one arrangement, the last one saved; names «{string.Join(" | ", again.Names)}», stored {storage.Items.GetValueOrDefault(PrefKey.WorkbenchNamed.Name)}");
    }

    [Fact]
    public async Task One_that_cannot_be_read_is_named_and_kept_until_removed()
    {
        var storage = new FakeLocalStorage();
        storage.Items[PrefKey.WorkbenchNamed.Name] =
            "{\"Bueno\":" + WorkbenchLayoutJson.Write(Moved()) + ",\"Futuro\":{\"version\":999}}";
        var named = New(storage);
        await named.LoadAsync();
        Assert.True(named.Names.SequenceEqual(["Bueno"]) && named.Unreadable.Count == 1
                    && named.Unreadable[0].Name == "Futuro" && named.Unreadable[0].Problem.Failure == WorkbenchLayoutFailure.NewerVersion,
            $"the readable one should load and the newer one be named with its reason; names «{string.Join(" | ", named.Names)}», unreadable «{string.Join(" | ", named.Unreadable.Select(u => $"{u.Name}: {u.Problem.Failure} {u.Problem.Reason}"))}»");

        Assert.True(await named.SaveAsync("Otro", Moved()), "saving another should be stored");
        Assert.True(storage.Items[PrefKey.WorkbenchNamed.Name].Contains("\"Futuro\""),
            $"saving another should write the unreadable one back as it was; stored {storage.Items[PrefKey.WorkbenchNamed.Name]}");

        Assert.True(await named.RemoveAsync("Futuro"), "removing the unreadable one should be stored");
        Assert.True(named.Unreadable.Count == 0 && !storage.Items[PrefKey.WorkbenchNamed.Name].Contains("\"Futuro\""),
            $"removed, the unreadable one should be gone from the notice and the storage; stored {storage.Items[PrefKey.WorkbenchNamed.Name]}");
    }

    [Fact]
    public async Task A_broken_list_says_where_it_breaks()
    {
        var storage = new FakeLocalStorage();
        storage.Items[PrefKey.WorkbenchNamed.Name] = "{\n\"Bueno\": [";
        var named = New(storage);
        await named.LoadAsync();
        Assert.True(named.Names.Count == 0 && named.Unreadable is [{ Problem.Line: 2 } u] && u.Name == PrefKey.WorkbenchNamed.Name,
            $"a list that is not JSON should be named by its key with the line where it breaks (2); got «{string.Join(" | ", named.Unreadable.Select(x => $"{x.Name}: line {x.Problem.Line}, position {x.Problem.Position}: {x.Problem.Reason}"))}»");
    }

    [Fact]
    public async Task Removing_a_list_that_cannot_be_read_clears_it()
    {
        var storage = new FakeLocalStorage();
        storage.Items[PrefKey.WorkbenchNamed.Name] = "{ not json";
        var named = New(storage);
        await named.LoadAsync();
        Assert.True(await named.RemoveAsync(PrefKey.WorkbenchNamed.Name), "removing the unreadable list should be stored");
        Assert.True(named.Unreadable.Count == 0 && storage.Items.GetValueOrDefault(PrefKey.WorkbenchNamed.Name) == "{}",
            $"the trash button of an unreadable list should replace it with an empty one and clear the notice; stored «{storage.Items.GetValueOrDefault(PrefKey.WorkbenchNamed.Name)}», still unreadable: {named.Unreadable.Count}");
    }
}
