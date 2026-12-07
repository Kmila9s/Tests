using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.Workbench;
using Kmila.Shared.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// UI2-A7: a project's own workbench arrangement (.kmila-layout.json) and «Guardar acomodo». The
// project's file wins over the global one; one that cannot be read says where and the global one
// is used; it travels in the .kmila package; saving for every project lets go of the project's own.
// ─────────────────────────────────────────────────────────────────────────────
public sealed class ProjectLayoutStoreTests : IDisposable
{
    private static readonly WorkbenchPanelRegistry Registry = WorkbenchPanelRegistry.CreateDefault();

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_layout_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;
    private readonly ProjectLayoutStore _store;
    private readonly FakeLocalStorage _storage = new();

    public ProjectLayoutStoreTests()
    {
        Directory.CreateDirectory(_root);
        _db = new ApplicationDbContext(Path.Combine(_root, "kmila.db"));
        _projects = new Projects(NullLogger<Projects>.Instance, _db);
        _files = new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db);
        _store = new ProjectLayoutStore(_files, Registry);
    }

    public void Dispose()
    {
        // Projects and ProjectFiles start InitDBAsync in their constructors; wait for it before closing.
        _projects.GetListAsync().GetAwaiter().GetResult();
        _files.GetListAsync().GetAwaiter().GetResult();
        _db.CloseAsync().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[ProjectLayoutStoreTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    private async Task<Project> NewProjectAsync(string name)
    {
        var project = new Project { Name = name, Description = "a counter", BasePath = Path.Combine(_root, "Projects", name) };
        Directory.CreateDirectory(project.BasePath);
        Assert.True(await _projects.CreateAsync(project), $"could not create the project {name}: {_projects.LastError}");
        Assert.True(await _files.CreateAsync(new ProjectFile { Project = project, DirectoryPath = "", FileName = "counter.vhd", Content = "entity counter is end;" }),
            $"could not create counter.vhd in {name}: {_files.LastError}");
        return project;
    }

    private WorkbenchState NewState() => new(
        new UserPreferences(new SafeJs(_storage, NullLogger<SafeJs>.Instance)), _store, Registry, NullLogger<WorkbenchState>.Instance);

    private static WorkbenchLayout Factory() => WorkbenchPresets.Create(WbPreset.Factory, Registry);

    private static WorkbenchLayout Moved() =>
        WorkbenchOps.Move(Factory(), WbPanelIds.Output, new WbDropZone(WbZone.Right), Registry);

    private static string Json(WorkbenchLayout? l) => l is null ? "none" : WorkbenchLayoutJson.Write(l);

    private async Task<string> FileNamesAsync(Project p) =>
        string.Join(" ", (await _files.GetProjectFilesAsync(p)).Select(f => f.FileName).OrderBy(n => n));

    [Fact]
    public async Task A_project_arrangement_is_a_file_at_its_root_that_reads_back_the_same()
    {
        var project = await NewProjectAsync("Contador");
        var none = await _store.ReadAsync(project);
        Assert.True(!none.Exists && none.Layout is null && none.Problem is null,
            $"a new project should have no arrangement of its own; got exists={none.Exists}, problem «{none.Problem?.Reason}»");

        Assert.True(await _store.WriteAsync(project, Moved()) is null, $"writing the arrangement should work; files: {await FileNamesAsync(project)}");
        var disk = Path.Combine(project.BasePath, ProjectLayoutStore.FileName);
        Assert.True(File.Exists(disk), $"the arrangement should be a file at the project's root ({disk}); files in the project: {await FileNamesAsync(project)}");

        var read = await _store.ReadAsync(project);
        Assert.True(read.Exists && read.Layout is not null && WorkbenchLayoutJson.Same(read.Layout, Moved()),
            $"the arrangement should read back as written; problem «{read.Problem?.Reason}»\n  expected {Json(Moved())}\n  got      {Json(read.Layout)}");

        Assert.True(await _store.WriteAsync(project, Factory()) is null, "writing again should replace the file");
        var again = await _store.ReadAsync(project);
        Assert.True(again.Layout is not null && WorkbenchLayoutJson.Same(again.Layout, Factory())
                    && (await _files.GetProjectFilesAsync(project)).Count(f => f.FileName == ProjectLayoutStore.FileName) == 1,
            $"a second save should replace the one file, not add another; files: {await FileNamesAsync(project)}");
    }

    [Fact]
    public async Task A_broken_project_file_says_the_line_and_position_and_the_global_one_is_used()
    {
        var project = await NewProjectAsync("Roto");
        Assert.True(await _files.CreateAsync(new ProjectFile { Project = project, DirectoryPath = "", FileName = ProjectLayoutStore.FileName, Content = "{\n  \"version\": 1,\n  \"zones\": [oops\n}" }),
            $"could not create the broken file: {_files.LastError}");
        _storage.Items[PrefKey.Workbench.Name] = WorkbenchLayoutJson.Write(Moved());

        var state = NewState();
        await state.OpenProjectAsync(project);
        Assert.True(state.LoadProblem is { InProject: true } issue && issue.Problem.Line == 3 && issue.Problem.Position > 0,
            $"the broken project file should be reported as the project's, at line 3 with a position; got {(state.LoadProblem is null ? "no problem" : $"in project={state.LoadProblem.InProject}, line {state.LoadProblem.Problem.Line}, position {state.LoadProblem.Problem.Position}: {state.LoadProblem.Problem.Reason}")}");
        Assert.True(state.Origin == WbSaveScope.AllProjects && state.HasProjectFile && WorkbenchLayoutJson.Same(state.Layout, Moved()),
            $"the global arrangement should be on show while the project's file stays (to fix or replace); origin {state.Origin}, has file {state.HasProjectFile}\n  expected {Json(Moved())}\n  got      {Json(state.Layout)}");
    }

    [Fact]
    public async Task The_project_arrangement_wins_over_the_global_one_and_opening_drops_the_draft()
    {
        var own = await NewProjectAsync("Propio");
        var plain = await NewProjectAsync("Sencillo");
        Assert.True(await _store.WriteAsync(own, Moved()) is null, "could not write the project's arrangement");

        var state = NewState();
        await state.OpenProjectAsync(own);
        Assert.True(state.Origin == WbSaveScope.ThisProject && WorkbenchLayoutJson.Same(state.Layout, Moved()),
            $"a project with its own arrangement should show it; origin {state.Origin}, layout {Json(state.Layout)}");

        state.Apply(l => WorkbenchOps.Move(l, WbPanelIds.Problems, new WbDropZone(WbZone.Left), Registry));
        Assert.True(state.IsDirty, "a change should be a draft until saved");

        await state.OpenProjectAsync(plain);
        Assert.True(state.Origin == WbSaveScope.AllProjects && !state.IsDirty && WorkbenchLayoutJson.Same(state.Layout, Factory()),
            $"a project without its own arrangement should show the global one (the factory one here), with no draft; origin {state.Origin}, dirty {state.IsDirty}, layout {Json(state.Layout)}");

        await state.OpenProjectAsync(own);
        Assert.True(WorkbenchLayoutJson.Same(state.Layout, Moved()),
            $"reopening should show what was saved, not the draft; got {Json(state.Layout)}");
    }

    [Fact]
    public async Task Saving_for_this_project_writes_its_file_and_for_every_project_lets_go_of_it()
    {
        var project = await NewProjectAsync("Guardar");
        var state = NewState();
        await state.OpenProjectAsync(project);

        state.Apply(_ => Moved());
        var failure = await state.SaveAsync(WbSaveScope.ThisProject);
        var read = await _store.ReadAsync(project);
        Assert.True(failure is null && state.Origin == WbSaveScope.ThisProject && !state.IsDirty && state.HasProjectFile
                    && read.Layout is not null && WorkbenchLayoutJson.Same(read.Layout, Moved()),
            $"saving for this project should write its file and leave no draft; failure {failure?.Step} «{failure?.Reason}», origin {state.Origin}, dirty {state.IsDirty}, file {Json(read.Layout)}");
        Assert.True(!_storage.Items.ContainsKey(PrefKey.Workbench.Name),
            "saving for this project should not touch the global arrangement");

        state.Apply(l => WorkbenchOps.Move(l, WbPanelIds.Waves, new WbDropZone(WbZone.Left), Registry));
        var shaped = state.Layout;
        failure = await state.SaveAsync(WbSaveScope.AllProjects);
        Assert.True(failure is null && state.Origin == WbSaveScope.AllProjects && !state.HasProjectFile && !state.IsDirty
                    && !(await _store.ReadAsync(project)).Exists,
            $"saving for every project should remove the project's own file; failure {failure?.Step} «{failure?.Reason}», origin {state.Origin}, files: {await FileNamesAsync(project)}");
        var (global, problem) = WorkbenchLayoutJson.Read(_storage.Items.GetValueOrDefault(PrefKey.Workbench.Name) ?? "", Registry);
        Assert.True(global is not null && WorkbenchLayoutJson.Same(global, shaped),
            $"the global arrangement should be the one on show when saved; problem «{problem?.Reason}»\n  expected {Json(shaped)}\n  got      {Json(global)}");
    }

    [Fact]
    public async Task Going_back_to_the_global_one_removes_the_file_and_a_refused_save_keeps_the_draft()
    {
        var project = await NewProjectAsync("Volver");
        Assert.True(await _store.WriteAsync(project, Moved()) is null, "could not write the project's arrangement");
        var state = NewState();
        await state.OpenProjectAsync(project);

        var failure = await state.UseGlobalAsync();
        Assert.True(failure is null && state.Origin == WbSaveScope.AllProjects && !state.HasProjectFile
                    && WorkbenchLayoutJson.Same(state.Layout, Factory()) && !(await _store.ReadAsync(project)).Exists,
            $"going back to the global one should remove the file and show the global (factory) arrangement; failure «{failure?.Reason}», origin {state.Origin}, layout {Json(state.Layout)}, files: {await FileNamesAsync(project)}");

        _storage.Refuse = true;
        state.Apply(_ => Moved());
        failure = await state.SaveAsync(WbSaveScope.AllProjects);
        Assert.True(failure is { Step: WbSaveStep.WriteGlobal } && state.IsDirty && WorkbenchLayoutJson.Same(state.Layout, Moved()),
            $"a save the storage refuses should say which step failed and keep the draft on show; got {(failure is null ? "no failure" : $"{failure.Step} «{failure.Reason}»")}, dirty {state.IsDirty}");
    }

    [Fact]
    public async Task The_project_arrangement_travels_in_the_kmila_package()
    {
        var source = await NewProjectAsync("Viajero");
        Assert.True(await _store.WriteAsync(source, Moved()) is null, "could not write the project's arrangement");
        var bundles = new ProjectBundleService(_db, _projects, _files, new ConfigurationService(_db), new SimulationSnapshotStore(_db));

        var json = await bundles.ExportAsync(source);
        var result = await bundles.ImportAsync(json, _root);
        Assert.True(result.Project is not null,
            $"the package should import; got failure {result.Failure} «{result.Detail}» (line {result.Line}, position {result.Position})");

        var read = await _store.ReadAsync(result.Project!);
        Assert.True(read.Layout is not null && WorkbenchLayoutJson.Same(read.Layout, Moved()),
            $"the imported project should bring its arrangement; files {await FileNamesAsync(result.Project!)}, problem «{read.Problem?.Reason}»\n  expected {Json(Moved())}\n  got      {Json(read.Layout)}");
    }
}
