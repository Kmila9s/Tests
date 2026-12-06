using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services;
using Microsoft.Extensions.Logging.Abstractions;
using static Kmila.Shared.Services.ProjectBundleService;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// UI1-D3: the .kmila package behind «Export project» / «Import project» (Settings
// and the editor's ⋯ menu). A package goes out and comes back as a new project
// with the same files; a file that is not a package says why (rule 25), with the
// line and position where its JSON breaks.
// ─────────────────────────────────────────────────────────────────────────────
public sealed class ProjectBundleServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_bundle_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;
    private readonly ProjectBundleService _bundles;

    public ProjectBundleServiceTests()
    {
        Directory.CreateDirectory(_root);
        _db = new ApplicationDbContext(Path.Combine(_root, "kmila.db"));
        _projects = new Projects(NullLogger<Projects>.Instance, _db);
        _files = new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db);
        _bundles = new ProjectBundleService(_db, _projects, _files, new ConfigurationService(_db), new SimulationSnapshotStore(_db));
    }

    public void Dispose()
    {
        // Projects and ProjectFiles start InitDBAsync in their constructors; a test that never reaches
        // the database (a package rejected before it) would close SQLite under that running init and
        // crash the test host. Their GetListAsync waits for it.
        _projects.GetListAsync().GetAwaiter().GetResult();
        _files.GetListAsync().GetAwaiter().GetResult();
        _db.CloseAsync().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[ProjectBundleServiceTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    private async Task<Project> NewProjectAsync(string name, params (string Dir, string Name, string Content)[] files)
    {
        var project = new Project { Name = name, Description = "a counter", BasePath = Path.Combine(_root, "Projects", name) };
        Directory.CreateDirectory(project.BasePath);
        Assert.True(await _projects.CreateAsync(project), $"could not create the source project {name}: {_projects.LastError}");
        foreach (var (dir, file, content) in files)
            Assert.True(await _files.CreateAsync(new ProjectFile { Project = project, DirectoryPath = dir, FileName = file, Content = content }),
                $"could not create {dir}/{file} in {name}: {_files.LastError}");
        return project;
    }

    [Fact]
    public async Task A_package_comes_back_as_a_new_project_with_the_same_files()
    {
        var source = await NewProjectAsync("Contador",
            ("", "counter.vhd", "entity counter is end;"),
            ("tb", "counter_tb.vhd", "entity counter_tb is end;"));

        var json = await _bundles.ExportAsync(source);
        var result = await _bundles.ImportAsync(json, _root);

        Assert.True(result.Project is not null,
            $"expected a new project; got failure {result.Failure} «{result.Detail}» (line {result.Line}, position {result.Position})");
        Assert.True(result.Project!.Name == "Contador (imported)",
            $"an import never takes an existing name; expected «Contador (imported)», got «{result.Project.Name}»");
        Assert.True(result.Project.Description == "a counter", $"the description travels in the package; got «{result.Project.Description}»");
        Assert.True(result.SkippedFiles.Count == 0, $"no file should be skipped; skipped: {string.Join("; ", result.SkippedFiles)}");

        var files = (await _files.GetProjectFilesAsync(result.Project))
            .Select(f => $"{f.DirectoryPath}/{f.FileName}={f.Content}").OrderBy(s => s).ToList();
        var expected = new[] { "/counter.vhd=entity counter is end;", "tb/counter_tb.vhd=entity counter_tb is end;" };
        Assert.True(files.SequenceEqual(expected),
            $"the imported files (folder/name=content) must match the exported ones\n  expected: {string.Join(" | ", expected)}\n  got:      {string.Join(" | ", files)}");

        var again = await _bundles.ImportAsync(json, _root);
        Assert.True(again.Project?.Name == "Contador (imported 2)",
            $"a second import of the same package gets the next free name; got «{again.Project?.Name}» ({again.Failure} {again.Detail})");
    }

    [Fact]
    public async Task A_file_that_is_not_JSON_says_where_it_breaks()
    {
        const string broken = "{\n  \"SchemaVersion\": 2,\n  \"Project\": { \"Name\": \"x\" \n  oops\n}";
        var result = await _bundles.ImportAsync(broken, _root);

        Assert.True(result.Project is null && result.Failure == BundleImportFailure.NotJson,
            $"expected NotJson without a project; got {result.Failure}, project «{result.Project?.Name}»");
        Assert.True(result.Line == 4, $"the JSON breaks at «oops», line 4 counting from 1; got line {result.Line} («{result.Detail}»)");
        Assert.True(result.Position >= 1, $"the position counts from 1; got {result.Position}");
        Assert.False(string.IsNullOrWhiteSpace(result.Detail), "the parser's reason must be kept for the message");
        Assert.True((await _projects.GetListAsync() ?? new()).Count == 0, "a broken file must not leave a project behind");

        var (name, problem) = ProjectBundleService.Peek(broken);
        Assert.True(name is null && problem?.Failure == BundleImportFailure.NotJson && problem.Line == result.Line,
            $"Peek must report what ImportAsync reports; got name «{name}», {problem?.Failure} at line {problem?.Line}");
    }

    [Fact]
    public async Task JSON_without_a_project_block_is_not_a_package()
    {
        var result = await _bundles.ImportAsync("{ \"SchemaVersion\": 2, \"Files\": [] }", _root);
        Assert.True(result.Project is null && result.Failure == BundleImportFailure.NoProject,
            $"expected NoProject; got {result.Failure} «{result.Detail}», project «{result.Project?.Name}»");

        var (name, problem) = ProjectBundleService.Peek("{ \"Project\": { \"Name\": \"Semáforo\" } }");
        Assert.True(name == "Semáforo" && problem is null, $"Peek reads the project's name of a good package; got «{name}», {problem?.Failure}");
    }

    [Fact]
    public async Task A_file_that_cannot_be_written_is_listed_with_its_reason()
    {
        // The same file twice: the second copy collides with the first and is reported, not dropped in silence.
        const string json = "{ \"SchemaVersion\": 2, \"Project\": { \"Name\": \"Dup\" }, \"Files\": [" +
                            "{ \"FileName\": \"a.vhd\", \"Content\": \"-- 1\" }, { \"FileName\": \"a.vhd\", \"Content\": \"-- 2\" } ] }";
        var result = await _bundles.ImportAsync(json, _root);

        Assert.True(result.Project is not null, $"the project is still created; got {result.Failure} «{result.Detail}»");
        Assert.True(result.SkippedFiles.Count == 1 && result.SkippedFiles[0].StartsWith("a.vhd: ", StringComparison.Ordinal),
            $"expected one skipped entry «a.vhd: <reason>»; got [{string.Join("; ", result.SkippedFiles)}]");
    }
}

// The stem of an exported file's name (package, VCD, images), without a database (each instance of the class above opens one).
public class ExportFileNameTests
{
    [Theory]
    [InlineData("Contador 0–9999", "Contador_0_9999")]
    [InlineData("a/b:c", "a_b_c")]
    [InlineData("kmila-waveform_0ns-40ns", "kmila-waveform_0ns-40ns")]
    [InlineData("Semáforo v1.2", "Semáforo_v1.2")]
    [InlineData("Sample · Demo board", "Sample_Demo_board")]
    [InlineData("   ", "project")]
    [InlineData(null, "project")]
    public void Only_letters_digits_and_dash_underscore_dot_stay(string? stem, string expected)
    {
        var got = Kmila.Shared.Services.Export.ExportFileName.Safe(stem, "project");
        Assert.True(got == expected, $"stem for «{stem ?? "(null)"}»: expected «{expected}», got «{got}»");
    }
}
