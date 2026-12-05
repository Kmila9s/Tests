-- ieee.fixed_pkg read verbatim (C24b): sfixed and ufixed signals with negative index ranges,
-- conversions from real and integer, +, *, abs, resize with saturation, size_res, comparisons,
-- to_real, to_integer, to_slv.
library ieee;
use ieee.std_logic_1164.all;
use ieee.fixed_pkg.all;

entity ieee_fixed_pkg is
end entity;

architecture sim of ieee_fixed_pkg is
  signal a  : sfixed(3 downto -4) := to_sfixed(2.5, 3, -4);
  signal b  : sfixed(3 downto -4) := to_sfixed(-1.25, 3, -4);
  signal s  : sfixed(4 downto -4);
  signal p  : sfixed(7 downto -8);
  signal u  : ufixed(3 downto -2) := to_ufixed(5.75, 3, -2);
  signal r  : real := 0.0;
  signal i  : integer := 0;
  signal gt : boolean := false;
  signal v  : std_logic_vector(8 downto 0);
begin
  s <= a + b;
  p <= a * b;
  process
  begin
    wait for 1 ns;
    a <= to_sfixed(-3.5, a);
    wait for 1 ns;
    r <= to_real(s);
    i <= to_integer(u);
    b <= resize(a * a, b'high, b'low);
    gt <= a > b;
    v <= to_slv(abs(a));
    wait;
  end process;
end architecture;
