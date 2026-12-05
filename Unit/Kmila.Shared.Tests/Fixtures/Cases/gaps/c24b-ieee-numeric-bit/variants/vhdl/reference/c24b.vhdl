-- C24a: numeric_bit (unsigned/signed as arrays of bit) and numeric_bit_unsigned.
library ieee;
use ieee.numeric_bit.all;

entity c24b is
end entity;

architecture sim of c24b is
  signal a  : unsigned(7 downto 0) := x"0F";
  signal b  : unsigned(7 downto 0) := x"01";
  signal sa : signed(7 downto 0)   := x"F0";
  signal s  : unsigned(7 downto 0);
  signal d  : signed(7 downto 0);
  signal n  : natural;
  signal i  : integer;
  signal r  : unsigned(3 downto 0);
  signal u  : unsigned(3 downto 0);
  signal e  : boolean;
begin
  s <= a + b;
  d <= sa - 1;
  n <= to_integer(a);
  i <= to_integer(sa);
  r <= resize(a, 4);
  e <= rising_edge(a(0)) or a = b;
  process
  begin
    wait for 1 ns;
    a <= x"F0";
    sa <= x"05";
    wait;
  end process;
end architecture;
