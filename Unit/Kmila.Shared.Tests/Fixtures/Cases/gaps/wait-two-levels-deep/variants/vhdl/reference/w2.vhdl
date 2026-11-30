-- A process without a sensitivity list calls A, A calls B, B waits (two levels deep).
-- Legal VHDL: the process suspends inside B. Kmila said "never suspends" (only one level was seen).
library ieee;
use ieee.std_logic_1164.all;

entity w2 is
end entity;

architecture sim of w2 is
  signal y : std_logic := '0';

  procedure b_waits is
  begin
    wait for 2 ns;
  end procedure;

  procedure a_calls is
  begin
    b_waits;
  end procedure;
begin
  process
  begin
    y <= not y;
    a_calls;
  end process;
end architecture;
