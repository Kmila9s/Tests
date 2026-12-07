using Parser.Repositories;

namespace Kmila.Engine.Tests.Parser;

/// <summary>
/// v3.2.4 C: <see cref="TokenStream.FromLines"/> numbers each token by the line it sits on in
/// its file — blank lines count, and a piece of a file (a package body) starts at its own line —
/// so an error in text read apart from the main load cites the line the user wrote.
/// </summary>
public class TokenStreamFromLinesTests
{
    private static string Lines(TokenStream stream)
    {
        var parts = new List<string>();
        for (; stream.Current is { } token; stream.MoveNext()) parts.Add($"{token.Value}@{token.SourceLine}");
        return string.Join(" ", parts);
    }

    [Fact]
    public void Blank_lines_are_counted()
    {
        var actual = Lines(TokenStream.FromLines(new global::Parser.Services.ParserContext(), ["a := 1;", "", "   ", "b := 2;"]));
        const string expected = "a@1 :=@1 1@1 ;@1 b@4 :=@4 2@4 ;@4";
        Assert.True(actual == expected, $"FromLines with two blank lines between the statements: expected «{expected}», got «{actual}»");
    }

    [Fact]
    public void A_piece_of_a_file_starts_at_its_first_line()
    {
        var actual = Lines(TokenStream.FromLines(new global::Parser.Services.ParserContext(), ["", "  x <= y;"], firstLine: 10));
        const string expected = "x@11 <=@11 y@11 ;@11";
        Assert.True(actual == expected, $"FromLines(firstLine: 10) of a blank line and «x <= y;»: expected «{expected}», got «{actual}»");
    }
}
