-- G114: selector de case que es una expresión con operadores (`mod`, `+`, slice).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity g114 is
  port (m : out integer; k : out integer);
end entity;

architecture sim of g114 is
  signal n : unsigned(3 downto 0) := (others => '0');
begin
  process
  begin
    for i in 0 to 7 loop
      n <= to_unsigned(i, 4);
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process (n)
  begin
    case to_integer(n) mod 4 is
      when 0 => m <= 10;
      when 1 => m <= 11;
      when others => m <= 19;
    end case;
    case to_integer(n) + 1 is
      when 1 | 2 => k <= 1;
      when others => k <= 2;
    end case;
  end process;
end architecture;
