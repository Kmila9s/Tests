-- G127: arreglo 2-D con índices a(i, j): lectura y escritura.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
entity g127 is
end entity;
architecture sim of g127 is
  type mat is array (0 to 1, 0 to 2) of integer range 0 to 15;
  signal m : mat := ((1, 2, 3), (4, 5, 6));
  signal s : integer range 0 to 63 := 0;
  signal e : integer range 0 to 15 := 0;
  type bm is array (0 to 1, 3 downto 0) of std_logic;
  signal b : bm := ("1010", "0110");
  signal x, y : std_logic := '0';
begin
  x <= b(1, 2);
  y <= b(0, 0) xor b(1, 3);
  process
    variable acc : integer;
  begin
    wait for 1 ns;
    m(1, 2) <= 9;
    b(0, 0) <= '1';
    wait for 1 ns;
    acc := 0;
    for i in 0 to 1 loop
      for j in 0 to 2 loop
        acc := acc + m(i, j);
      end loop;
    end loop;
    s <= acc;
    e <= m(1, 2);
    wait;
  end process;
end architecture;
