-- R7: a signal named clk in a sensitivity list is not a clock without an edge: no flip-flop.
library ieee;
use ieee.std_logic_1164.all;

entity r7_clock_by_name is
  port (clk, d : in std_logic; q : out std_logic);
end entity;

architecture rtl of r7_clock_by_name is
begin
  process (clk, d)
  begin
    q <= clk and d;
  end process;
end architecture;
