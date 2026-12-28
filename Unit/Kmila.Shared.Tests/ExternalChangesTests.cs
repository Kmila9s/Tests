using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services.Files;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-F (user decision 2026-12-21): like git, Kmila compares the base (its last save, kept in the database), the
/// disk and its own unsaved text; whatever differs is shown and nothing is applied until the user picks a version.
/// A save never writes over a change made outside Kmila (another editor, an agent).
/// </summary>
public sealed class ExternalChangesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_external_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;

    public ExternalChangesTests()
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
        catch (IOException ex) { Console.Error.WriteLine($"[ExternalChangesTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    // ── The rule ────────────────────────────────────────────────────────────────────────────────────────────
    [Theory]
    [InlineData("v1", "v1", null, DiskSyncState.UpToDate)]
    [InlineData("v1", "v1", "mine", DiskSyncState.UpToDate)]
    [InlineData("v1", "agent", null, DiskSyncState.ChangedOutside)]
    [InlineData("v1", "agent", "v1", DiskSyncState.ChangedOutside)]
    [InlineData("v1", "agent", "mine", DiskSyncState.Conflict)]
    [InlineData("v1", "same", "same", DiskSyncState.ChangedOutside)]
    [InlineData("v1", null, null, DiskSyncState.DeletedOutside)]
    public void Classify_names_the_state_from_base_disk_and_Kmila(string baseText, string? disk, string? kmila, DiskSyncState expected)
    {
        var got = DiskSyncClassifier.Classify(baseText, disk, kmila);
        Assert.True(got == expected,
            $"base={Show(baseText)}, disk={Show(disk)}, Kmila={Show(kmila)}: expected {expected}, got {got}");
    }

    private static string Show(string? s) => s is null ? "(none)" : $"\"{s}\"";

    // ── The repository ──────────────────────────────────────────────────────────────────────────────────────
    private async Task<(Project Project, ProjectFile File, string Path)> NewProjectAsync()
    {
        var project = new Project { Name = "Externos", Description = "a counter", BasePath = Path.Combine(_root, "Projects", "Externos") };
        Directory.CreateDirectory(project.BasePath);
        Assert.True(await _projects.CreateAsync(project), $"could not create the project: {_projects.LastError}");
        var file = new ProjectFile { Project = project, DirectoryPath = "", FileName = "counter.vhd", Content = "-- saved v1" };
        Assert.True(await _files.CreateAsync(file), $"could not create counter.vhd: {_files.LastError}");
        var stored = await _files.FindRootFileAsync(project, "counter.vhd");
        Assert.True(stored is not null, "the project should list counter.vhd after creating it");
        stored!.Project = project;
        return (project, stored, Path.Combine(project.BasePath, "counter.vhd"));
    }

    [Fact]
    public async Task A_save_does_not_write_over_a_change_made_outside_Kmila()
    {
        var (_, file, path) = await NewProjectAsync();
        File.WriteAllText(path, "-- the agent's edit");

        file.Content = "-- Kmila's edit";
        var result = await _files.SaveAsync(file);
        bool saved = result.Ok;

        Assert.False(saved, "the save should stop: the disk no longer holds Kmila's last save");
        Assert.Equal("-- the agent's edit", File.ReadAllText(path));
        Assert.True(result.Stopped is { RelativePath: "counter.vhd", DiskText: "-- the agent's edit" },
            $"the refused save should name the file and what is on disk; got {result.Stopped}");
        Assert.Contains("changed outside Kmila", _files.LastError);
    }

    [Fact]
    public async Task A_save_over_its_own_last_save_still_works()
    {
        var (_, file, path) = await NewProjectAsync();
        file.Content = "-- saved v2";
        Assert.True(await _files.UpdateAsync(file), $"saving v2 should work: {_files.LastError}");
        file.Content = "-- saved v3";
        Assert.True(await _files.UpdateAsync(file), $"saving v3 should work: {_files.LastError}");
        Assert.Equal("-- saved v3", File.ReadAllText(path));
    }

    // Ctrl+S and then ⌘B: the build saves again while the first save is still on its way. A second session (another
    // tab, an agent) has its own repository over the same files, so it is tried both ways.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Saves_that_overlap_are_not_taken_for_a_change_made_outside_Kmila(bool otherSession)
    {
        var (_, file, path) = await NewProjectAsync();
        var second = otherSession ? new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db) : _files;
        for (int round = 0; round < 60; round++)
        {
            var text = $"-- round {round}\n" + new string('x', 20_000);
            ProjectFile Copy() => new() { Id = file.Id, FileName = file.FileName, DirectoryPath = "", Project = file.Project, Content = text };
            var results = await Task.WhenAll(Task.Run(() => _files.SaveAsync(Copy())), Task.Run(() => second.SaveAsync(Copy())));
            Assert.True(results.All(r => r.Ok),
                $"round {round}: both saves of the same text should work; got {string.Join(" | ", results.Select(r => r.Ok ? "ok" : $"stopped: {r.Stopped?.State}"))}; {_files.LastError}{second.LastError}");
            Assert.Equal(text, File.ReadAllText(path));
        }
    }

    [Fact]
    public async Task A_check_during_Kmilas_own_writes_finds_no_change_made_outside_it()
    {
        var (project, file, _) = await NewProjectAsync();
        var other = new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db);
        var writes = Task.Run(async () =>
        {
            for (int i = 0; i < 60; i++)
            {
                file.Content = $"-- v{i}\n" + new string('y', 20_000);
                Assert.True(await _files.UpdateAsync(file), $"save {i} should work: {_files.LastError}");
                var extra = new ProjectFile { Project = project, DirectoryPath = "", FileName = $"extra{i}.vhd", Content = "-- extra" };
                Assert.True(await _files.CreateAsync(extra), $"creating extra{i}.vhd should work: {_files.LastError}");
                Assert.True(await _files.RenameAsync(extra, $"renamed{i}.vhd"), $"renaming extra{i}.vhd should work: {_files.LastError}");
                Assert.True(await _files.RemoveAsync(extra), $"removing renamed{i}.vhd should work: {_files.LastError}");
            }
        });
        int checks = 0;
        do
        {
            var found = await other.ScanExternalChangesAsync(project);
            checks++;
            Assert.True(found.Count == 0,
                $"check {checks}: only Kmila wrote, yet it reports {string.Join(", ", found.Select(c => $"{c.RelativePath} {c.State}"))}");
        } while (!writes.IsCompleted);
        await writes;
    }

    [Fact]
    public async Task Keeping_Kmilas_version_writes_it_and_the_next_save_works()
    {
        var (project, file, path) = await NewProjectAsync();
        File.WriteAllText(path, "-- the agent's edit");

        Assert.True(await _files.KeepKmilaVersionAsync(file, "-- Kmila's edit"), $"keep Kmila's: {_files.LastError}");
        Assert.Equal("-- Kmila's edit", File.ReadAllText(path));
        Assert.Empty(await _files.ScanExternalChangesAsync(project));
        file.Content = "-- next";
        Assert.True(await _files.UpdateAsync(file), $"the next save should work: {_files.LastError}");
    }

    [Fact]
    public async Task Using_the_disks_version_makes_it_the_base_without_writing_the_disk()
    {
        var (project, file, path) = await NewProjectAsync();
        File.WriteAllText(path, "-- the agent's edit");
        var before = File.GetLastWriteTimeUtc(path);

        Assert.True(await _files.AcceptDiskVersionAsync(file, "-- the agent's edit"), $"use the disk's: {_files.LastError}");

        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
        Assert.Empty(await _files.ScanExternalChangesAsync(project));
        file.Content = "-- Kmila on top";
        Assert.True(await _files.UpdateAsync(file), $"a save after taking the disk's should work: {_files.LastError}");
    }

    [Fact]
    public async Task The_scan_finds_changed_deleted_and_new_files_and_skips_dot_folders()
    {
        var (project, file, path) = await NewProjectAsync();
        var other = new ProjectFile { Project = project, DirectoryPath = "rtl", FileName = "alu.vhd", Content = "-- alu" };
        Assert.True(await _files.CreateAsync(other), $"could not create rtl/alu.vhd: {_files.LastError}");
        File.WriteAllText(path, "-- the agent's edit");
        File.Delete(Path.Combine(project.BasePath, "rtl", "alu.vhd"));
        File.WriteAllText(Path.Combine(project.BasePath, "tb_new.vhd"), "-- a testbench an agent wrote");
        File.WriteAllText(Path.Combine(project.BasePath, "notes.bin"), "not a project text file");
        Directory.CreateDirectory(Path.Combine(project.BasePath, ".git"));
        File.WriteAllText(Path.Combine(project.BasePath, ".git", "config.json"), "{}");

        var changes = await _files.ScanExternalChangesAsync(project);
        var byPath = changes.ToDictionary(c => c.RelativePath, c => c.State);
        var expected = new Dictionary<string, DiskSyncState>
        {
            ["counter.vhd"] = DiskSyncState.ChangedOutside,
            ["rtl/alu.vhd"] = DiskSyncState.DeletedOutside,
            ["tb_new.vhd"] = DiskSyncState.NewOutside,
        };
        Assert.True(expected.Count == byPath.Count && expected.All(e => byPath.TryGetValue(e.Key, out var s) && s == e.Value),
            $"expected {string.Join(", ", expected)}; got {string.Join(", ", byPath)}");
    }

    [Fact]
    public async Task Unsaved_text_in_Kmila_turns_a_change_outside_into_a_conflict()
    {
        var (project, _, path) = await NewProjectAsync();
        File.WriteAllText(path, "-- the agent's edit");
        var changes = await _files.ScanExternalChangesAsync(project, rel => Task.FromResult<string?>(rel == "counter.vhd" ? "-- typing in Kmila" : null));
        Assert.True(changes is [{ State: DiskSyncState.Conflict, BaseText: "-- saved v1" }],
            $"expected one conflict on counter.vhd; got {string.Join(", ", changes)}");
    }

    [Fact]
    public async Task An_empty_file_keeps_what_the_disk_got_as_its_base()
    {
        var (project, file, _) = await NewProjectAsync();
        file.Content = "";
        Assert.True(await _files.UpdateAsync(file), $"saving an empty file should work: {_files.LastError}");
        Assert.Empty(await _files.ScanExternalChangesAsync(project));
    }

    [Fact]
    public async Task A_save_of_a_file_deleted_outside_Kmila_stops_and_says_so()
    {
        var (_, file, path) = await NewProjectAsync();
        File.Delete(path);
        file.Content = "-- Kmila's edit";
        var result = await _files.SaveAsync(file);
        Assert.True(!result.Ok && result.Stopped is { State: DiskSyncState.DeletedOutside, DiskText: null },
            $"the save should stop as deleted outside Kmila; got Ok={result.Ok}, Stopped={result.Stopped}, error '{_files.LastError}'");
        Assert.False(File.Exists(path), "the file deleted outside Kmila should not come back by itself");
    }

    [Theory]
    [InlineData("counter.vhd", true)]
    [InlineData("rtl/alu.vhd", true)]
    [InlineData("rtl", true)]
    [InlineData(".git/index", false)]
    [InlineData(".git/hooks/pre-commit.json", false)]
    [InlineData("notes.bin", false)]
    [InlineData(".hidden.vhd", true)]
    public void Only_project_text_files_outside_dot_folders_wake_the_check(string rel, bool expected)
    {
        var full = Path.Combine(_root, "p", rel.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(ProjectFiles.IsWatchedProjectPath(Path.Combine(_root, "p"), full) == expected,
            $"'{rel}' should {(expected ? "" : "not ")}set off the check of changes outside Kmila");
    }

    [Fact]
    public async Task The_sync_applies_only_the_users_choice_and_remembers_an_ignored_file()
    {
        var (project, file, path) = await NewProjectAsync();
        using var sync = new ProjectDiskSync(_files, project);
        File.WriteAllText(path, "-- the agent's edit");
        File.WriteAllText(Path.Combine(project.BasePath, "scratch.vhd"), "-- a scratch file");
        Assert.True(await sync.RefreshAsync(_ => Task.FromResult<string?>(null)), "the first check should find the two files");
        Assert.True(File.ReadAllText(path) == "-- the agent's edit", "a check alone must not write anything");

        var changed = sync.Changes.Single(c => c.RelativePath == "counter.vhd");
        var kept = await sync.ApplyAsync(new ExternalResolutionRequest(changed, ExternalResolution.KeepKmila, null), file);
        Assert.True(kept.Ok, $"keeping Kmila's version should work: {kept.Error}");
        Assert.Equal("-- saved v1", File.ReadAllText(path));

        var scratch = sync.Changes.Single(c => c.RelativePath == "scratch.vhd");
        Assert.True((await sync.ApplyAsync(new ExternalResolutionRequest(scratch, ExternalResolution.Ignore, null), null)).Ok);
        await sync.RefreshAsync(_ => Task.FromResult<string?>(null));
        Assert.True(sync.Changes.Count == 0, $"nothing should differ after the choices; got {string.Join(", ", sync.Changes)}");
    }
}
