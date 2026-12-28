using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

/// <summary>
/// User decision 2026-12-13 (handoff «Pendientes», UI2-C7–C11): before a run, the files missing on disk are written
/// from the database, which every save updates, never from the editor's copies in memory (a stale copy once
/// overwrote a save, UI2-C11). A file already on disk is left as it is, so an edit made outside Kmila is not lost.
/// </summary>
public sealed class ProjectFilesMaterializeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_materialize_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;

    public ProjectFilesMaterializeTests()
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
        catch (IOException ex) { Console.Error.WriteLine($"[ProjectFilesMaterializeTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    private async Task<(Project Project, ProjectFile File)> NewProjectAsync()
    {
        var project = new Project { Name = "Materializar", Description = "a counter", BasePath = Path.Combine(_root, "Projects", "Materializar") };
        Directory.CreateDirectory(project.BasePath);
        Assert.True(await _projects.CreateAsync(project), $"could not create the project: {_projects.LastError}");
        var file = new ProjectFile { Project = project, DirectoryPath = "", FileName = "counter.vhd", Content = "-- saved v1" };
        Assert.True(await _files.CreateAsync(file), $"could not create counter.vhd: {_files.LastError}");
        var stored = await _files.FindRootFileAsync(project, "counter.vhd");
        Assert.True(stored is not null, "the project should list counter.vhd after creating it");
        stored!.Project = project;
        return (project, stored);
    }

    [Fact]
    public async Task A_file_missing_on_disk_is_written_from_the_last_save()
    {
        var (project, file) = await NewProjectAsync();
        file.Content = "-- saved v2";
        Assert.True(await _files.UpdateAsync(file), $"saving v2 should work: {_files.LastError}");
        var path = Path.Combine(project.BasePath, "counter.vhd");
        File.Delete(path);

        await _files.MaterializeToDiskAsync(project);

        Assert.True(File.Exists(path), $"{path} should be written back from the database");
        var onDisk = await File.ReadAllTextAsync(path);
        Assert.True(onDisk == "-- saved v2",
            $"the disk should hold the last save (\"-- saved v2\"), not an older copy (\"-- saved v1\"); it holds \"{onDisk}\"");
    }

    [Fact]
    public async Task A_file_on_disk_is_left_as_it_is()
    {
        var (project, _) = await NewProjectAsync();
        var path = Path.Combine(project.BasePath, "counter.vhd");
        await File.WriteAllTextAsync(path, "-- edited outside Kmila");

        await _files.MaterializeToDiskAsync(project);

        var onDisk = await File.ReadAllTextAsync(path);
        Assert.True(onDisk == "-- edited outside Kmila",
            $"a file already on disk should not be overwritten (an edit made outside Kmila); it now holds \"{onDisk}\"");
    }
}
