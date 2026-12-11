-- C24b: a generic package (VHDL-2008) instantiated twice with different generics.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

package counter_gp is
  generic (WIDTH : natural; STEP : integer := 1);
  subtype word is unsigned(WIDTH - 1 downto 0);
  constant MAX : natural := 2 ** WIDTH - 1;
  function next_value(v : word) return word;
end package;

package body counter_gp is
  function next_value(v : word) return word is
  begin
    return v + STEP;
  end function;
end package body;

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
package c4 is new work.counter_gp generic map (WIDTH => 4);
package c8 is new work.counter_gp generic map (WIDTH => 8, STEP => 3);

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.c8.all;

entity gpk is
end entity;

architecture sim of gpk is
  signal m4, m8 : natural := 0;
  signal na, nb : natural := 0;
  signal va : unsigned(3 downto 0);
  signal vb : unsigned(7 downto 0);
begin
  m4 <= work.c4.MAX;
  m8 <= MAX;
  process
    variable a : work.c4.word := (others => '0');
    variable b : word := (others => '0');
  begin
    for i in 1 to 20 loop
      wait for 1 ns;
      a := work.c4.next_value(a);
      b := next_value(b);
      va <= a;
      vb <= b;
      na <= to_integer(a);
      nb <= to_integer(b);
    end loop;
    wait;
  end process;
end architecture;
