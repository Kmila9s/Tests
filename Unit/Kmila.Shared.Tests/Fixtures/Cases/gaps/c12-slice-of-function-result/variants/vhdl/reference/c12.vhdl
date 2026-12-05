-- C12 = G125c: an element and a slice of a function result, with the result's index range
-- (LRM 9.2.5: a concatenation is ascending from natural'left; an object keeps its range).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity c12 is
end entity;

architecture sim of c12 is
  function rev(x : std_logic_vector(3 downto 0)) return std_logic_vector is
  begin
    return x(0) & x(1) & x(2) & x(3);
  end function;
  function asc(x : std_logic_vector(7 downto 0)) return std_logic_vector is
    variable r : std_logic_vector(0 to 7);
  begin
    r := x;
    return r;
  end function;
  function same(x : std_logic_vector) return std_logic_vector is
  begin
    return x;
  end function;
  signal a    : std_logic_vector(3 downto 0) := "0001";
  signal w    : std_logic_vector(7 downto 0) := "11010010";
  signal i    : integer := 2;
  signal bit3 : std_logic;
  signal mid  : std_logic_vector(1 downto 0);
  signal lo   : std_logic_vector(3 downto 0);
  signal win  : std_logic_vector(2 downto 0);
  signal num  : std_logic_vector(3 downto 0);
  signal dyn  : std_logic_vector(1 downto 0);
begin
  bit3 <= rev(a)(3);             -- result 0 to 3: element 3 is x(3)
  mid  <= rev(a)(1 to 2);        -- elements 1 and 2: x(1) & x(2)
  lo   <= asc(w)(4 to 7);        -- the local's range 0 to 7
  win  <= same(w)(5 downto 3);   -- the actual's range 7 downto 0
  num  <= std_logic_vector(to_unsigned(13, 8)(3 downto 0));
  dyn  <= same(w)(i + 1 downto i);
  process
  begin
    wait for 1 ns;
    a <= "1000";
    w <= "00101101";
    i <= 4;
    wait;
  end process;
end architecture;
