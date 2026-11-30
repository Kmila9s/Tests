-- R4: a register written after `wait until rising_edge(clk)` is 8 flip-flops.
library ieee;
use ieee.std_logic_1164.all;

entity r4_wait_until is
  port (clk : in std_logic; d : in std_logic_vector(7 downto 0); q : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of r4_wait_until is
begin
  process
  begin
    wait until rising_edge(clk);
    q <= d;
  end process;
end architecture;
