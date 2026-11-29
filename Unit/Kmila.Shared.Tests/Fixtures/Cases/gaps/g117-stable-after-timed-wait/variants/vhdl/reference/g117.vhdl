-- G117: s'stable(T) read by a process woken by a timed wait, before anything else happens at that time.
library ieee;
use ieee.std_logic_1164.all;

entity g117 is
end entity;

architecture sim of g117 is
  signal s      : std_logic := '0';
  signal r1, r2 : boolean   := false;
begin
  process
  begin
    s <= '1';
    wait for 5 ns;
    r1 <= s'stable(3 ns);
    wait for 1 ns;
    r2 <= s'stable(8 ns);
    wait;
  end process;
end architecture;
