using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.2.8 B: removing a project removes the rows keyed by its id — files, saved runs and its per-project settings —
/// and nothing of any other project; the schema stays as it was (rule 36: rows only). Before, only the
/// <see cref="Project"/> row went and the rest stayed orphaned in the user's database. A temporary database, never the
/// real one.
/// </summary>
public sealed class ProjectRemovalTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_remove_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;

    public ProjectRemovalTests()
    {
        Directory.CreateDirectory(_root);
        _db = new ApplicationDbContext(Path.Combine(_root, "kmila.db"));
        _projects = new Projects(NullLogger<Projects>.Instance, _db);
    }

    public void Dispose()
    {
        // As in ProjectBundleServiceTests: wait for the repository's own init before closing SQLite.
        _projects.GetListAsync().GetAwaiter().GetResult();
        _db.CloseAsync().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[ProjectRemovalTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    private async Task<Project> MakeAsync(string name)
    {
        var project = new Project { Name = name, BasePath = Path.Combine(_root, "Projects", name) };
        Assert.True(await _projects.CreateAsync(project), $"creating project {name} failed: {_projects.LastError}");
        await _db.InsertAsync(new ProjectFile { ProjectId = project.Id, FileName = "top.vhd", Content = "-- top" });
        await _db.InsertAsync(new ProjectFile { ProjectId = project.Id, FileName = "tb.vhd", Content = "-- tb" });
        await _db.InsertAsync(new SimulationSnapshot { ProjectId = project.Id, Label = name });
        await _db.SetProjectMainFileAsync(project.Id, "top.vhd");
        await _db.SetProjectTestbenchAsync(project.Id, "tb.vhd");
        return project;
    }

    private async Task<string> RowsOfAsync(Project p) =>
        $"files={await _db.ProjectFiles.Where(f => f.ProjectId == p.Id).CountAsync()} " +
        $"runs={await _db.SimulationSnapshots.Where(s => s.ProjectId == p.Id).CountAsync()} " +
        $"main=\"{await _db.GetProjectMainFileAsync(p.Id)}\" testbench=\"{await _db.GetProjectTestbenchAsync(p.Id)}\" " +
        $"project={await _db.Projects.Where(x => x.Id == p.Id).CountAsync()}";

    private async Task<string> SchemaAsync() =>
        string.Join('\n', await _db.QueryScalarsAsync<string>("SELECT sql FROM sqlite_master WHERE sql IS NOT NULL ORDER BY name"));

    [Fact]
    public async Task Removing_a_project_removes_its_rows_and_keeps_the_other_projects_and_the_schema()
    {
        var gone = await MakeAsync("gone");
        var kept = await MakeAsync("kept");
        string keptBefore = await RowsOfAsync(kept);
        string schemaBefore = await SchemaAsync();

        Assert.True(await _projects.RemoveAsync(gone), $"removing the project failed: {_projects.LastError}");

        string goneAfter = await RowsOfAsync(gone);
        Assert.True(goneAfter == "files=0 runs=0 main=\"\" testbench=\"\" project=0",
            $"a removed project should leave no files, saved runs, settings or project row; left: {goneAfter}");
        string keptAfter = await RowsOfAsync(kept);
        Assert.True(keptAfter == keptBefore,
            $"removing another project should not touch this one's rows\nbefore: {keptBefore}\nafter:  {keptAfter}");
        Assert.True(!Directory.Exists(gone.BasePath) && Directory.Exists(kept.BasePath),
            $"the removed project's folder should go and the other's stay; removed exists={Directory.Exists(gone.BasePath)}, kept exists={Directory.Exists(kept.BasePath)}");
        string schemaAfter = await SchemaAsync();
        Assert.True(schemaAfter == schemaBefore, $"removing a project must not change the schema (rule 36)\n--- before ---\n{schemaBefore}\n--- after ---\n{schemaAfter}");
    }
}
