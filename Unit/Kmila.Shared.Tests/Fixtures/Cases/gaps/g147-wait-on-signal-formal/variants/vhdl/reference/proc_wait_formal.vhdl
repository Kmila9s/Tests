-- G147: a procedure waits on its signal formal (wait until / wait on); the caller must wake up.
library ieee;
use ieee.std_logic_1164.all;

entity proc_wait_formal is
end entity proc_wait_formal;

architecture sim of proc_wait_formal is
  signal clk    : std_logic := '0';
  signal rises  : integer := 0;
  signal events : integer := 0;

  procedure wait_rising(signal c : in std_logic) is
  begin
    wait until c = '1';
  end procedure wait_rising;

  procedure wait_event(signal c : in std_logic) is
  begin
    wait on c;
  end procedure wait_event;
begin
  clk <= not clk after 5 ns;

  count_rises : process
  begin
    wait_rising(clk);
    rises <= rises + 1;
  end process count_rises;

  count_events : process
  begin
    wait_event(clk);
    events <= events + 1;
  end process count_events;
end architecture sim;
