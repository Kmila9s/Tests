-- ieee.math_real verbatim: transcendental functions with GHDL's exact values (C24b).
library ieee;
use ieee.math_real.all;
entity ieee_math_real is
end entity;
architecture sim of ieee_math_real is
  signal a1, a2, a3, s1, c1, e1, l1, q1 : real := 0.0;
begin
  process
  begin
    wait for 1 ns;
    a1 <= arctan(4.0 / 3.0);
    a2 <= arctan(4.0, 3.0);
    a3 <= arctan(0.5);
    s1 <= sin(1.0);
    c1 <= cos(1.0);
    e1 <= exp(1.5);
    l1 <= log(10.0);
    q1 <= sqrt(2.0);
    wait;
  end process;
end architecture;
