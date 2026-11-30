-- R2: a function cannot wait (GHDL rejects it at analysis).
library ieee;
use ieee.std_logic_1164.all;

entity exec_fwait_direct is
end entity;

architecture sim of exec_fwait_direct is
  signal y : integer := 0;

  function slow(x : integer) return integer is
  begin
    wait for 1 ns;
    return x + 1;
  end function;
begin
  process
  begin
    y <= slow(1);
    wait;
  end process;
end architecture;
