-- R3: a process with neither a sensitivity list nor a wait never suspends.
-- GHDL accepts it at analysis (warning) and loops for ever at time 0.
library ieee;
use ieee.std_logic_1164.all;

entity exec_nowait is
end entity;

architecture sim of exec_nowait is
  signal y : std_logic := '0';
begin
  process
  begin
    y <= not y;
  end process;
end architecture;
