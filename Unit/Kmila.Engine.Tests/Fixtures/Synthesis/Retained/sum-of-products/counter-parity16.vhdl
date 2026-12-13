-- Contraejemplo: paridad XOR de 16 bits; la XOR no tiene una suma de productos compacta (2^15 terminos), se mapea como arbol de XOR, asi que la regla de suma de productos no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;

entity sp_parity16 is
  port (
    d    : in  std_logic_vector(15 downto 0);
    even : out std_logic;
    odd  : out std_logic
  );
end entity sp_parity16;

architecture rtl of sp_parity16 is
  signal p : std_logic;
begin
  p    <= xor d;
  odd  <= p;
  even <= not p;
end architecture rtl;
