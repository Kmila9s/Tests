-- G149: 'stable(T) and 'quiet(T) with a static time that is not a literal (a constant).
library ieee;
use ieee.std_logic_1164.all;

entity stable_const is
end entity stable_const;

architecture sim of stable_const is
  constant SETUP_TIME : time := 2 ns;
  signal clk      : std_logic := '0';
  signal data_in  : std_logic := '0';
  signal ok_lit   : boolean := false;
  signal ok_const : boolean := false;
  signal quiet_q  : boolean := false;
begin
  clk <= not clk after 5 ns when now < 60 ns;

  check : process (clk)
  begin
    if rising_edge(clk) then
      ok_lit   <= data_in'stable(2 ns);
      ok_const <= data_in'stable(SETUP_TIME);
      quiet_q  <= data_in'quiet(SETUP_TIME);
    end if;
  end process check;

  stim : process
  begin
    wait for 4 ns;  data_in <= '1';   -- 1 ns before the edge at 5 ns: not stable
    wait for 10 ns; data_in <= '0';   -- 14 ns: 1 ns before 15
    wait for 7 ns;  data_in <= '1';   -- 21 ns: 4 ns before 25: stable
    wait;
  end process stim;
end architecture sim;
