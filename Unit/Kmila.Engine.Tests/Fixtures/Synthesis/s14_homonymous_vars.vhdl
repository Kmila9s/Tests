-- S14: two processes with a variable of the same name do not share a net.
library ieee;
use ieee.std_logic_1164.all;

entity s14_homonymous_vars is
  port (a, b : in std_logic; y, z : out std_logic);
end entity;

architecture rtl of s14_homonymous_vars is
begin
  p1 : process (a, b)
    variable t : std_logic;
  begin
    t := a and b;
    y <= t;
  end process;

  p2 : process (a, b)
    variable t : std_logic;
  begin
    t := a or b;
    z <= t;
  end process;
end architecture;
