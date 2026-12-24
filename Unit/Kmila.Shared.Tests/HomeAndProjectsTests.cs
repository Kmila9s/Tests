using System.Text.Json;
using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Examples;
using Kmila.Shared.Services.Ui;
using Kmila.Shared.Services.VisualRun;
using Kmila.Shared.Services.Waveform;
using Kmila.Shared.Tests.Content;
using Microsoft.Extensions.Logging.Abstractions;
using static Kmila.Shared.Services.ProjectBundleService;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// UI1-F: what Inicio and Proyectos stand on. The order of the project list (last
// opened first), its short dates, the run in miniature (the slice of a signal a
// trace draws), the built-in examples («Abrir un ejemplo») and a saved example
// that cannot become a project, which must say why (rule 25).
// ─────────────────────────────────────────────────────────────────────────────
public class HomeAndProjectsTests
{
    // ── Project order ──────────────────────────────────────────────────────

    private static Project P(int id, string name, int daysAgo) =>
        new() { Id = id, Name = name, CreationTime = new DateTime(2026, 12, 6, 12, 0, 0).AddDays(-daysAgo) };

    [Fact]
    public void The_last_opened_come_first_then_the_newest()
    {
        var projects = new[] { P(1, "Alu", 30), P(2, "Bcd", 1), P(3, "Contador", 10), P(4, "Decodificador", 1), P(5, "Fsm", 3) };
        // 3 opened last, then 1; 99 no longer exists.
        var got = ProjectOrder.LastOpenedFirst(projects, [3, 99, 1]).Select(p => p.Id).ToList();
        int[] expected = [3, 1, 2, 4, 5];
        Assert.True(got.SequenceEqual(expected),
            $"expected the opened ones in their order (3, 1), then the rest newest first and by name on a tie (2 «Bcd», 4 «Decodificador», 5); got {string.Join(", ", got)}");
    }

    [Fact]
    public void A_project_opened_twice_keeps_its_most_recent_place()
    {
        var projects = new[] { P(1, "a", 0), P(2, "b", 0) };
        var got = ProjectOrder.LastOpenedFirst(projects, [2, 1, 2]).Select(p => p.Id).ToList();
        Assert.True(got.SequenceEqual([2, 1]), $"an id repeated in the recents keeps its first (most recent) rank; got {string.Join(", ", got)}");
    }

    // ── Short dates ────────────────────────────────────────────────────────

    [Fact]
    public void A_date_is_today_yesterday_some_days_or_the_date()
    {
        // Before the dictionaries load, the translator echoes each key: the test reads which one was chosen.
        using var t = new Traductor();
        var now = new DateTime(2026, 12, 6, 0, 30, 0);
        var old = new DateTime(2026, 11, 20, 23, 0, 0);
        var got = (
            RelativeDate.Format(now.AddMinutes(-10), now, t),
            RelativeDate.Format(new DateTime(2026, 12, 5, 23, 59, 0), now, t),
            RelativeDate.Format(new DateTime(2026, 12, 3, 8, 0, 0), now, t),
            RelativeDate.Format(old, now, t),
            RelativeDate.Format(DateTime.MinValue, now, t));
        var expected = ("DATE_TODAY", "DATE_YESTERDAY", "3DATE_DAYS_SHORT", old.ToString("d", t.Culture), "—");
        Assert.True(got == expected,
            $"calendar days, not 24-hour spans (23:59 of the day before is yesterday); a project with no date is «—»\n  expected: {expected}\n  got:      {got}");
    }

    // ── The slice of a signal a trace draws ────────────────────────────────

    private static WaveformSignal Bit(params long[] times) => new()
    {
        Name = "q",
        DataType = "std_logic",
        PortType = "OUT",
        Transitions = times.Select((t, i) => WaveformTransition.AtFs(WaveformData.StartOfNs(t), i % 2, null)).ToList(),
    };

    [Fact]
    public void A_slice_enters_with_the_level_at_its_start_and_keeps_the_changes_inside()
    {
        var w = WaveTraceGeometry.SliceFs(Bit(0, 10, 20, 30, 40), WaveformData.StartOfNs(15), WaveformData.StartOfNs(30));
        Assert.True(w is not null, "a signal that changes has a slice");
        var got = (w!.Value.Entry.TimeNs, w.Value.HaveEntry, string.Join(",", w.Value.Points.Select(p => p.TimeNs)));
        Assert.True(got == (10L, true, "20,30"),
            $"over [15, 30] the trace starts at the change of 10 ns and draws 20 and 30 (30 is the window's end, inside); got entry {got.Item1}, known {got.Item2}, changes [{got.Item3}]");
    }

    [Fact]
    public void A_slice_before_the_first_change_has_no_known_entry()
    {
        var w = WaveTraceGeometry.SliceFs(Bit(10, 20), 0, WaveformData.StartOfNs(100))!.Value;
        var got = (w.Entry.TimeNs, w.HaveEntry, string.Join(",", w.Points.Select(p => p.TimeNs)));
        Assert.True(got == (10L, false, "10,20"),
            $"a window that starts before the first change takes that change as the entry without claiming it (a bus then writes no value at the left edge); got entry {got.Item1}, known {got.Item2}, changes [{got.Item3}]");
        Assert.True(WaveTraceGeometry.SliceFs(new WaveformSignal { Name = "never" }, 0, WaveformData.StartOfNs(100)) is null,
            "a signal with no changes at all has no slice (nothing to draw)");
    }

    // ── Built-in examples ──────────────────────────────────────────────────

    public static TheoryData<string> ExampleIds()
    {
        var data = new TheoryData<string>();
        foreach (var e in ExampleCatalog.All) data.Add(e.Id);
        return data;
    }

    [Fact]
    public void The_example_ids_are_unique_and_each_has_its_glyph()
    {
        var dupes = ExampleCatalog.All.GroupBy(e => e.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dupes.Count == 0, $"an example id is listed twice in ExampleCatalog: {string.Join(", ", dupes)}");
        var plain = ExampleCatalog.All.Where(e => ExampleCatalog.IconOf(e.Id) == BlazorBootstrap.IconName.FileEarmarkCode).Select(e => e.Id).ToList();
        Assert.True(plain.Count == 0, $"every example has its own glyph in the gallery; these fall back to the plain file one: {string.Join(", ", plain)}");
        Assert.True(ExampleCatalog.Of("no-such-example") is null, "Of() of an unknown id must be null");
    }

    [Theory]
    [MemberData(nameof(ExampleIds))]
    public void An_example_brings_its_files_a_canvas_that_reads_and_its_testbench(string id)
    {
        var e = ExampleCatalog.Of(id);
        Assert.True(e is not null, $"ExampleCatalog.Of(\"{id}\") returned null although All lists it");
        var extras = e!.ExtraFiles?.Invoke().ToList() ?? [];
        Assert.True(!string.IsNullOrWhiteSpace(e.Vhd) || extras.Count > 0,
            $"example «{id}» has no main design and no extra files: opening it would make an empty project");

        Assert.True(KvizSerializer.TryRead(e.Kviz, out var doc, out var error),
            $"the Visual canvas of example «{id}» is not a .kviz document" +
            (error is null ? " (empty)" : $": line {error.LineNumber}, position {error.BytePositionInLine}: {error.Message}"));
        Assert.True(doc!.Components.Count > 0, $"the canvas of example «{id}» has no widgets; the gallery promises a wired canvas");

        if (e.TestbenchFile is { } tb)
        {
            var names = extras.Select(f => f.FileName).ToList();
            Assert.True(names.Contains(tb),
                $"example «{id}» opens with the testbench «{tb}», which is not among its files: {string.Join(", ", names)}");
        }
    }

    [Fact]
    public void Every_example_has_its_name_and_description_in_the_dictionary()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ContentRoot.Path, "Dictionaries", "es.json")));
        var missing = ExampleCatalog.All
            .SelectMany(e => new[] { (e.Id, Key: e.NameKey), (e.Id, Key: e.DescKey) })
            .Where(k => !doc.RootElement.TryGetProperty(k.Key, out _))
            .Select(k => $"{k.Id}: {k.Key}")
            .ToList();
        Assert.True(missing.Count == 0, $"the gallery would show raw keys; missing from es.json: {string.Join("; ", missing)}");
    }
}

/// <summary>A saved example («Tus ejemplos») whose package is gone says so, with its name or id.</summary>
public sealed class UserSampleMissingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"kmila_samples_{Guid.NewGuid():N}");
    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;
    private readonly UserSampleService _samples;

    public UserSampleMissingTests()
    {
        Directory.CreateDirectory(_root);
        _db = new ApplicationDbContext(Path.Combine(_root, "kmila.db"));
        _projects = new Projects(NullLogger<Projects>.Instance, _db);
        _files = new ProjectFiles(NullLogger<ProjectFiles>.Instance, _db);
        var bundles = new ProjectBundleService(_db, _projects, _files, new ConfigurationService(_db), new SimulationSnapshotStore(_db));
        _samples = new UserSampleService(_db, bundles);
    }

    public void Dispose()
    {
        // As in ProjectBundleServiceTests: wait for the repositories' own init before closing SQLite.
        _projects.GetListAsync().GetAwaiter().GetResult();
        _files.GetListAsync().GetAwaiter().GetResult();
        _db.CloseAsync().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException ex) { Console.Error.WriteLine($"[UserSampleMissingTests] temp folder {_root} left behind: {ex.Message}"); }
    }

    [Fact]
    public async Task A_saved_example_that_is_gone_says_which_one()
    {
        var made = await _samples.CreateProjectFromSampleAsync(42, _root);
        var got = (made.Project is null, made.Failure, made.Detail);
        Assert.True(got == (true, BundleImportFailure.SampleMissing, "#42"),
            $"opening a saved example that no longer exists must fail as SampleMissing naming it («#42» when it has no title); got project {(made.Project is null ? "none" : made.Project.Name)}, {made.Failure} «{made.Detail}»");
    }
}
