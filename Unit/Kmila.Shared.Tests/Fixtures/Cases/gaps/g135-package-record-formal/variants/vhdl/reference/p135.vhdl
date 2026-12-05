-- G135 (v3.2.5): un formal de tipo record de un paquete nombra sus campos en el cuerpo de la funcion.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

package p135 is
  subtype sample_t is signed(7 downto 0);
  type complex_t is record
    re : sample_t;
    im : sample_t;
  end record;
  function mag(a : complex_t) return sample_t;
end package;

package body p135 is
  function mag(a : complex_t) return sample_t is
  begin
    return a.re + a.im;
  end function;
end package body;
