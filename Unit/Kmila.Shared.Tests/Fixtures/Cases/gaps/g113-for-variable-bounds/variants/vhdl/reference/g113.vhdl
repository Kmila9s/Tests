-- G113: límites de un for sobre una variable que cambia entre iteraciones externas.
library ieee;
use ieee.std_logic_1164.all;

entity g113 is
  port (sum : out integer; cnt : out integer);
end entity;

architecture sim of g113 is
begin
  process
    variable n : integer := 2;
    variable s : integer;
    variable c : integer;
  begin
    for k in 1 to 3 loop
      s := 0;
      c := 0;
      for i in 1 to n loop
        s := s + i;
      end loop;
      for j in n downto 1 loop
        c := c + 1;
      end loop;
      sum <= s;
      cnt <= c;
      n := n + 1;
      wait for 1 ns;
    end loop;
    wait;
  end process;
end architecture;
