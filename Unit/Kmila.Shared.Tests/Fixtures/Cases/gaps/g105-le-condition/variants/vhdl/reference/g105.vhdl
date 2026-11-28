-- G105: `<=` como relacional en condiciones (if/elsif, while, exit when) cuando el
-- operando izquierdo es un objeto: no es una asignación.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity g105 is
  port (q : out std_logic; r : out std_logic; n : out integer; b_o : out unsigned(3 downto 0));
end entity;

architecture sim of g105 is
  signal a : unsigned(3 downto 0) := "0101";
  signal b : unsigned(3 downto 0) := "0011";
begin
  b_o <= b;
  process
    variable v : integer := 7;
    variable k : integer;
  begin
    wait for 1 ns;
    if a <= b then q <= '1'; else q <= '0'; end if;
    b <= "1000";
    wait for 1 ns;
    if a <= b then q <= '1'; else q <= '0'; end if;
    if v <= 3 then r <= '1'; elsif v <= 7 then r <= '0'; else r <= 'X'; end if;
    k := 0;
    while k <= 4 loop
      k := k + 1;
    end loop;
    n <= k;
    wait for 1 ns;
    k := 0;
    loop
      k := k + 1;
      exit when 10 <= k;
    end loop;
    n <= k;
    wait;
  end process;
end architecture;
