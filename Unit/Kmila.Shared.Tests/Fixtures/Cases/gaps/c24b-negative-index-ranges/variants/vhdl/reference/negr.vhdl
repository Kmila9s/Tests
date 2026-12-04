-- C24b: arrays with a negative index range (the sfixed shape: 3 downto -4), read, written
-- and sliced by literal, constant and variable indices, with a loop over 'range and an aggregate.
library ieee;
use ieee.std_logic_1164.all;
entity negr is
end entity;
architecture sim of negr is
  type sf is array (integer range <>) of std_logic;
  signal a : sf(3 downto -4) := "00101100";
  signal b : sf(-2 to 1) := "1000";
  signal y0, y1, y2, y3, y4 : std_logic;
  signal s : sf(1 downto -2);
  signal h, l, n : integer := 0;
  signal ones : integer := 0;
  signal c : sf(0 downto -3) := (-1 => '1', others => '0');
  constant K : integer := -3;
begin
  y0 <= a(-2);
  y1 <= a(K);
  y2 <= b(-2);
  s <= a(1 downto -2);
  process
    variable i : integer;
  begin
    wait for 1 ns;
    i := -4;
    y3 <= a(i);
    a(-4) <= '1';
    b(-1) <= '1';
    a(0 downto -1) <= "11";
    h <= a'high; l <= a'low; n <= a'length;
    wait for 1 ns;
    y4 <= a(i);
    for j in a'range loop
      if a(j) = '1' then ones <= ones + 1; end if;
      wait for 0 ns;
    end loop;
    c(-3) <= '1';
    wait;
  end process;
end architecture;
