-- S1: a clocked process whose clock edge is not the first branch: the branches before it are
-- asynchronous controls (reset, set). ghdl synth: 4 register bits.
library ieee;
use ieee.std_logic_1164.all;

entity s1_async_set_reset is
  port (clk, rst, set : in std_logic; d : in std_logic_vector(3 downto 0); q : out std_logic_vector(3 downto 0));
end entity;

architecture rtl of s1_async_set_reset is
begin
  process (clk, rst, set)
  begin
    if rst = '1' then
      q <= "0000";
    elsif set = '1' then
      q <= "1111";
    elsif rising_edge(clk) then
      q <= d;
    end if;
  end process;
end architecture;
