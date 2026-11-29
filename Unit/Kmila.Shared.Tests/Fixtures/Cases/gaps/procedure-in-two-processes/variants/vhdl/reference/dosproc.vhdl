-- Dos procesos dentro del mismo procedimiento con wait intercalados: cada llamada
-- tiene su propia variable local y su propio formal.
library ieee;
use ieee.std_logic_1164.all;

entity dosproc is
  port (q1 : out integer; q2 : out integer);
end entity;

architecture sim of dosproc is
  procedure count_up(constant step : in natural; signal q : out integer) is
    variable c : natural := 0;
  begin
    for i in 1 to 3 loop
      c := c + step;
      q <= c;
      wait for step * 1 ns;
    end loop;
  end procedure;
begin
  p1 : process
  begin
    count_up(1, q1);
    wait;
  end process;

  p2 : process
  begin
    count_up(2, q2);
    wait;
  end process;
end architecture;
