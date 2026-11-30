-- G110: dos funciones con el mismo nombre y distinta firma; GHDL elige por tipo de los actuales.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
entity g110 is
end entity;
architecture sim of g110 is
  function dbl(x : integer) return integer is
  begin
    return 2 * x;
  end function;
  function dbl(x : std_logic_vector(3 downto 0)) return std_logic_vector is
  begin
    return x(2 downto 0) & '0';
  end function;
  signal n : integer := 0;
  signal v : std_logic_vector(3 downto 0) := "0000";
begin
  process
  begin
    n <= dbl(21);
    v <= dbl("0011");
    wait for 1 ns;
    n <= dbl(n);
    v <= dbl(v);
    wait;
  end process;
end architecture;
