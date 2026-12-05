-- G133 (2026-11-30): un subtype declarado en la arquitectura; GHDL: z = 0101, y = 1010 (4 bits). Kmila: 32 bits en U (el subtype se omite: VHD-SUBTYPE-DROPPED).
library ieee;
use ieee.std_logic_1164.all;
entity subw is
end entity;
architecture tb of subw is
  subtype nibble is std_logic_vector(3 downto 0);
  signal z : nibble := "0101";
  signal y : nibble;
begin
  y <= not z;
end architecture;
