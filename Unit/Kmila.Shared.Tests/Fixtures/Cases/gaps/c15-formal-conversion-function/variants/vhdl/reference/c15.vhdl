-- C15: a conversion function on the formal of a port map (out port).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

package p15 is
  subtype slv4 is std_logic_vector(3 downto 0);
  function to_slv4(n : integer) return slv4;
  function to_int(v : std_logic_vector) return integer;
end package;
package body p15 is
  function to_slv4(n : integer) return slv4 is
  begin
    return std_logic_vector(to_unsigned(n mod 16, 4));
  end function;
  function to_int(v : std_logic_vector) return integer is
  begin
    return to_integer(unsigned(v));
  end function;
end package body;

library ieee;
use ieee.std_logic_1164.all;
entity child is
  port (a : in natural; y : out natural := 0);
end entity;
architecture rtl of child is
begin
  y <= a + 1;
end architecture;

library ieee;
use ieee.std_logic_1164.all;
use work.p15.all;
entity c15 is
end entity;
architecture sim of c15 is
  signal n   : natural := 5;
  signal dst : std_logic_vector(3 downto 0);
begin
  u1 : entity work.child port map (a => n, to_slv4(y) => dst);
  process
  begin
    wait for 1 ns;
    n <= 9;
    wait;
  end process;
end architecture;
