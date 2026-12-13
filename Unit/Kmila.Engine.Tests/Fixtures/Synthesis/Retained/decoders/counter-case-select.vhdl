-- Contraejemplo: case con when others cuyas ramas eligen ENTRE DATOS (multiplexor de 5 buses), no constantes; no es un decodificador de tabla, asi que la regla de decodificadores no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;

entity dc_case_select is
  port (
    sel : in  std_logic_vector(2 downto 0);
    d0  : in  std_logic_vector(3 downto 0);
    d1  : in  std_logic_vector(3 downto 0);
    d2  : in  std_logic_vector(3 downto 0);
    d3  : in  std_logic_vector(3 downto 0);
    d4  : in  std_logic_vector(3 downto 0);
    y   : out std_logic_vector(3 downto 0)
  );
end entity dc_case_select;

architecture rtl of dc_case_select is
begin
  process (all)
  begin
    case sel is
      when "000"  => y <= d0;
      when "001"  => y <= d1;
      when "010"  => y <= d2;
      when "011"  => y <= d3;
      when "100"  => y <= d4;
      when others => y <= (others => '0');
    end case;
  end process;
end architecture rtl;
