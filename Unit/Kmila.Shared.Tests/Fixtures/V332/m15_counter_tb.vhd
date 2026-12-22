library ieee;
use ieee.std_logic_1164.all;

entity counter_tb is
end entity;

architecture sim of counter_tb is
  signal clk, n_rst : std_logic := '0';
  signal cout : std_logic_vector(7 downto 0);
begin
  dut : entity work.counter port map (clk => clk, n_rst => n_rst, cout => cout);
  clk <= not clk after 5 ns;
  process begin
    n_rst <= '0'; wait for 22 ns;
    n_rst <= '1'; wait for 100 ns;
    assert cout = x"0A" report "cout is not 10" severity note;
    wait for ;
  end process;
end architecture;
