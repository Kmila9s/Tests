library ieee; use ieee.std_logic_1164.all; use ieee.numeric_std.all;
entity c21 is end;
architecture a of c21 is
  type st is (idle, run, stop);
  signal s : st := idle;
  signal y : std_logic := '0';
begin
  y <= '1' when s > run else '0';
  process begin wait for 1 ns; s <= run; wait for 1 ns; s <= stop; wait; end process;
end;
