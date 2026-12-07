-- G150: a driver that has not assigned yet takes part in the resolution with the signal's initial value (LRM 14.7.2).
library ieee;
use ieee.std_logic_1164.all;

entity driver_initial is
end entity driver_initial;

architecture sim of driver_initial is
  signal s  : std_logic_vector(1 downto 0);
  signal en : std_logic := '0';
begin
  s <= "00";
  p : process (en)
  begin
    if en = '1' then
      s <= "11";
    end if;
  end process p;
  en <= '1' after 5 ns;
end architecture sim;
