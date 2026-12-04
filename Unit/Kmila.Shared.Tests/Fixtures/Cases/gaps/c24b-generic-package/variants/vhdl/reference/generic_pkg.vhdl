-- C24b: a generic package (VHDL-2008) with its body, instantiated with a generic map that
-- leaves one generic at its default; the instance is made visible by a use clause.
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
package c8 is new work.counter_gp generic map (WIDTH => 8, STEP => 3);

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.c8.all;

entity generic_pkg is
end entity;

architecture sim of generic_pkg is
  signal m4, m8 : natural := 0;
  signal na, nb : natural := 0;
  signal va : unsigned(3 downto 0);
  signal vb : unsigned(7 downto 0);
begin
  m8 <= MAX;
  process
    variable b : word := (others => '0');
  begin
    for i in 1 to 20 loop
      wait for 1 ns;
      b := next_value(b);
      vb <= b;
      nb <= to_integer(b);
    end loop;
    wait;
  end process;
end architecture;
