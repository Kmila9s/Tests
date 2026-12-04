-- G131 + C20 (v3.2.5 E): real objects, arithmetic, conversions integer()/real(), abs, comparisons, time x real.
library ieee;
use ieee.std_logic_1164.all;
use ieee.math_real.all;

entity g131 is
end entity;

architecture sim of g131 is
  constant K   : real := 2.5;
  constant T   : time := 10 ns;
  signal a     : real := 1.0;
  signal b     : real := 0.0;
  signal q     : real;
  signal n     : integer := 0;
  signal m     : integer := 0;
  signal s     : std_logic := '0';
  signal ab    : real := 0.0;
  signal cmp   : boolean := false;
begin
  b   <= a / 3.0;
  q   <= a * K + 0.25;
  n   <= integer(a * K);
  m   <= integer(sqrt(16.0));
  ab  <= abs(a - K);
  cmp <= a > 1.5;
  process
  begin
    wait for T * 0.5;
    s <= '1';
    wait for K * 1 ns;
    s <= '0';
    a <= 3.0;
    wait;
  end process;
end architecture;
