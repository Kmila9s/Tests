-- S15: a & b concatenates two 4-bit vectors into 8 bits.
library ieee;
use ieee.std_logic_1164.all;

entity s15_concat is
  port (a, b : in std_logic_vector(3 downto 0); y : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of s15_concat is
begin
  y <= a & b;
end architecture;
