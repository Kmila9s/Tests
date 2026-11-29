-- Procedimiento recursivo con wait: cada activación conserva su n tras suspenderse.
library ieee;
use ieee.std_logic_1164.all;

entity recproc is
  port (s : out std_logic; depth : out integer);
end entity;

architecture sim of recproc is
  procedure pulses(n : in natural; signal o : out std_logic; signal d : out integer) is
  begin
    if n > 0 then
      d <= n;
      o <= '1';
      wait for 1 ns;
      o <= '0';
      wait for 1 ns;
      pulses(n - 1, o, d);
      d <= n;
      wait for 1 ns;
    end if;
  end procedure;
begin
  process
  begin
    s <= '0';
    depth <= 0;
    pulses(3, s, depth);
    wait;
  end process;
end architecture;
