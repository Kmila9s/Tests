-- G145: 'delayed(T) on the right of a concurrent signal assignment.
library ieee;
use ieee.std_logic_1164.all;

entity delayed_attr is
end entity delayed_attr;

architecture sim of delayed_attr is
  constant PULSE_WIDTH : time := 3 ns;
  signal data_in      : std_logic := '0';
  signal data_delayed : std_logic;
begin
  data_delayed <= data_in'delayed(PULSE_WIDTH);

  stim : process
  begin
    wait for 5 ns;
    data_in <= '1';
    wait for 5 ns;
    data_in <= '0';
    wait;
  end process stim;
end architecture sim;
