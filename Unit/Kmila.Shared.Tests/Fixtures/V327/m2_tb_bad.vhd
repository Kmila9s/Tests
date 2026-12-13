library ieee;
use ieee.std_logic_1164.all;
entity tb_and2 is
end entity;
architecture sim of tb_and2 is
  signal a, b, y : std_logic := '0';
  signal clk : std_logic := '0';
begin
  dut : entity work.and3 port map (a => a, b => b, y => y);
  a <= '1' after 5 ns;
end architecture;
