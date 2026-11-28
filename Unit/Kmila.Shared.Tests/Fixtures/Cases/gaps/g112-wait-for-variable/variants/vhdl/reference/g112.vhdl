-- G112: `wait for` con una variable que cambia entre esperas.
library ieee;
use ieee.std_logic_1164.all;

entity g112 is
  port (q : out std_logic);
end entity;

architecture sim of g112 is
  signal s : std_logic := '0';
begin
  q <= s;
  process
    variable d : time := 2 ns;
  begin
    for i in 1 to 4 loop
      s <= not s;
      wait for d;
      d := d + 1 ns;
    end loop;
    wait;
  end process;
end architecture;
