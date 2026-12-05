-- ieee.float_pkg read verbatim (C24b): float32 from real and integer, + - * /, abs, negation,
-- comparisons, to_real, to_integer and to_slv, against GHDL.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use ieee.float_pkg.all;

entity ieee_float_pkg is
end entity;

architecture sim of ieee_float_pkg is
  signal a  : float32 := to_float(2.5);
  signal b  : float32 := to_float(-1.25);
  signal c  : float32 := to_float(6.75);
  signal s, p, q, d, n, m, i3 : float32;
  signal r1, r2, r3, rd : real := 0.0;
  signal ci : integer := 0;
  signal gt, lt, eq : boolean := false;
  signal bits : std_logic_vector(31 downto 0);
begin
  s  <= a + b;
  p  <= a * b;
  q  <= a / b;
  d  <= c - b;
  n  <= abs b;
  m  <= -c;
  i3 <= to_float(13, 8, 23);
  process
  begin
    wait for 1 ns;
    r1   <= to_real(s);
    r2   <= to_real(p);
    r3   <= to_real(q);
    rd   <= to_real(i3 * b);
    ci   <= to_integer(c);
    gt   <= a > b;
    lt   <= b < c;
    eq   <= c = c;
    bits <= to_slv(d);
    wait;
  end process;
end architecture;
