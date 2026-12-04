-- Decimal literals with an exponent (C24b, from math_real's KC constant).
entity exponent_literals is
end entity;
architecture sim of exponent_literals is
  signal a, b, c, d : real := 0.0;
  signal n : integer := 0;
  constant K : real := 6.0725293500888142e-01;
begin
  a <= K;
  b <= 2.5E+3;
  c <= 1.25e-3 * 4.0;
  d <= 7.0E2 - 1.0e0;
  n <= 1e3 + 2E1;
end architecture;
