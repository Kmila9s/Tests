-- v3.2.5 C6 + G133: return (others => c) en una funcion que devuelve un subtype acotado
-- toma el ancho del subtype. GHDL: z = 0000, o = 1111 desde 5 ns, m = 1010 desde 5 ns.
library ieee;
use ieee.std_logic_1164.all;

entity return_others is
end entity;

architecture tb of return_others is
  subtype nibble is std_logic_vector(3 downto 0);
  function zeros return nibble is
  begin
    return (others => '0');
  end function;
  function fill(b : std_logic) return nibble is
  begin
    if b = '1' then
      return (others => '1');
    end if;
    return (others => '0');
  end function;
  signal go : std_logic := '0';
  signal z, o, m : nibble;
begin
  z <= zeros;
  o <= fill(go);
  m <= fill(go) and "1010";
  go <= '1' after 5 ns;
end architecture;
