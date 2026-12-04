-- ieee.math_complex verbatim (C24b).
library ieee;
use ieee.math_real.all;
use ieee.math_complex.all;
entity ieee_math_complex is
end entity;
architecture sim of ieee_math_complex is
  signal re1, im1, m, ph, re2, im2, re3 : real := 0.0;
begin
  process
    variable a : complex := (3.0, 4.0);
    variable b : complex := (1.0, -2.0);
    variable c : complex;
    variable p : complex_polar;
  begin
    wait for 1 ns;
    c := a + b;
    re1 <= c.re; im1 <= c.im;
    m <= abs(a);
    p := complex_to_polar(a);
    ph <= p.arg;
    c := a * b;
    re2 <= c.re; im2 <= c.im;
    c := a / b;
    re3 <= c.re;
    wait;
  end process;
end architecture;
