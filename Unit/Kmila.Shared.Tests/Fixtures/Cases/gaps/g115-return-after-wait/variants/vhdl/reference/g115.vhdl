-- G115: return inside an if/loop of a procedure, executed after the procedure resumed from a wait in that same if.
library ieee;
use ieee.std_logic_1164.all;

entity g115 is
end entity;

architecture sim of g115 is
  signal s    : integer   := 0;
  signal done : std_logic := '0';

  procedure p(signal o : out integer) is
  begin
    for i in 1 to 5 loop
      if i = 3 then
        wait for 2 ns;
        o <= 30;
        return;
      end if;
      o <= i;
      wait for 1 ns;
    end loop;
    o <= 99;
  end procedure;
begin
  process
  begin
    p(s);
    wait for 1 ns;
    done <= '1';
    wait;
  end process;
end architecture;
