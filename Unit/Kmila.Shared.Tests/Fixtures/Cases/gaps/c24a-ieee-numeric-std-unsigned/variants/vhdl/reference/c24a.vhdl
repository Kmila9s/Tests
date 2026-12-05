-- C24a: numeric_std_unsigned (std_logic_vector as unsigned) and std_logic_textio (empty in 2008).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std_unsigned.all;
use ieee.std_logic_textio.all;

entity c24a is
end entity;

architecture sim of c24a is
  signal a   : std_logic_vector(7 downto 0) := x"0F";
  signal b   : std_logic_vector(7 downto 0) := x"01";
  signal s   : std_logic_vector(7 downto 0);
  signal p   : std_logic_vector(15 downto 0);
  signal lt  : boolean;
  signal n   : natural;
  signal c   : std_logic_vector(7 downto 0);
  signal sh  : std_logic_vector(7 downto 0);
begin
  s  <= a + b;
  p  <= a * b;
  lt <= a < b;
  n  <= to_integer(a);
  c  <= to_slv(200, 8);
  sh <= a sll 2;
  process
  begin
    wait for 1 ns;
    a <= x"F0";
    b <= x"11";
    wait;
  end process;
end architecture;
