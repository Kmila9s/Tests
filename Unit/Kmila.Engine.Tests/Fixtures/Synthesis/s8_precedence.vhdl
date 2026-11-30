-- S8: in a + b * c the multiplication feeds the addition.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity s8_precedence is
  port (a, b, c : in unsigned(3 downto 0); y : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of s8_precedence is
begin
  y <= std_logic_vector(resize(a, 8) + b * c);
end architecture;
