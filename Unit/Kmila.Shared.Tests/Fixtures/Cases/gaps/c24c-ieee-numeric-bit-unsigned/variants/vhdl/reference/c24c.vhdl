-- C24a: numeric_bit_unsigned (bit_vector as unsigned).
library ieee;
use ieee.numeric_bit_unsigned.all;

entity c24c is
end entity;

architecture sim of c24c is
  signal a  : bit_vector(7 downto 0) := x"0F";
  signal b  : bit_vector(7 downto 0) := x"01";
  signal s  : bit_vector(7 downto 0);
  signal n  : natural;
  signal c  : bit_vector(7 downto 0);
  signal gt : boolean;
begin
  s  <= a + b;
  n  <= to_integer(a);
  c  <= to_bv(77, 8);
  gt <= a > b;
  process
  begin
    wait for 1 ns;
    a <= x"80";
    b <= x"90";
    wait;
  end process;
end architecture;
