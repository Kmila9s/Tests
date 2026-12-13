-- G152 (v3.2.7 C8): float_pkg eq/gt with check_error => true. The nested "=" and ">" of Nextafter were compiled while
-- the package body was scanned, and with them eq and gt, before Unordered (further down) was registered: its call
-- stayed unresolved and eq/gt read false.
library ieee;
use ieee.std_logic_1164.all;
use ieee.float_pkg.all;
entity fcmp is end entity;
architecture sim of fcmp is
  signal c : float32 := to_float(6.75);
  signal b : float32 := to_float(-1.25);
  signal e1, e2, u1, g1, g2 : boolean := false;
  signal cl : integer := 0;
begin
  process begin
    wait for 1 ns;
    e1 <= eq(c, c, check_error => false);
    e2 <= eq(c, c, check_error => true);
    u1 <= Unordered(c, c);
    g1 <= gt(c, b, check_error => false);
    g2 <= gt(c, b, check_error => true);
    cl <= valid_fpstate'pos(Classfp(c, true));
    wait;
  end process;
end architecture;
