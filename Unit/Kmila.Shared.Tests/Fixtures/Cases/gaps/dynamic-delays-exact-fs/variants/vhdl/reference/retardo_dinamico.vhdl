-- Run-time delays that are not a multiple of the CLI's default 10 ns tick (wait for d, after d).
library ieee;
use ieee.std_logic_1164.all;

entity retardo_dinamico is
end entity;

architecture sim of retardo_dinamico is
  signal s, t : std_logic := '0';
begin
  process
    variable d : time := 2500 ps;
  begin
    for i in 1 to 4 loop
      s <= not s;
      t <= not t after d;
      wait for d;
      d := d + 1500 ps;
    end loop;
    wait;
  end process;
end architecture;
