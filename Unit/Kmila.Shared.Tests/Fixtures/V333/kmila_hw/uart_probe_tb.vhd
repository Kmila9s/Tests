-- HW-E6: uart_probe with the board's blocks as kmila_hw_models.vhd simulates them (the PC's loop transport), 1100 cycles of
-- a 100 MHz clock; its other inputs held. The oracle traces its ports for the cosimulation (tools/oracle.sh blocks).
library ieee;
use ieee.std_logic_1164.all;

entity uart_probe_tb is
end entity;

architecture sim of uart_probe_tb is
  signal clk : std_logic := '0';
  signal sent, good, bad : std_logic_vector(15 downto 0);
begin
  dut : entity work.uart_probe
    port map (clk => clk, sent => sent, good => good, bad => bad);

  process
  begin
    for i in 1 to 1100 loop
      wait for 5 ns;
      clk <= '1';
      wait for 5 ns;
      clk <= '0';
    end loop;
    wait;
  end process;
end architecture;
