-- G135 (v3.2.5): GHDL: m = 7 (3 + 4); tras 5 ns, m = -1 (3 + -4).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.p135.all;

entity g135 is
end entity;

architecture sim of g135 is
  signal c : complex_t := (re => to_signed(3, 8), im => to_signed(4, 8));
  signal m : sample_t;
begin
  m <= mag(c);
  process
  begin
    wait for 5 ns;
    c.im <= to_signed(-4, 8);
    wait;
  end process;
end architecture;
