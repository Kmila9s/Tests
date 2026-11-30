library ieee;
use ieee.std_logic_1164.all;

entity env_fail_until is
end entity;

architecture sim of env_fail_until is
  signal n : integer := 0;
  signal seen : integer := 0;

  function above(x : integer) return boolean is
  begin
    assert x < 3 report "n reached 3 in the wait condition" severity failure;
    return x > 10;
  end function;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process
  begin
    wait until above(n);
    seen <= 1;
    wait;
  end process;
end architecture;
