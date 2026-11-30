-- R1 (direct): a process with a sensitivity list contains a wait statement.
library ieee;
use ieee.std_logic_1164.all;

entity exec_swait_direct is
end entity;

architecture sim of exec_swait_direct is
  signal a : std_logic := '0';
  signal y : std_logic := '0';
begin
  process (a)
  begin
    y <= a;
    wait for 1 ns;
  end process;
end architecture;
