-- G106: elecciones de case con rango (`when 1 to 3`, `when 8 downto 6`) y listas.
library ieee;
use ieee.std_logic_1164.all;

entity g106 is
  port (code : out integer; sel : out integer);
end entity;

architecture sim of g106 is
  signal s : integer range 0 to 15 := 0;
begin
  sel <= s;
  process
  begin
    for i in 0 to 11 loop
      s <= i;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process (s)
  begin
    case s is
      when 0 => code <= 0;
      when 1 to 3 => code <= 1;
      when 4 | 5 => code <= 2;
      when 8 downto 6 => code <= 3;
      when 9 | 10 to 10 => code <= 4;
      when others => code <= 9;
    end case;
  end process;
end architecture;
