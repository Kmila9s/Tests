using Kmila.Frontend;
using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Reference;

namespace Kmila.Shared.Tests.TestKit;

/// <summary>
/// v3.0.8: the multi-variant case model (case.json + variants/&lt;lang&gt;/variant.json),
/// the per-case verdict and the known-gaps ratchet.
/// </summary>
public class CaseModelTests
{
    private static readonly HdlLanguage Fake = new("fakehdl", "FakeHDL", [".fk"], "//", "fakehdl", true);

    private const string Golden = "$timescale 1 fs $end $scope module tb $end $var reg 1 ! y $end $upscope $end $enddefinitions $end #0 0! #5000000 1!";

    private static HdlVariants<VariantOutcome> Outcomes(params (string Id, VariantOutcome Outcome)[] items) =>
        Outcomes(HdlRegistry.Default, items);

    private static HdlVariants<VariantOutcome> Outcomes(HdlRegistry registry, params (string Id, VariantOutcome Outcome)[] items) =>
        HdlVariants<VariantOutcome>.FromIds(items.ToDictionary(i => i.Id, i => i.Outcome), registry);

    [Fact]
    public void Loader_ReadsTheSpecAndEachVariant()
    {
        string dir = Directory.CreateTempSubdirectory("kmila-case").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "case.json"), """
                { "version": 2, "id": "001-and", "title": "AND", "ports": [ { "name": "a", "dir": "in", "width": 1 }, { "name": "y", "dir": "out", "width": 1 } ],
                  "durationNs": 40 }
                """);
            Directory.CreateDirectory(Path.Combine(dir, "variants", "vhdl"));
            File.WriteAllText(Path.Combine(dir, "variants", "vhdl", "variant.json"), """
                { "language": "vhdl", "sources": [ "and.vhdl", "tb.vhdl" ], "top": "tb", "entity": "and_gate", "standard": "93c" }
                """);
            var c = CaseLoader.Load(dir);
            Assert.Equal("001-and", c.Spec.Id);
            Assert.Equal(["y"], c.Spec.Outputs);
            Assert.Equal("a", c.Spec.Inputs.Single().Name);
            var v = c.Variants.For(HdlLanguages.Vhdl)!;
            Assert.Same(HdlLanguages.Vhdl, v.Language);
            Assert.Equal(Path.Combine(dir, "variants", "vhdl", "reference", "tb.vhdl"), v.SourcePaths[1]);

            // A language that is not enabled yet is ignored (it may ship before its front-end) …
            File.WriteAllText(Path.Combine(dir, "variants", "vhdl", "variant.json"), """{ "language": "cobol" }""");
            Assert.True(CaseLoader.Load(dir).Variants.IsEmpty, "expected (CaseLoader.Load(dir).Variants.IsEmpty) to hold in CaseModelTests");
            // … but another schema version is never half-read.
            File.WriteAllText(Path.Combine(dir, "case.json"), """{ "id": "001-and" }""");
            Assert.Throws<InvalidDataException>(() => CaseLoader.Load(dir));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Verdict_PassesOnlyWithEveryVariantPassing()
    {
        var golden = VcdReader.Parse(Golden);
        var pass = Outcomes(("vhdl", new(true, golden)));
        Assert.Equal(CaseOutcome.Pass, VariantVerdict.Aggregate(HdlLanguages.Supported, pass, ["y"]).Outcome);

        var fail = Outcomes(("vhdl", new(false, golden)));
        Assert.Equal(CaseOutcome.Fail, VariantVerdict.Aggregate(HdlLanguages.Supported, fail, ["y"]).Outcome);
    }

    [Fact]
    public void Verdict_MissingVariantFailsTheCase()
    {
        var pass = Outcomes(("vhdl", new(true, VcdReader.Parse(Golden))));
        var v = VariantVerdict.Aggregate(HdlRegistry.Default.With(Fake).Languages, pass, ["y"]);
        Assert.Equal(CaseOutcome.MissingVariant, v.Outcome);
        Assert.Equal([Fake], v.Missing);
    }

    [Fact]
    public void Verdict_DisagreeingGoldensFailTheCase()
    {
        var other = VcdReader.Parse(Golden.Replace("#5000000 1!", "#5000000 0!"));
        var registry = HdlRegistry.Default.With(Fake);
        var both = Outcomes(registry, ("vhdl", new(true, VcdReader.Parse(Golden))), ("fakehdl", new(true, other)));
        var v = VariantVerdict.Aggregate(registry.Languages, both, ["y"]);
        Assert.Equal(CaseOutcome.Fail, v.Outcome);
        Assert.False(v.GoldensAgree, "expected (v.GoldensAgree) to be false in CaseModelTests");
    }

    [Fact]
    public void KnownGaps_RatchetCatchesNewFailuresAndFixedGaps()
    {
        var listed = new List<KnownGap> { new() { Case = "009", Variant = "vhdl", Category = "semantics", Reason = "G84" } };
        var ok = KnownGaps.Apply(listed, [("009", "vhdl", false), ("010", "vhdl", true)]);
        Assert.Empty(ok.Violations);
        Assert.Equal("G84", ok.ReasonsByCase["009"]);
        Assert.Equal(["010/vhdl: fails and is not in known-gaps.json"], KnownGaps.Apply(listed, [("009", "vhdl", false), ("010", "vhdl", false)]).Violations);
        Assert.Equal(["009/vhdl: passes but is still in known-gaps.json (remove it)"], KnownGaps.Apply(listed, [("009", "vhdl", true)]).Violations);
    }

    [Fact]
    public void KnownGaps_LoadFromTheFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"known-gaps-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """[ { "case": "057-barrel", "variant": "vhdl", "category": "semantics", "reason": "G85", "since": "2026-11-21" } ]""");
            var back = KnownGaps.Load(path).Single();
            Assert.Equal(("057-barrel", "vhdl", "semantics", "G85"), (back.Case, back.Variant, back.Category, back.Reason));
            Assert.Empty(KnownGaps.Load(path + ".missing"));
        }
        finally { File.Delete(path); }
    }

    /// <summary>A case that ends with <c>severity failure "boom"</c> (or, with null, one that ends without error).</summary>
    private static CaseSpec Ending(string? failure) => new() { Id = "end", ExpectedFailure = failure };

    [Fact]
    public void Golden_OfARunWithoutError_IsItsDump_AndAFailedRunSaysWhy()
    {
        Assert.Equal((Golden, (string?)null), CaseSimulation.Golden(Ending(null), new ReferenceRun(true, Golden, "ok", 0)));
        var (vcd, problem) = CaseSimulation.Golden(Ending(null), new ReferenceRun(false, Golden, "x.vhdl:3:5:@2ns:(assertion failure): boom", 1));
        Assert.Null(vcd);
        Assert.True(problem is not null && problem.Contains("exit=1") && problem.Contains("boom"),
            $"a failed reference run must give its exit code and the end of its log; got: {problem}");
    }

    [Fact]
    public void Golden_OfAnExpectedFailure_IsTheDumpWrittenBeforeIt()
    {
        var spec = Ending("boom");
        Assert.Equal((Golden, (string?)null), CaseSimulation.Golden(spec, new ReferenceRun(false, Golden, "x.vhdl:3:5:@2ns:(assertion failure): boom", 1)));

        // Each way the reference can disagree with the case names what was expected and what happened.
        (ReferenceRun Run, string Says)[] wrong =
        [
            (new ReferenceRun(true, Golden, "ok", 0), "ended without error (exit 0)"),
            (new ReferenceRun(false, Golden, "x.vhdl:9:1: bad syntax", 1), "failed otherwise (exit=1): x.vhdl:9:1: bad syntax"),
            (new ReferenceRun(false, null, "boom", 1), "wrote no dump"),
        ];
        foreach (var (run, says) in wrong)
        {
            var (vcd, problem) = CaseSimulation.Golden(spec, run);
            Assert.True(vcd is null && problem is not null && problem.Contains("\"boom\"") && problem.Contains(says),
                $"reference exit={run.ExitCode}, log \"{run.Log}\": expected no golden and a problem saying \"{says}\"; got vcd={(vcd is null ? "null" : "set")}, problem={problem}");
        }
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, "boom at 2 ns", "Kmila failed: boom at 2 ns")]
    [InlineData("boom", "severity failure at 2 ns, line 3: boom", null)]
    [InlineData("boom", null, "expects the run to end with severity failure \"boom\", but Kmila ended without error")]
    [InlineData("boom", "index (4) out of bounds", "expects severity failure \"boom\", but Kmila reported: index (4) out of bounds")]
    public void UnexpectedError_IsNullOnlyWhenKmilaEndsAsTheCaseExpects(string? expected, string? error, string? says)
    {
        var problem = CaseSimulation.UnexpectedError(Ending(expected), error);
        Assert.True(says is null ? problem is null : problem?.Contains(says) == true,
            $"expectedFailure={expected ?? "null"}, Kmila error={error ?? "null"}: expected {(says is null ? "no problem" : $"a problem containing \"{says}\"")}; got {problem ?? "null"}");
    }
}
