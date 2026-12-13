-- Contraejemplo: un archivo con una entidad de dos arquitecturas (popcount grande y paridad pequena) y un top que instancia entity work.hi_bit_unit(parity); solo debe contarse la arquitectura elegida, no ambas ni la ultima analizada por defecto.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity hi_bit_unit is
  port (
    d : in  std_logic_vector(7 downto 0);
    y : out std_logic_vector(3 downto 0)
  );
end entity hi_bit_unit;

-- Arquitectura 1 (no se usa en el top): cuenta los unos de d (sumadores).
architecture popcount of hi_bit_unit is
begin
  process (all)
    variable cnt : unsigned(3 downto 0);
  begin
    cnt := (others => '0');
    for i in d'range loop
      if d(i) = '1' then
        cnt := cnt + 1;
      end if;
    end loop;
    y <= std_logic_vector(cnt);
  end process;
end architecture popcount;

-- Arquitectura 2 (la que elige el top): solo la paridad de d en el bit 0.
architecture parity of hi_bit_unit is
begin
  y <= "000" & (xor d);
end architecture parity;

library ieee;
use ieee.std_logic_1164.all;

entity hi_arch_select is
  port (
    lo_byte : in  std_logic_vector(7 downto 0);
    hi_byte : in  std_logic_vector(7 downto 0);
    p_lo    : out std_logic;
    p_hi    : out std_logic
  );
end entity hi_arch_select;

architecture structural of hi_arch_select is
  signal y_lo, y_hi : std_logic_vector(3 downto 0);
begin
  u_lo : entity work.hi_bit_unit(parity)
    port map (d => lo_byte, y => y_lo);

  u_hi : entity work.hi_bit_unit(parity)
    port map (d => hi_byte, y => y_hi);

  p_lo <= y_lo(0);
  p_hi <= y_hi(0);
end architecture structural;
