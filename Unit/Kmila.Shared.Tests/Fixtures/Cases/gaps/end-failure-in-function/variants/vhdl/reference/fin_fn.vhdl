-- End of simulation requested inside a function used in an assignment (severity failure):
-- the run ends at that instant and the assignment of that delta is not applied.
library ieee;
use ieee.std_logic_1164.all;

entity fin_fn is
end entity;

architecture sim of fin_fn is
  signal n : integer := 0;
  signal y : integer := 0;

  function checked(x : integer) return integer is
  begin
    assert x < 3 report "x reached 3" severity failure;
    return x * 10;
  end function;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      wait for 1 ns;
      y <= checked(n);
      wait for 1 ns;
    end loop;
    wait;
  end process;
end architecture;
