-- Contraejemplo: multiplicacion por potencias de 2 (x*8, x*16); el sintetizador la reduce a desplazamiento (cableado), asi que la regla de multiplicador en LUT no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity mu_power_of_two is
  port (
    x   : in  unsigned(7 downto 0);
    x8  : out unsigned(11 downto 0);
    x16 : out unsigned(12 downto 0)
  );
end entity mu_power_of_two;

architecture rtl of mu_power_of_two is
begin
  x8  <= resize(x * to_unsigned(8, 4), 12);
  x16 <= resize(x * to_unsigned(16, 5), 13);
end architecture rtl;
