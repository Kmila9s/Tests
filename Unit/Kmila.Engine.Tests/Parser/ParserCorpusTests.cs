using Parser.Models;

namespace Kmila.Engine.Tests.Parser;

/// <summary>
/// The VHDL corpus formerly swept by <c>Parser/Program.cs</c> against the
/// unused V2 parser. It now runs through the production parser, so a file
/// here passing means the app accepts it unmodified.
/// </summary>
public class ParserCorpusTests
{
    /// <summary>
    /// Known gaps: valid VHDL the production parser still rejects. Tracked so
    /// the list can only shrink; the source files are never edited to pass.
    /// </summary>
    public static readonly Dictionary<string, string> KnownGaps = new()
    {
        // GAP-PAR-001 (test40.vhdl, underscores in x"3243_1DAC") closed in v3.0.4.
    };

    /// <summary>
    /// Corpus files GHDL 6 rejects at analysis: Kmila must reject them too, with the cause GHDL
    /// names. v3.2.4 E (errors at analysis, as GHDL): test14.vhdl names a record field
    /// <c>buffer</c>, a reserved word — GHDL: «test14.vhdl:38:9: an identifier is expected
    /// instead of 'buffer'» and «test14.vhdl:264:19: identifier or "all" is expected after '.'».
    /// Before v3.2.4 its procedure body was compiled only when called while simulating.
    /// </summary>
    public static readonly Dictionary<string, string> GhdlRejects = new()
    {
        ["test14.vhdl"] = "no field \"buffer\"",
    };

    public static TheoryData<string> CorpusFiles()
    {
        var data = new TheoryData<string>();
        foreach (var f in Directory.GetFiles(EngineFixture.FixturePath("ParserCorpus"), "test*.vhdl")
                                   .Where(f => !Path.GetFileName(f).StartsWith("test_negative_"))
                                   .Order())
            data.Add(Path.GetFileName(f));
        return data;
    }

    [Theory]
    [MemberData(nameof(CorpusFiles))]
    public void Corpus_file_parses_with_production_parser(string file)
    {
        var path = EngineFixture.FixturePath("ParserCorpus", file);
        if (KnownGaps.TryGetValue(file, out var gap))
        {
            // Ratchet: a known gap must still fail. When it starts passing,
            // remove it from KnownGaps.
            Assert.ThrowsAny<Exception>(() => EngineFixture.Parse(path));
            return;
        }

        if (GhdlRejects.TryGetValue(file, out var cause))
        {
            var error = Assert.ThrowsAny<Exception>(() => EngineFixture.Parse(path));
            Assert.True(error.Message.Contains(cause, StringComparison.Ordinal),
                $"{file}: GHDL rejects it; Kmila must say \"{cause}\", said \"{error.Message}\"");
            return;
        }

        var parser = EngineFixture.Parse(path);
        Assert.NotEmpty(parser.Entities);
    }

    [Theory]
    [InlineData("test_negative_garbage_in_body.vhdl", "Unexpected token '$'")]
    public void Invalid_vhdl_is_rejected_with_a_specific_message(string file, string mustContain)
    {
        var path = EngineFixture.FixturePath("ParserCorpus", file);
        var ex = Assert.ThrowsAny<Exception>(() => EngineFixture.Parse(path));
        Assert.Contains(mustContain, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Rule 26 (v3.2.5 I): a form GHDL rejects but whose intent is clear runs, and the strict
    /// validator reports GHDL's cause at GHDL's line. (Until v3.2.5 I these files were rejected.)
    /// </summary>
    [Theory]
    [InlineData("test_negative_missing_port_semi.vhdl", 15, "';' or ')' expected after interface")]
    [InlineData("test_negative_unknown_type.vhdl", 15, "no declaration for \"stdlogic\"")]
    public void Ghdl_rejected_vhdl_runs_and_the_validator_names_the_cause(string file, int line, string cause) =>
        EngineFixture.AssertGhdlRejected(EngineFixture.Analyze(EngineFixture.FixturePath("ParserCorpus", file)), file, line, cause);
}
