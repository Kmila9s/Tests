-- A procedure waits on a signal formal bound to a part of a signal: only that part's events resume it.
library ieee;
use ieee.std_logic_1164.all;

entity wait_part is
end entity wait_part;

architecture sim of wait_part is
  signal v      : std_logic_vector(1 downto 0) := "00";
  signal hits0  : integer := 0;
  signal rises1 : integer := 0;

  procedure wait_event(signal c : in std_logic) is
  begin
    wait on c;
  end procedure wait_event;

  procedure wait_high(signal c : in std_logic) is
  begin
    wait until c = '1';
  end procedure wait_high;
begin
  stim : process
  begin
    wait for 5 ns; v(1) <= '1';
    wait for 5 ns; v(0) <= '1';
    wait for 5 ns; v(1) <= '0';
    wait for 5 ns; v(1) <= '1';
    wait for 5 ns; v(0) <= '0';
    wait;
  end process stim;

  count0 : process
  begin
    wait_event(v(0));
    hits0 <= hits0 + 1;
  end process count0;

  count1 : process
  begin
    wait_high(v(1));
    rises1 <= rises1 + 1;
  end process count1;
end architecture sim;
