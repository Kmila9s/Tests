-- G125b (v3.2.5): un indice sobre el resultado de una funcion que devuelve un subtype
-- acotado (3 downto 0). GHDL: rev("0001") = "1000", asi que b = rev(a)(3) = '1' en 0 ns;
-- con a = "1000" en 1 ns, rev = "0001" y b = '0'; c = twice(n)(0) sigue el bit menos significativo.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity index_result is
end entity;

architecture sim of index_result is
  subtype nibble is std_logic_vector(3 downto 0);
  function rev(x : nibble) return nibble is
  begin
    return x(0) & x(1) & x(2) & x(3);
  end function;
  function twice(x : nibble) return nibble is
  begin
    return std_logic_vector(unsigned(x) + unsigned(x));
  end function;
  signal a : nibble := "0001";
  signal b, c, d : std_logic := '0';
begin
  b <= rev(a)(3);
  c <= twice(a)(1);
  d <= rev(a)(0);
  process
  begin
    wait for 1 ns;
    a <= "1000";
    wait;
  end process;
end architecture;
