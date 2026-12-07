using Parser.Repositories;
using Parser.Models;
using Parser.Services;
using Xunit;
using System.Collections.Generic;
using System.Linq;

namespace Parser.Tests;

/// <summary>
/// Unit tests for the <see cref="Tokenizer"/> class, verifying correct tokenization
/// of various VHDL input patterns including declarations, assignments, comments, and edge cases.
/// </summary>
public class TokenizerTests
{
    /// <summary>
    /// Verifies that the tokenizer produces the correct number of tokens, first token, and last token
    /// for a variety of VHDL input lines.
    /// </summary>
    /// <param name="vhdlLine">The VHDL source line to tokenize.</param>
    /// <param name="expectedTokenCount">Expected number of tokens produced.</param>
    /// <param name="expectedFirstToken">Expected value of the first token, or null if empty.</param>
    /// <param name="expectedLastToken">Expected value of the last token, or null if empty.</param>
    [Theory]
    [InlineData("entity MyCounter is", 3, "entity", "is")] // Simple entity declaration
    [InlineData("signal clk : std_logic; -- This is a clock signal", 5, "signal", ";")] // Declaration with a comment
    [InlineData("a <= b;", 4, "a", ";")] // Simple assignment
    [InlineData("data : out std_logic_vector(7 downto 0);", 10, "data", ";")] // Port declaration with vector
    [InlineData("-- This is a full line comment", 0, null, null)] // A line that is only a comment
    [InlineData("", 0, null, null)] // An empty line
    [InlineData("    ", 0, null, null)] // A line with only whitespace
    public void TokenizeLine_VariousInputs_ShouldProduceCorrectTokens(string vhdlLine, int expectedTokenCount, string? expectedFirstToken, string? expectedLastToken)
    {
        // Arrange
        var tokenizer = new Tokenizer(new ParserContext());

        // Act
        tokenizer.ReadString(vhdlLine);
        tokenizer.Evaluate();
        List<Token> tokens = tokenizer.GetDictionaryType();

        // Assert
        Assert.Equal(expectedTokenCount, tokens.Count);

        if (expectedTokenCount > 0)
        {
            Assert.Equal(expectedFirstToken, tokens.First().Value);
            Assert.Equal(expectedLastToken, tokens.Last().Value);
        }
    }

    /// <summary>
    /// GAP-PAR-001: IEEE 1076 allows underscores between the digits of a
    /// bit-string literal with a base specifier. The tokenizer drops them so
    /// every consumer of the literal sees plain digits; string literals and
    /// identifiers keep their underscores.
    /// </summary>
    [Theory]
    [InlineData("c <= x\"3243_1DAC\";", "x\"32431DAC\"")]
    [InlineData("c <= X\"FF_00\";", "X\"FF00\"")]
    [InlineData("c <= b\"1010_0101\";", "b\"10100101\"")]
    [InlineData("c <= O\"7_7\";", "O\"77\"")]
    [InlineData("c <= x\"FF\";", "x\"FF\"")]
    public void BitStringLiteral_separators_are_dropped(string line, string expectedLiteral)
    {
        var tokens = new Tokenizer(new ParserContext()).TokenizeLineReturn(line);
        Assert.Contains(expectedLiteral, tokens);
    }

    [Theory]
    [InlineData("report \"max_value\";", "max_value")]
    [InlineData("signal data_bus : std_logic;", "data_bus")]
    public void Underscores_outside_bit_string_literals_are_kept(string line, string fragment)
    {
        var joined = string.Join(" ", new Tokenizer(new ParserContext()).TokenizeLineReturn(line));
        Assert.Contains(fragment, joined);
    }

    private static List<Token> Tokens(string line)
    {
        var tokenizer = new Tokenizer(new ParserContext());
        tokenizer.ReadString(line);
        tokenizer.Evaluate();
        return tokenizer.GetDictionaryType();
    }

    /// <summary>
    /// G56 (v3.1.4): a string, bit-string or character literal is one token —
    /// never split on its blanks or punctuation — and stays a literal.
    /// </summary>
    [Theory]
    [InlineData("report \"a: b\";", "\"a: b\"")]
    [InlineData("report \"x;y, z\" severity note;", "\"x;y, z\"")]
    [InlineData("report \"say \"\"hi\"\"\";", "\"say \"\"hi\"\"\"")]
    [InlineData("report \"  two  spaces\";", "\"  two  spaces\"")]
    [InlineData("write(l, string'(\"t = 1, ok\"));", "\"t = 1, ok\"")]
    [InlineData("c := ' ';", "' '")]
    [InlineData("c := ';';", "';'")]
    [InlineData("y <= x\"F_F\";", "x\"FF\"")]
    [InlineData("case? s is when \"10--\" =>", "\"10--\"")]
    public void A_literal_is_one_token(string line, string literal)
    {
        var token = Assert.Single(Tokens(line), t => t.Value == literal);
        Assert.Equal(Constants.TYPE.LITERALS, token.Type);
    }

    /// <summary>A tick after a name is an attribute or a qualification, not a character literal.</summary>
    [Theory]
    [InlineData("if clk'event and clk = '1' then", "clk'event")]
    [InlineData("y <= std_logic_vector'(\"10\");", "std_logic_vector'")]
    public void A_tick_after_a_name_is_not_a_character_literal(string line, string head)
    {
        Assert.Contains(Tokens(line), t => t.Value == head);
    }

    /// <summary>The <c>.field</c> suffix after a name with selectors is its own token type.</summary>
    [Fact]
    public void A_field_selector_after_an_index_is_a_FIELD_SELECTOR()
    {
        var tokens = Tokens("m(i).lo <= '1';");
        Assert.Equal(Constants.TYPE.FIELD_SELECTOR, Assert.Single(tokens, t => t.Value == ".lo").Type);
        Assert.Equal(Constants.TYPE.QUALIFIED_IDENTIFIERS, Tokens("p.lo <= '1';")[0].Type);
    }

    /// <summary>A time unit name is a unit only after an abstract literal; elsewhere it is an identifier (label <c>us:</c>).</summary>
    [Theory]
    [InlineData("us: entity work.s port map (n => n);", "us", Constants.TYPE.IDENTIFIERS)]
    [InlineData("wait for 10 ns;", "ns", Constants.TYPE.TIME_VARIABLES)]
    [InlineData("y <= a after 1.5 us;", "us", Constants.TYPE.TIME_VARIABLES)]
    public void A_time_unit_is_a_unit_only_after_a_number(string line, string word, Constants.TYPE type)
    {
        Assert.Equal(type, Assert.Single(Tokens(line), t => t.Value == word).Type);
    }
}
