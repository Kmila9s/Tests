library ieee;
use ieee.std_logic_1164.all;

entity env_fail_assertfn is
end entity;

architecture sim of env_fail_assertfn is
  signal n : integer := 0;

  function ok(x : integer) return boolean is
  begin
    assert x < 2 report "n reached 2 inside the assert's function" severity failure;
    return true;
  end function;
begin
  process
  begin
    for i in 1 to 4 loop
      n <= i;
      wait for 1 ns;
      assert ok(n) report "outer assertion" severity error;
    end loop;
    wait;
  end process;
end architecture;
