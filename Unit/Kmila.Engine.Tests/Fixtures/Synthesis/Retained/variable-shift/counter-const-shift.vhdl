-- Contraejemplo: desplazamientos por cantidades CONSTANTES (3 a la izquierda, 2 a la derecha); son cableado y solo queda un mux 2:1, asi que la regla de desplazamiento variable no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vs_const_shift is
  port (
    clk  : in  std_logic;
    dir  : in  std_logic;
    x    : in  unsigned(15 downto 0);
    y    : out unsigned(15 downto 0)
  );
end entity vs_const_shift;

architecture rtl of vs_const_shift is
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if dir = '1' then
        y <= shift_left(x, 3);
      else
        y <= shift_right(x, 2);
      end if;
    end if;
  end process;
end architecture rtl;
