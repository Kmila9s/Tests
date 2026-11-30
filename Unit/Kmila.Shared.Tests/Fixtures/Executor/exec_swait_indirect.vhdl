-- R1 (indirect): a process with a sensitivity list calls A, A calls B, B waits.
-- GHDL rejects it at analysis ("... must not contain wait statement, but calls ...");
-- Kmila only checked the directly called procedure's text.
library ieee;
use ieee.std_logic_1164.all;

entity exec_swait_indirect is
end entity;

architecture sim of exec_swait_indirect is
  signal a : std_logic := '0';
  signal y : std_logic := '0';

  procedure b_waits is
  begin
    wait for 1 ns;
  end procedure;

  procedure a_calls is
  begin
    b_waits;
  end procedure;
begin
  process (a)
  begin
    a_calls;
    y <= a;
  end process;
end architecture;
