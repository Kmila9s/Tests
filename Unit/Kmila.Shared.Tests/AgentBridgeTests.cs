using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services.Agents;
using Kmila.Shared.Services.Files;
using Kmila.Shared.Services.Ui;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-F3: an agent uses the open Kmila only as the user allows (Settings › Agents, its token, the band's Stop), and
/// what it writes waits for the user in «Changes outside Kmila», marked «Agent»; it never writes over someone else's
/// pending change.
/// </summary>
public sealed class AgentBridgeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_agents_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;
    private readonly AgentBridge _bridge = new();

    public AgentBridgeTests()
    {
        Directory.CreateDirectory(_root);
        _db = new ApplicationDbContext(Path.Combine(_root, "kmila.db"));
        _projects = new Projects(NullLogger<Projects>.Instance, _db);
        _files = new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db);
    }

    public void Dispose()
    {
        // Projects and ProjectFiles start InitDBAsync in their constructors; wait for it before closing.
        _projects.GetListAsync().GetAwaiter().GetResult();
        _files.GetListAsync().GetAwaiter().GetResult();
        _db.CloseAsync().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[AgentBridgeTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    [Fact]
    public void Agents_are_refused_until_the_user_allows_them_with_a_token_and_while_stopped()
    {
        Assert.True(_bridge.Refusal() is { } loading && loading.Contains("not been loaded"), $"before the settings load: {_bridge.Refusal()}");
        _bridge.Configure(enabled: false, token: "t");
        Assert.True(_bridge.Refusal() is { } off && off.Contains("Settings › Agents"), $"off: {_bridge.Refusal()}");
        _bridge.Configure(enabled: true, token: null);
        Assert.True(_bridge.Refusal() is { } noToken && noToken.Contains("token"), $"no token: {_bridge.Refusal()}");
        _bridge.Configure(enabled: true, token: Kmila.Shared.Services.Api.LocalApiTokenProvider.NewToken());
        Assert.True(_bridge.Refusal() is null, $"allowed with a token: {_bridge.Refusal()}");

        var inFlight = _bridge.StopToken;
        _bridge.Stop();
        Assert.True(inFlight.IsCancellationRequested, "Stop cuts the calls in flight");
        Assert.True(_bridge.Refusal() is { } stopped && stopped.Contains("Resume"), $"stopped: {_bridge.Refusal()}");
        Assert.True(_bridge.InUse, "a stopped agent keeps the band on show (with Resume)");
        _bridge.Resume();
        Assert.True(_bridge.Refusal() is null && !_bridge.StopToken.IsCancellationRequested, "Resume lets it go on with a fresh stop token");
    }

    [Fact]
    public async Task Editor_commands_go_to_the_newest_editor_of_the_project_and_say_when_none_is_open()
    {
        var none = await _bridge.SendToEditorAsync(7, new AgentUiCommand(AgentUiAction.Run));
        Assert.True(none is not null && none.Contains("not open"), $"no editor: {none}");

        var got = new List<string>();
        using (_bridge.AttachEditor(7, c => { got.Add($"old {c.Action}"); return Task.FromResult<string?>(null); }))
        using (_bridge.AttachEditor(7, c => { got.Add($"new {c.Action} {c.View}"); return Task.FromResult<string?>(null); }))
        {
            Assert.Null(await _bridge.SendToEditorAsync(7, new AgentUiCommand(AgentUiAction.ShowView, View: EditorView.Blocks)));
            Assert.True(_bridge.HasEditor(7));
        }
        Assert.True(got.SequenceEqual(["new ShowView Blocks"]), $"only the newest editor acts: {string.Join(", ", got)}");
        Assert.False(_bridge.HasEditor(7), "a closed editor leaves the bridge");
    }

    private async Task<(Project Project, string Path)> NewProjectAsync()
    {
        var project = new Project { Name = "Agentes", Description = "a counter", BasePath = Path.Combine(_root, "Projects", "Agentes") };
        Directory.CreateDirectory(project.BasePath);
        Assert.True(await _projects.CreateAsync(project), $"could not create the project: {_projects.LastError}");
        var file = new ProjectFile { Project = project, DirectoryPath = "", FileName = "counter.vhd", Content = "-- saved v1" };
        Assert.True(await _files.CreateAsync(file), $"could not create counter.vhd: {_files.LastError}");
        return (project, Path.Combine(project.BasePath, "counter.vhd"));
    }

    [Fact]
    public async Task An_agents_write_waits_for_the_user_marked_Agent_and_never_overwrites_someone_elses_pending_change()
    {
        var (project, path) = await NewProjectAsync();
        var workspace = new AgentWorkspace(_projects, _files, _bridge, new AgentRunCache());

        var write = await workspace.WriteFileAsync(project.Id, "counter.vhd", "-- the agent's edit");
        Assert.False(write.NewFile, "counter.vhd already existed");
        Assert.Equal("-- the agent's edit", File.ReadAllText(path));
        var row = await _files.FindRootFileAsync(project, "counter.vhd");
        Assert.True(row is { Content: "-- saved v1" }, $"Kmila's own copy is not touched until the user decides (got «{row?.Content}»)");

        using var sync = new ProjectDiskSync(_files, project, _bridge);
        await sync.RefreshAsync(_ => Task.FromResult<string?>(null));
        Assert.True(sync.Changes is [{ RelativePath: "counter.vhd", State: DiskSyncState.ChangedOutside, ByAgent: true }],
            $"the change waits for the user, marked «Agent»: {string.Join(", ", sync.Changes)}");

        await workspace.WriteFileAsync(project.Id, "counter.vhd", "-- the agent again");
        Assert.True(File.ReadAllText(path) == "-- the agent again", "the agent may rewrite its own change while it waits for the user");

        File.WriteAllText(path, "-- another editor's edit");
        var refused = await Assert.ThrowsAsync<AgentToolException>(() => workspace.WriteFileAsync(project.Id, "counter.vhd", "-- over it"));
        Assert.True(refused.Message.Contains("waits for the user") && File.ReadAllText(path) == "-- another editor's edit",
            $"someone else's pending change is not written over: {refused.Message}");

        var outside = await Assert.ThrowsAsync<AgentToolException>(() => workspace.WriteFileAsync(project.Id, "../escape.vhd", "x"));
        Assert.Contains("outside project", outside.Message);
    }
}
