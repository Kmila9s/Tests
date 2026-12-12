-- Contraejemplo: comparador de IGUALDAD de 16 bits (y desigualdad); se resuelve con XOR y reduccion AND, sin propagacion de acarreo, asi que la regla de cadena de acarreo no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;

entity ca_equality16 is
  port (
    a  : in  std_logic_vector(15 downto 0);
    b  : in  std_logic_vector(15 downto 0);
    eq : out std_logic;
    ne : out std_logic
  );
end entity ca_equality16;

architecture rtl of ca_equality16 is
  signal same : std_logic;
begin
  same <= '1' when a = b else '0';
  eq   <= same;
  ne   <= not same;
end architecture rtl;
