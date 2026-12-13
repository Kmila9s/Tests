-- Ejerce (sub-entidad): sumador completo de 1 bit, instanciado 8 veces por hi_ripple_adder8 con for generate.
library ieee;
use ieee.std_logic_1164.all;

entity hi_full_adder is
  port (
    a, b, cin : in  std_logic;
    s, cout   : out std_logic
  );
end entity hi_full_adder;

architecture rtl of hi_full_adder is
begin
  s    <= a xor b xor cin;
  cout <= (a and b) or (a and cin) or (b and cin);
end architecture rtl;
