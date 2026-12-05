-- v3.2.5 A: subprograms with unconstrained formals called with two shapes while simulating.
-- Their bodies read the formals' attributes ('length, 'range, 'high), so today each new
-- shape compiles a body during the run (pending until v3.2.5 E compiles one body per subprogram).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity unconstrained is
  port (clk : in std_logic; ones4 : out integer; ones8 : out integer; rev8 : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of unconstrained is
  function count_ones(v : std_logic_vector) return integer is
    variable n : integer := 0;
  begin
    for i in v'range loop
      if v(i) = '1' then
        n := n + 1;
      end if;
    end loop;
    return n;
  end function;

  procedure reverse(signal src : in std_logic_vector; signal dst : out std_logic_vector) is
  begin
    for i in 0 to src'length - 1 loop
      dst(dst'high - i) <= src(src'low + i);
    end loop;
  end procedure;

  signal a4 : std_logic_vector(3 downto 0) := "1011";
  signal a8 : std_logic_vector(7 downto 0) := "11000101";
begin
  process (clk)
  begin
    if rising_edge(clk) then
      ones4 <= count_ones(a4);
      ones8 <= count_ones(a8);
      a4 <= a4(2 downto 0) & a4(3);
      a8 <= a8(6 downto 0) & a8(7);
    end if;
  end process;
  reverse(a8, rev8);
end architecture;
