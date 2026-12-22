-- v3.3.2 D (H2, from KmilaHardware uart_probe): a process variable of an instantiated unit has the name of a port of
-- the unit that instantiates it.
library ieee; use ieee.std_logic_1164.all;
entity h2_leaf is port (clk : in std_logic; q : out std_logic); end;
architecture a of h2_leaf is
begin
  process (clk)
    variable sent : boolean := false;
  begin
    if rising_edge(clk) then
      sent := not sent;
      if sent then q <= '1'; else q <= '0'; end if;
    end if;
  end process;
end;
library ieee; use ieee.std_logic_1164.all;
entity h2_mid is port (clk : in std_logic; sent : out std_logic); end;
architecture a of h2_mid is
begin
  u : entity work.h2_leaf port map (clk => clk, q => sent);
end;
library ieee; use ieee.std_logic_1164.all;
entity h2_local_variable_capture is end;
architecture a of h2_local_variable_capture is
  signal clk, s : std_logic := '0';
begin
  dut : entity work.h2_mid port map (clk => clk, sent => s);
  process
  begin
    for i in 1 to 4 loop
      wait for 5 ns; clk <= '1';
      wait for 5 ns; clk <= '0';
    end loop;
    wait;
  end process;
end;
