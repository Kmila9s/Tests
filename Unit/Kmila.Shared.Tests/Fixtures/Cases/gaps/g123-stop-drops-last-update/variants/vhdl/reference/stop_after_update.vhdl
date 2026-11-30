library ieee;
use ieee.std_logic_1164.all;
use std.env.all;

entity stop_after_update is
end entity;

architecture sim of stop_after_update is
  signal n : integer := 0;
  signal m : integer := 0;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      m <= i * 10;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process
  begin
    wait until n = 3;
    stop;
  end process;
end architecture;
