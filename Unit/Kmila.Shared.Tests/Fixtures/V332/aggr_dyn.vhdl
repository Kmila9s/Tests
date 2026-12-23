-- Aggregate target with a dynamic index: (a(i), b) <= x reads i, so a change of i alone re-runs it.
library ieee;
use ieee.std_logic_1164.all;

entity aggr_dyn is
end entity;

architecture sim of aggr_dyn is
  signal a : std_logic_vector(3 downto 0) := "0000";
  signal b : std_logic := '0';
  signal x : std_logic_vector(1 downto 0) := "11";
  signal i : integer range 0 to 3 := 0;
begin
  (a(i), b) <= x;

  stim : process
  begin
    wait for 1 ns;
    i <= 2;
    wait for 1 ns;
    i <= 3;
    wait for 1 ns;
    x <= "10";
    wait;
  end process;
end architecture;
