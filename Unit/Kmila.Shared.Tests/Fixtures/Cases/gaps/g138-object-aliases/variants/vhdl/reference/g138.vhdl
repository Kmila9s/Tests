-- G138 (v3.2.5): aliases of objects read and write their target.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity g138 is
end entity;

architecture sim of g138 is
  type pair_t is record
    lo : std_logic_vector(3 downto 0);
    hi : std_logic_vector(3 downto 0);
  end record;
  signal a    : std_logic_vector(7 downto 0) := x"3C";
  signal r    : pair_t := (lo => "0001", hi => "1000");
  alias nib   : std_logic_vector(3 downto 0) is a(7 downto 4);   -- renumbered: nib(0) is a(4)
  alias low   is a(3 downto 0);                                   -- same indices: low(1) is a(1)
  alias rlo   is r.lo;
  alias asc   : std_logic_vector(0 to 3) is a(7 downto 4);       -- reversed direction: asc(0) is a(7)
  signal t, u : std_logic_vector(3 downto 0);
  signal b0, b1, b2 : std_logic;
  signal cnt  : integer := 0;
begin
  t  <= nib;
  u  <= low(2 downto 1) & rlo(1 downto 0);
  b0 <= nib(0);
  b1 <= low(1);
  b2 <= asc(0);
  process (nib)
  begin
    cnt <= cnt + 1;
  end process;
  process
    variable v : std_logic_vector(7 downto 0) := x"00";
    alias vh : std_logic_vector(3 downto 0) is v(7 downto 4);
  begin
    wait for 1 ns;
    nib(1) <= '0';
    low <= "1111";
    rlo <= "1010";
    wait for 1 ns;
    vh := "0110";
    a <= v;
    wait;
  end process;
end architecture;
