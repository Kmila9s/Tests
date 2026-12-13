using Interpreter.Services;
using Kmila.Shared.Services;
using Parser.Models;

namespace Kmila.Shared.Tests.Engine;

/// <summary>
/// v3.2.5 I4d–I4j (rule 26): a form GHDL rejects but whose intent is clear runs exactly like the
/// corrected design (the same VCD) and leaves a conformance diagnostic at GHDL's line that names
/// GHDL's cause — a warning when simulating, an error for the strict validator (<c>kmila check</c>).
/// The GHDL messages come from the repros in
/// <c>Documentacion/handoffs/repros_gaps_2026-11-16/v325/regla26/</c> (GHDL 6.0.0).
/// </summary>
public class PermissiveSyntaxTests
{
    private const string Header = "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n";

    /// <summary>Name → (form GHDL rejects, corrected form, 1-based line of GHDL's error, GHDL's text).</summary>
    public static readonly Dictionary<string, (string Rejected, string Corrected, int Line, string Cause)> Cases = new()
    {
        // GHDL: b11.vhdl:6:9: ';' expected at end of signal assignment
        ["missing ';' between two signal assignments"] = (
            Header + "  signal d, q, r, s : std_logic := '0';\nbegin\n  q <= d\n  r <= s;\n  process begin s <= '1'; wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q, r, s : std_logic := '0';\nbegin\n  q <= d;\n  r <= s;\n  process begin s <= '1'; wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "';' expected at end of signal assignment"),
        // GHDL: b10.vhdl:7:11: missing ";" at end of statement
        ["missing ';' before 'end process'"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            7, "missing \";\" at end of statement"),
        // GHDL reports this one on the next line (it reads `3 w` as a physical literal); Kmila at the value.
        ["missing ';' between two variable assignments"] = (
            Header + "  signal q : integer := 0;\nbegin\n  process\n    variable v, w : integer := 0;\n  begin\n    v := 3\n    w := v + 1;\n    q <= w;\n    wait;\n  end process;\nend;\n",
            Header + "  signal q : integer := 0;\nbegin\n  process\n    variable v, w : integer := 0;\n  begin\n    v := 3;\n    w := v + 1;\n    q <= w;\n    wait;\n  end process;\nend;\n",
            9, "missing \";\" at end of statement"),
        // GHDL: b13.vhdl:6:51: ';' expected at end of signal assignment
        ["missing ';' after a selected assignment"] = (
            Header + "  signal s, y, z, c : std_logic := '0';\nbegin\n  with s select y <= '1' when '0', '0' when others\n  z <= c;\n  process begin c <= '1'; wait for 1 ns; s <= '1'; wait; end process;\nend;\n",
            Header + "  signal s, y, z, c : std_logic := '0';\nbegin\n  with s select y <= '1' when '0', '0' when others;\n  z <= c;\n  process begin c <= '1'; wait for 1 ns; s <= '1'; wait; end process;\nend;\n",
            6, "';' expected at end of signal assignment"),
        // GHDL: b23.vhdl:8:14: ';' expected at end of process
        ["missing ';' after 'end process'"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d;\n  end process\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            8, "';' expected at end of process"),
        // GHDL: b47.vhdl:4:15: ':' is expected instead of "std_logic"; 5:30: missing ";" at end of object declaration
        ["missing ':' in a signal declaration"] = (
            Header + "  signal p, q std_logic := '0';\nbegin\n  p <= '1' after 1 ns;\n  q <= p after 1 ns;\nend;\n",
            Header + "  signal p, q : std_logic := '0';\nbegin\n  p <= '1' after 1 ns;\n  q <= p after 1 ns;\nend;\n",
            4, "':' is expected instead of \"std_logic\""),
        ["missing ';' at the end of a signal declaration"] = (
            Header + "  signal r : std_logic := '1'\n  signal t : std_logic;\nbegin\n  t <= r;\nend;\n",
            Header + "  signal r : std_logic := '1';\n  signal t : std_logic;\nbegin\n  t <= r;\nend;\n",
            4, "missing \";\" at end of object declaration"),
        // GHDL: b49.vhdl:6:14: ')' is expected instead of "b1"
        ["missing ',' in a sensitivity list"] = (
            Header + "  signal a1, b1, y : std_logic := '0';\nbegin\n  process (a1 b1) begin\n    y <= a1 xor b1;\n  end process;\n  process begin a1 <= '1'; wait for 1 ns; b1 <= '1'; wait; end process;\nend;\n",
            Header + "  signal a1, b1, y : std_logic := '0';\nbegin\n  process (a1, b1) begin\n    y <= a1 xor b1;\n  end process;\n  process begin a1 <= '1'; wait for 1 ns; b1 <= '1'; wait; end process;\nend;\n",
            6, "')' is expected instead of \"b1\""),
        // GHDL: process_falta_parentesis.vhdl:6:14: ')' is expected instead of 'begin'
        ["missing ')' of a sensitivity list"] = (
            Header + "  signal a1, y : std_logic := '0';\nbegin\n  process (a1 begin\n    y <= not a1;\n  end process;\n  process begin a1 <= '1'; wait; end process;\nend;\n",
            Header + "  signal a1, y : std_logic := '0';\nbegin\n  process (a1) begin\n    y <= not a1;\n  end process;\n  process begin a1 <= '1'; wait; end process;\nend;\n",
            6, "')' is expected instead of 'begin'"),
        // GHDL: b20.vhdl:9:7: 'if' is expected instead of 'process'
        ["missing 'end if'"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    end if;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            9, "'if' is expected instead of 'process'"),
        // GHDL: b21.vhdl:9:12: end label for an unlabeled declaration or statement
        ["a closing label on an unlabeled statement"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    end if foo;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    end if;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            9, "end label for an unlabeled declaration or statement"),
        // GHDL: b22.vhdl:8:15: misspelling, "p1" expected
        ["a closing label that is not the statement's"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  p1: process (d) begin\n    q <= d;\n  end process p2;\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  p1: process (d) begin\n    q <= d;\n  end process p1;\n  process begin d <= '1'; wait; end process;\nend;\n",
            8, "misspelling, \"p1\" expected"),
        // GHDL: b23b.vhdl:10:5 (it reads `q` as a label); Kmila at the 'end if' it closes.
        ["missing ';' after 'end if'"] = (
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    end if\n    q <= d;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            Header + "  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    end if;\n    q <= d;\n  end process;\n  process begin d <= '1'; wait; end process;\nend;\n",
            9, "';' expected at end of if"),
        // GHDL: b16.vhdl:11:12: no declaration for "l2"
        ["'exit' with the label of no enclosing loop"] = (
            Header + "  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    l1: for i in 0 to 9 loop\n      c := c + 1;\n      exit l2 when i = 3;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            Header + "  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    l1: for i in 0 to 9 loop\n      c := c + 1;\n      exit when i = 3;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            11, "no declaration for \"l2\""),
        // GHDL: b2.vhdl:7:18: misspelling, "behavioral" expected
        ["an architecture closed with another name"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture behavioral of t is\n  signal d : std_logic := '0';\nbegin\n  d <= '1' after 1 ns;\nend architecture behavoral;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture behavioral of t is\n  signal d : std_logic := '0';\nbegin\n  d <= '1' after 1 ns;\nend architecture behavioral;\n",
            7, "misspelling, \"behavioral\" expected"),
        // GHDL: C7_duplicate_case_choice.vhd:17:13: duplicate choice with choice at line 16:13
        ["a case choice repeated in two branches"] = (
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"00\" => y <= '1';\n      when \"00\" => y <= '0';\n      when others => y <= 'X';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"00\" => y <= '1';\n      when others => y <= 'X';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            10, "duplicate choice with choice at line 9"),
        // GHDL: C6_nonexhaustive_case.vhd:16:13: missing choice(s)
        ["a std_logic_vector case without 'when others'"] = (
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"00\" => y <= '1';\n      when \"01\" => y <= '0';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait for 1 ns; s <= \"11\"; wait; end process;\nend;\n",
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"00\" => y <= '1';\n      when \"01\" => y <= '0';\n      when others => null;\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait for 1 ns; s <= \"11\"; wait; end process;\nend;\n",
            9, "missing choice(s)"),
        // GHDL: S4_missing_arrow_case.vhd:16:26: '=>' is expected instead of "y"
        ["a case choice without '=>'"] = (
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"01\" y <= '1';\n      when others => y <= '0';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"01\" => y <= '1';\n      when others => y <= '0';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            9, "'=>' is expected instead of \"y\""),
        // GHDL: b48_case_sin_is.vhdl:9:7: 'is' is expected instead of 'when'
        ["a case without 'is'"] = (
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s\n      when \"01\" => y <= '1';\n      when others => y <= '0';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            Header + "  signal s : std_logic_vector(1 downto 0) := \"00\";\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    case s is\n      when \"01\" => y <= '1';\n      when others => y <= '0';\n    end case;\n  end process;\n  process begin wait for 1 ns; s <= \"01\"; wait; end process;\nend;\n",
            9, "'is' is expected instead of 'when'"),
        // GHDL: b8.vhdl:6:5: '<=' is expected instead of '='
        ["'=' in place of '<=' and ':='"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  y = d;\n  process (d)\n    variable c : integer := 0;\n  begin\n    c = c + 1;\n    n = c;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  y <= d;\n  process (d)\n    variable c : integer := 0;\n  begin\n    c := c + 1;\n    n <= c;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            7, "'<=' is expected instead of '='"),
        // GHDL: (variable target)
        ["'=' on a variable is ':='"] = ("library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  y = d;\n  process (d)\n    variable c : integer := 0;\n  begin\n    c = c + 1;\n    n = c;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n", "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  y <= d;\n  process (d)\n    variable c : integer := 0;\n  begin\n    c := c + 1;\n    n <= c;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n", 11, "':=' is expected instead of '='"),
        // GHDL: b8e.vhdl:9:12
        ["'elseif' in place of 'elsif'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : integer := 0;\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    if s = 1 then y <= '1';\n    elseif s = 2 then y <= '0';\n    end if;\n  end process;\n  process begin s <= 1; wait for 1 ns; s <= 2; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : integer := 0;\n  signal y : std_logic := '0';\nbegin\n  process (s) begin\n    if s = 1 then y <= '1';\n    elsif s = 2 then y <= '0';\n    end if;\n  end process;\n  process begin s <= 1; wait for 1 ns; s <= 2; wait; end process;\nend;\n",
            9, "reads 'elseif' as 'elsif'"),
        // GHDL: b9.vhdl:6:5
        ["':=' to a signal in the concurrent region"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  y := d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  y <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "':=' not allowed in concurrent statement"),
        // GHDL: b3.vhdl:9:11
        ["'for i = 0 to 3'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    for i = 0 to 3 loop\n      c := c + i;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    for i in 0 to 3 loop\n      c := c + i;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            9, "'in' is expected instead of '='"),
        // GHDL: b12.vhdl:7:10
        ["'wait 2 ns' without 'for'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d : std_logic := '0';\nbegin\n  process begin\n    wait 2 ns;\n    d <= '1';\n    wait;\n  end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d : std_logic := '0';\nbegin\n  process begin\n    wait for 2 ns;\n    d <= '1';\n    wait;\n  end process;\nend;\n",
            7, "'on', 'until', 'for' or ';' expected"),
        // GHDL: b15.vhdl:8:21
        ["'return' in a process"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q, r : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d;\n    if d = '1' then return; end if;\n    r <= '1';\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q, r : std_logic := '0';\nbegin\n  process (d) begin\n    q <= d;\n    if d /= '1' then r <= '1'; end if;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            8, "return statement not allowed in a process"),
        // GHDL: b26.vhdl:7:9 cannot match function
        ["a formal associated twice"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  function f(x : integer; y : integer) return integer is begin return x - y; end;\n  signal n : integer := 0;\nbegin\n  n <= f(x => 5, x => 3, y => 1);\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  function f(x : integer; y : integer) return integer is begin return x - y; end;\n  signal n : integer := 0;\nbegin\n  n <= f(x => 3, y => 1);\nend;\n",
            7, "is associated twice"),
        // GHDL: b24.vhdl:7:11 condition must be a static expression
        ["a generate condition that reads a signal"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : integer := 3;\n  signal y : std_logic := '0';\nbegin\n  g: if s <= 4 generate\n    y <= '1';\n  end generate;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : integer := 3;\n  signal y : std_logic := '0';\nbegin\n  g: if 3 <= 4 generate\n    y <= '1';\n  end generate;\nend;\n",
            7, "must be a static expression"),
        // GHDL: b42.vhdl:5:10 identifier "a1" already used
        ["a signal declared twice"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a1 : std_logic := '0';\n  signal a1 : std_logic := '1';\n  signal y : std_logic;\nbegin\n  y <= a1;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a1 : std_logic := '1';\n  signal y : std_logic;\nbegin\n  y <= a1;\nend;\n",
            5, "identifier \"a1\" already used for a declaration"),
        // GHDL: b43.vhdl:3:16 no declaration for "stdlogic"
        ["a misspelled port type"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is\n  port (a : in STDLOGIC := '1'; y : out std_logic);\nend;\narchitecture a of t is\nbegin\n  y <= not a;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is\n  port (a : in std_logic := '1'; y : out std_logic);\nend;\narchitecture a of t is\nbegin\n  y <= not a;\nend;\n",
            3, "no declaration for \"stdlogic\""),
        // GHDL: b45.vhdl:1:5 no declaration for "ieee"
        ["'use ieee.…' without 'library ieee;'"] = (
            "use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d : std_logic := '0';\nbegin\n  d <= '1' after 1 ns;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d : std_logic := '0';\nbegin\n  d <= '1' after 1 ns;\nend;\n",
            1, "no declaration for \"ieee\""),
        // GHDL: b1.vhdl:6:29 literal beyond integer bounds
        ["a based literal larger than an integer"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  n <= 16#1FFFFFFFFFFFFFFFF# mod 7;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  n <= 3;\nend;\n",
            6, "literal beyond integer bounds"),
        // GHDL: b5.vhdl:8:7 'then' is expected here
        ["an 'if' without 'then'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1'\n      q <= '1';\n    else\n      q <= '0';\n    end if;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  process (d) begin\n    if d = '1' then\n      q <= '1';\n    else\n      q <= '0';\n    end if;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            8, "'then' is expected here"),
        // GHDL: b6.vhdl:10:9
        ["a 'while' without 'loop'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable i : integer := 0;\n  begin\n    while i < 4\n      i := i + 1;\n    end loop;\n    n <= i;\n    wait;\n  end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable i : integer := 0;\n  begin\n    while i < 4 loop\n      i := i + 1;\n    end loop;\n    n <= i;\n    wait;\n  end process;\nend;\n",
            10, "'loop' is expected here"),
        // GHDL: b4.vhdl:10:9
        ["a 'for' without 'loop'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    for i in 0 to 3\n      c := c + i;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 0;\n  begin\n    for i in 0 to 3 loop\n      c := c + i;\n    end loop;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            10, "'loop' is expected here"),
        // GHDL: b48a.vhdl:5:3 object class keyword such as 'variable' is expected
        ["an architecture without 'begin'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\n  q <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  q <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            5, "object class keyword such as 'variable' is expected"),
        // GHDL: b48p.vhdl:8:5
        ["a process without 'begin'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  process (d)\n    variable v : std_logic;\n    v := d;\n    q <= v;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  process (d)\n    variable v : std_logic;\n  begin\n    v := d;\n    q <= v;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            8, "object class keyword such as 'variable' is expected"),
        // GHDL: S10:12:1 'is' is expected instead of 'begin'
        ["an architecture without 'is'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t\n  signal d, q : std_logic := '0';\nbegin\n  q <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, q : std_logic := '0';\nbegin\n  q <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            4, "'is' is expected instead of 'signal'"),
        // GHDL: b7.vhdl:8:5 declaration not allowed within statements
        ["a variable declared after 'begin'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n  begin\n    variable c : integer := 5;\n    c := c + 1;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable c : integer := 5;\n  begin\n    c := c + 1;\n    n <= c;\n    wait;\n  end process;\nend;\n",
            8, "declaration not allowed within statements"),
        // GHDL: test14.vhdl:38:9: an identifier is expected instead of 'buffer' (also b46.vhdl)
        ["reserved words as the names of a field, a signal and a port-like signal"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  type pkt is record\n    buffer : std_logic;\n    label : std_logic;\n  end record;\n  signal p : pkt;\n  signal range, units : std_logic := '0';\nbegin\n  units <= '1' after 1 ns;\n  range <= units;\n  p.buffer <= range;\n  p.label <= not units;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  type pkt is record\n    buf : std_logic;\n    lbl : std_logic;\n  end record;\n  signal p : pkt;\n  signal rng, unt : std_logic := '0';\nbegin\n  unt <= '1' after 1 ns;\n  rng <= unt;\n  p.buf <= rng;\n  p.lbl <= not unt;\nend;\n",
            5, "an identifier is expected instead of 'buffer'"),
        // GHDL: b31.vhdl:7:17 no function declarations for operator "and"
        ["a std_logic in a boolean 'and'"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal en, b, y : std_logic := '0';\nbegin\n  process (en, b) begin\n    if en = '1' and b then y <= '1'; else y <= '0'; end if;\n  end process;\n  process begin wait for 1 ns; en <= '1'; wait for 1 ns; b <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal en, b, y : std_logic := '0';\nbegin\n  process (en, b) begin\n    if en = '1' and b = '1' then y <= '1'; else y <= '0'; end if;\n  end process;\n  process begin wait for 1 ns; en <= '1'; wait for 1 ns; b <= '1'; wait; end process;\nend;\n",
            7, "no function declarations for operator \"and\""),
        // GHDL: b33.vhdl:7:10 no function declarations for operator "+"
        ["a std_logic in integer arithmetic"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  n <= s + 1;\n  s <= '1' after 1 ns;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal s : std_logic := '0';\n  signal n : integer := 0;\nbegin\n  n <= 1 + 1 when s = '1' else 0 + 1;\n  s <= '1' after 1 ns;\nend;\n",
            7, "no function declarations for operator \"+\""),
        // GHDL: homografos.vhdl:6:10: identifier "h_active" already used for a declaration (54/59/84 del corpus)
        ["homographs that differ only in letter case"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  constant H_ACTIVE : integer := 3;\n  signal count : integer := 0;\n  signal h_active : std_logic := '0';\n  signal rx_data : std_logic := '0';\n  type st is (RX_IDLE, RX_DATA, RX_STOP);\n  signal state : st := RX_IDLE;\n  signal done : std_logic := '0';\nbegin\n  h_active <= '1' when count < H_ACTIVE else '0';\n  process begin\n    wait for 1 ns; count <= count + 1; rx_data <= '1'; state <= RX_DATA;\n    wait for 1 ns; count <= count + 1;\n    wait for 1 ns; count <= count + 1;\n    wait for 1 ns; count <= count + 1; state <= RX_STOP;\n    wait;\n  end process;\n  done <= '1' when state = RX_DATA and rx_data = '1' else '0';\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  constant H_ACTIVE : integer := 3;\n  signal count : integer := 0;\n  signal h_active_k : std_logic := '0';\n  signal rx_data : std_logic := '0';\n  type st is (RX_IDLE, RX_DATA_k, RX_STOP);\n  signal state : st := RX_IDLE;\n  signal done : std_logic := '0';\nbegin\n  h_active_k <= '1' when count < H_ACTIVE else '0';\n  process begin\n    wait for 1 ns; count <= count + 1; rx_data <= '1'; state <= RX_DATA_k;\n    wait for 1 ns; count <= count + 1;\n    wait for 1 ns; count <= count + 1;\n    wait for 1 ns; count <= count + 1; state <= RX_STOP;\n    wait;\n  end process;\n  done <= '1' when state = RX_DATA_k and rx_data = '1' else '0';\nend;\n",
            6, "identifier \"h_active\" already used for a declaration"),
        // GHDL: c13d.vhdl:29:38: missing ";" at end of configuration specification (repro v325/c/c13)
        ["text after the entity aspect of a binding indication"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity cnt is port (y : out std_logic); end;\narchitecture one of cnt is begin y <= \'1\'; end;\narchitecture zero of cnt is begin y <= \'0\'; end;\nlibrary ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  component cnt is port (y : out std_logic); end component;\n  signal p : std_logic;\n  for u1 : cnt use entity work.cnt(one) foo;\nbegin\n  u1 : cnt port map (y => p);\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity cnt is port (y : out std_logic); end;\narchitecture one of cnt is begin y <= \'1\'; end;\narchitecture zero of cnt is begin y <= \'0\'; end;\nlibrary ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  component cnt is port (y : out std_logic); end component;\n  signal p : std_logic;\n  for u1 : cnt use entity work.cnt(one);\nbegin\n  u1 : cnt port map (y => p);\nend;\n",
            10, "missing \";\" at end of the binding indication"),
        // GHDL: c13e.vhdl:29:20: 'entity', 'configuration' or 'open' expected (repro v325/c/c13)
        ["a binding indication without entity, configuration or open"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity cnt is port (y : out std_logic); end;\narchitecture one of cnt is begin y <= \'1\'; end;\narchitecture zero of cnt is begin y <= \'0\'; end;\nlibrary ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  component cnt is port (y : out std_logic); end component;\n  signal p : std_logic;\n  for u1 : cnt use component cnt;\nbegin\n  u1 : cnt port map (y => p);\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity cnt is port (y : out std_logic); end;\narchitecture one of cnt is begin y <= \'1\'; end;\narchitecture zero of cnt is begin y <= \'0\'; end;\nlibrary ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  component cnt is port (y : out std_logic); end component;\n  signal p : std_logic;\n  for u1 : cnt use entity work.cnt;\nbegin\n  u1 : cnt port map (y => p);\nend;\n",
            10, "'entity', 'configuration' or 'open' expected"),
    };

    public static TheoryData<string> CaseNames() => new(Cases.Keys);

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task A_form_GHDL_rejects_runs_like_the_corrected_design_and_the_validator_names_GHDLs_cause(string name)
    {
        var (rejected, corrected, line, cause) = Cases[name];
        var design = TestDesigns.Load(rejected, "t");
        Assert.True(design.Error is null, $"{name}: rule 26 — the design must load and run; it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("t.vhdl")));
        var notice = design.Unit.Diagnostics.FirstOrDefault(d => d.GhdlRejects && d.Line == line && d.Message.Contains(cause, StringComparison.Ordinal));
        Assert.True(notice is { Severity: DiagnosticSeverity.Warning } && notice.AsValidated().Severity == DiagnosticSeverity.Error,
            $"{name}: expected a conformance warning (an error for kmila check) saying \"{cause}\" at line {line}; the unit has:\n{shown}");

        string got = await Vcd(design.Ir!), want = await Vcd(TestDesigns.LoadTop(corrected, "t"));
        Assert.True(got == want, $"{name}: the design must run like the corrected one.\n--- corrected ---\n{want}\n--- as written ---\n{got}");
    }

    /// <summary>
    /// C19 (v3.2.5 I4f): a <c>bit_vector</c> selector has no metavalues, so a case with all of its
    /// values is complete — GHDL accepts it (37_WashingMachine) and Kmila no longer flags it.
    /// </summary>
    [Fact]
    public void A_bit_vector_case_with_every_value_is_complete()
    {
        const string vhdl = "entity t is end;\narchitecture a of t is\n  signal s : bit_vector(1 downto 0);\n  signal y : bit;\nbegin\n  process (s) begin\n    case s is\n      when \"00\" | \"11\" => y <= '0';\n      when \"01\" => y <= '1';\n      when \"10\" => y <= '1';\n    end case;\n  end process;\nend;\n";
        var design = TestDesigns.Load(vhdl, "t");
        Assert.True(design.Error is null, $"the design must load: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("t.vhdl")));
        Assert.True(!design.Unit.Diagnostics.Any(d => d.GhdlRejects), $"GHDL accepts this case (4 of 4 values); Kmila must not flag it:\n{shown}");
    }

    /// <summary>
    /// C17 (v3.2.5 I4i): names VHDL does not reserve but Kmila's tokenizer read as keywords
    /// (<c>rising_edge</c>, <c>time</c>) are names — GHDL accepts them (15_PWMGenerator) and Kmila
    /// now runs them, without a notice.
    /// </summary>
    [Fact]
    public async Task Unreserved_predefined_names_declared_as_variables_run_without_a_notice()
    {
        var design = TestDesigns.Load("library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable rising_edge : bit := '0';\n    variable time : integer := 3;\n  begin\n    rising_edge := '1';\n    time := time + 1;\n    n <= time;\n    wait;\n  end process;\nend;\n", "t");
        Assert.True(design.Error is null, $"GHDL accepts the design; Kmila must load it: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("t.vhdl")));
        Assert.True(!design.Unit.Diagnostics.Any(d => d.GhdlRejects), $"GHDL accepts these names; Kmila must not flag them:\n{shown}");
        string got = await Vcd(design.Ir!), want = await Vcd(TestDesigns.LoadTop("library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\nbegin\n  process\n    variable re : bit := '0';\n    variable tm : integer := 3;\n  begin\n    re := '1';\n    tm := tm + 1;\n    n <= tm;\n    wait;\n  end process;\nend;\n", "t"));
        Assert.True(got == want, $"the design must run like the renamed one.\n--- renamed ---\n{want}\n--- as written ---\n{got}");
    }

    // b32: GHDL analyses `y <= a4 and b2` (4 and 2 bits) and stops the simulation there with an
    // assertion of STD_LOGIC_1164 («arguments of overloaded 'and' operator are not of the same length»).
    private const string AndOfDifferentWidths = "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a4 : std_logic_vector(3 downto 0) := \"1111\";\n  signal b2 : std_logic_vector(1 downto 0) := \"01\";\n  signal y : std_logic_vector(3 downto 0);\nbegin\n  y <= a4 and b2;\nend;\n";

    /// <summary>
    /// I4j: a logical operation between vectors of different widths runs extending the shorter one
    /// with '0' (y = 0001) and the run says so at its line; the strict run (bench, oracles) stops
    /// as GHDL does.
    /// </summary>
    [Fact]
    public async Task A_logical_operation_between_vectors_of_different_widths_runs_padded_and_the_strict_run_stops()
    {
        var run = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["t.vhdl"] = AndOfDifferentWidths }, "t", 5);
        Assert.True(run.EngineError is null, $"rule 26: the permissive run must go on; it failed: {run.EngineError}");
        string log = string.Join("\n", run.Log);
        Assert.True(log.Contains("not of the same length", StringComparison.Ordinal) && log.Contains(":8:", StringComparison.Ordinal),
            $"the run must say at line 8 that it extended the shorter operand; the log is:\n{log}");
        string vcd = run.History.ExportToVcd("t");
        Assert.True(vcd.Contains("b0001", StringComparison.Ordinal), $"y = 1111 and 0001 = 0001; the VCD is:\n{vcd}");

        var strict = await EngineHarness.RunFilesAsync(new Dictionary<string, string> { ["t.vhdl"] = AndOfDifferentWidths }, "t", 5, strict: true);
        Assert.True(strict.EngineError?.Contains("not of the same length", StringComparison.Ordinal) == true,
            $"the strict run must stop as GHDL does; its error: {strict.EngineError ?? "(none)"}");
    }


    /// <summary>
    /// v3.2.5 I5 (rule 26): text with no possible meaning — the statement does nothing (or the
    /// name reads 'U'), the rest of the design runs like the design without it, and an error at
    /// its line says why (repros in <c>…/v325/regla26/i5/</c>).
    /// </summary>
    public static readonly Dictionary<string, (string Broken, string Without, int Line, string Cause)> BrokenCases = new()
    {
        ["a statement that is not VHDL (garbage after the value)"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    n <= n + 1 by one;\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal n : integer := 0;\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    null;\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            8, "is not an expression"),
        ["a name declared nowhere, read"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y, z : std_logic := '0';\nbegin\n  y <= enable_x;\n  z <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y, z : std_logic := '0';\nbegin\n  y <= 'U';\n  z <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "no declaration for \"enable_x\""),
        ["a target declared nowhere"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, z : std_logic := '0';\nbegin\n  counter_next <= d;\n  z <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, z : std_logic := '0';\nbegin\n  z <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "no declaration for \"counter_next\""),
        ["a stray symbol before a statement"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  @ y <= d;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "Unexpected token '@'"),
        ["a call of a procedure declared nowhere"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    foo(d);\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            7, "no declaration for \"foo\""),
        ["a name declared nowhere in a sensitivity list"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d, rstn) begin\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            6, "no declaration for \"rstn\""),
        ["'exit' outside a loop"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    exit;\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal d, y : std_logic := '0';\nbegin\n  process (d) begin\n    y <= d;\n  end process;\n  process begin wait for 1 ns; d <= '1'; wait; end process;\nend;\n",
            7, "must be inside a loop"),
        // M5 from the UI (v3.2.7): an incomplete expression is an error at its line, as GHDL's (repros in handoffs/repros_ui/).
        ["an operator with no operand to its right"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a, b, c, s : std_logic := '0';\nbegin\n  s <= a xor b;\n  c <= a and ;\n  process begin wait for 1 ns; a <= '1'; b <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a, b, c, s : std_logic := '0';\nbegin\n  s <= a xor b;\n  process begin wait for 1 ns; a <= '1'; b <= '1'; wait; end process;\nend;\n",
            7, "primary expression expected after 'and'"),
        ["a parenthesis never closed"] = (
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a, b, c, s : std_logic := '0';\nbegin\n  s <= a xor b;\n  c <= (a and b;\n  process begin wait for 1 ns; a <= '1'; b <= '1'; wait; end process;\nend;\n",
            "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal a, b, c, s : std_logic := '0';\nbegin\n  s <= a xor b;\n  process begin wait for 1 ns; a <= '1'; b <= '1'; wait; end process;\nend;\n",
            7, "missing ')'"),
    };

    public static TheoryData<string> BrokenCaseNames() => new(BrokenCases.Keys);

    [Theory]
    [MemberData(nameof(BrokenCaseNames))]
    public async Task Text_with_no_meaning_does_nothing_the_rest_runs_and_an_error_says_where(string name)
    {
        var (broken, without, line, cause) = BrokenCases[name];
        var design = TestDesigns.Load(broken, "t");
        Assert.True(design.Error is null, $"{name}: rule 26 — the rest of the design must load and run; it failed: {design.Error}");
        var shown = string.Join("\n", design.Unit!.Diagnostics.Select(d => d.Format("t.vhdl")));
        Assert.True(design.Unit.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error && d.Line == line && d.Message.Contains(cause, StringComparison.Ordinal)),
            $"{name}: expected an error saying \"{cause}\" at line {line}; the unit has:\n{shown}");
        string got = await Vcd(design.Ir!), want = await Vcd(TestDesigns.LoadTop(without, "t"));
        Assert.True(got == want, $"{name}: the design must run like the one without that text.\n--- without ---\n{want}\n--- as written ---\n{got}");
    }

    /// <summary>
    /// C7 (v3.2.5 I7): <c>(1 => p, 0 => q) &lt;= v;</c> runs as LRM 9.3.3.3 says — the aggregate's index
    /// range ascends (the index subtype of std_logic_vector is natural), so its leftmost element is
    /// the smallest choice: q takes v's leftmost bit and p the next. GHDL 6.0.0 cannot elaborate a
    /// named aggregate target (internal error), so the reference is the positional form.
    /// </summary>
    [Fact]
    public async Task A_named_aggregate_target_runs_like_its_positional_form()
    {
        const string head = "library ieee; use ieee.std_logic_1164.all;\nentity t is end;\narchitecture a of t is\n  signal v : std_logic_vector(1 downto 0) := \"10\";\n  signal p, q : std_logic := '0';\nbegin\n";
        var named = TestDesigns.Load(head + "  (1 => p, 0 => q) <= v;\n  v <= \"01\" after 1 ns;\nend;\n", "t");
        Assert.True(named.Error is null, $"a named aggregate target is legal VHDL; it failed: {named.Error}");
        string got = await Vcd(named.Ir!), want = await Vcd(TestDesigns.LoadTop(head + "  (q, p) <= v;\n  v <= \"01\" after 1 ns;\nend;\n", "t"));
        Assert.True(got == want, $"(1 => p, 0 => q) <= v must run like (q, p) <= v.\n--- positional ---\n{want}\n--- named ---\n{got}");
    }

    /// <summary>The VCD body of a 5 ns run (the header with its date left out).</summary>
    private static async Task<string> Vcd(Interpreter.Ir.IrDesign design)
    {
        var config = StimulusBuilder.BuildConfig(design, [], totalNs: 5, systemClockMhz: 50);
        using var runner = new SimulationRunner();
        await runner.RunAsync(config);
        Assert.True(runner.Error is null, $"the run failed: {runner.Error}");
        string vcd = runner.Engine!.History.ExportToVcd("t");
        return vcd[vcd.IndexOf("$enddefinitions", StringComparison.Ordinal)..];
    }
}
