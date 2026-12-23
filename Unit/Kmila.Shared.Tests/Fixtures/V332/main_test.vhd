library ieee;
use ieee.std_logic_1164.all;
entity ha_tb is
end entity;
architecture sim of ha_tb is
  signal a, b, s, c : std_logic := '0';
begin
  dut : entity work.ha port map (a => a, b => b, s => s, c => c);
  process
  begin
    a <= '0'; b <= '1'; wait for 10 ns;
    a <= '1'; b <= '0'; wait for 10 ns;
    a <= '1'; b <= '1'; wait for 10 ns;
    a <= '0'; b <= '0'; wait;
  end process;
end architecture;
