-- R2: a register held in an internal signal (not a port) is still 4 flip-flops.
library ieee;
use ieee.std_logic_1164.all;

entity r2_ff_internal is
  port (clk : in std_logic; d : in std_logic_vector(3 downto 0); q : out std_logic_vector(3 downto 0));
end entity;

architecture rtl of r2_ff_internal is
  signal r : std_logic_vector(3 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      r <= d;
    end if;
  end process;
  q <= not r;
end architecture;
