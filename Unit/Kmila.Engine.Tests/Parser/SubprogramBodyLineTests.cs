using Parser.Models;

namespace Kmila.Engine.Tests.Parser;

/// <summary>
/// v3.2.5 F (G124, G128, G119): the one predicate the line-based structural scanners use to count
/// subprogram nesting. A head that a later line closes opens a level; a declaration without body,
/// a body on one line and a name that merely contains "function" do not.
/// </summary>
public class SubprogramBodyLineTests
{
    [Theory]
    [InlineData("function f(x : integer) return integer is", true)]
    [InlineData("  procedure p(signal s : out bit) is", true)]
    [InlineData("impure function nowish return integer is", true)]
    [InlineData("pure function f return integer is", true)]
    [InlineData("procedure p(x : in bit);", false)]                                   // declaration without body
    [InlineData("procedure pulse(signal s : out std_logic) is begin s <= '1'; end procedure;", false)] // G124: one line
    [InlineData("architecture rtl of s9_inline_function is", false)]                 // G128
    [InlineData("signal my_function_in : std_logic_vector(3 downto 0);", false)]     // G128
    [InlineData("function_out <= first_one(my_function_in);", false)]               // G128
    [InlineData("entity function_unit is", false)]                                  // G128
    public void A_line_opens_a_subprogram_body_only_when_a_later_line_closes_it(string line, bool opens)
    {
        bool got = VhdlText.OpensSubprogramBody(line);
        Assert.True(got == opens, $"'{line}': expected {(opens ? "to open" : "not to open")} a subprogram body, got {got}");
    }
}
