library ieee;
use ieee.std_logic_1164.all;

entity fail_sensitive_after_update is
end entity;

architecture sim of fail_sensitive_after_update is
  signal n : integer := 0;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process (n)
  begin
    assert n < 3 report "n reached 3 (sensitive process)" severity failure;
  end process;
end architecture;
