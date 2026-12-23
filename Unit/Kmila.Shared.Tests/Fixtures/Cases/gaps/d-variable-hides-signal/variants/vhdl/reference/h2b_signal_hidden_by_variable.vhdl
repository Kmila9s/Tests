-- v3.3.2 D (H2, direct form): a process variable sent hides the signal sent of its architecture (GHDL: -Whide).
library ieee; use ieee.std_logic_1164.all;
entity h2b_signal_hidden_by_variable is end;
architecture a of h2b_signal_hidden_by_variable is
  signal clk, q : std_logic := '0';
  signal sent : std_logic_vector(3 downto 0) := "1010";
begin
  process (clk)
    variable sent : boolean := false;
  begin
    if rising_edge(clk) then
      sent := not sent;
      if sent then q <= '1'; else q <= '0'; end if;
    end if;
  end process;
  process begin
    for i in 1 to 3 loop wait for 5 ns; clk <= '1'; wait for 5 ns; clk <= '0'; end loop; wait;
  end process;
end;
