library ieee;
use ieee.std_logic_1164.all;
use std.env.all;

entity env_stop_proc is
end entity;

architecture sim of env_stop_proc is
  signal n : integer := 0;

  procedure count_then_stop(signal c : out integer) is
  begin
    for i in 1 to 3 loop
      c <= i;
      wait for 2 ns;
    end loop;
    stop;
  end procedure;
begin
  process
  begin
    count_then_stop(n);
    n <= 99;
    wait;
  end process;
end architecture;
