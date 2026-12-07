-- G151: a qualified aggregate of a vector of bits takes its own index range (ascending, from its choices),
-- also as an argument of a standard function; signed'(...) reads signed.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity qualified_aggregate is
end entity qualified_aggregate;

architecture sim of qualified_aggregate is
  signal y  : unsigned(7 downto 0);
  signal n  : integer;
  signal v  : std_logic_vector(3 downto 0);
  signal n1, n2, n3, n4, n5 : integer;
  signal w1 : unsigned(7 downto 0);
  signal v1 : std_logic_vector(5 downto 0);
  signal l1 : integer;
begin
  y  <= resize(unsigned'(3 downto 0 => '1'), 8);
  n  <= to_integer(unsigned'(0 to 2 => '1'));
  v  <= std_logic_vector(unsigned'(3 downto 0 => '0'));
  n1 <= to_integer(unsigned'(3 => '1', 2 downto 0 => '0'));
  n2 <= to_integer(unsigned'(0 => '1', 1 to 3 => '0'));
  n3 <= to_integer(unsigned'(5 downto 2 => '1', 1 downto 0 => '0'));
  n4 <= to_integer(signed'(2 downto 0 => '1'));
  n5 <= to_integer(unsigned'('1', '0', '0'));
  w1 <= resize(unsigned'(3 => '1', 2 downto 0 => '0'), 8);
  v1 <= std_logic_vector'(5 downto 3 => '1', 2 downto 0 => 'Z');
  l1 <= to_integer(resize(unsigned'(9 downto 2 => '1'), 12));
end architecture sim;
