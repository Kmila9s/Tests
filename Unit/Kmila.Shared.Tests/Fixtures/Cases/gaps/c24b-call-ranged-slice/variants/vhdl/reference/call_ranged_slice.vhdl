-- G143 (C24b): a slice with fixed bounds, result (7 downto 0), of a local whose range each call computes;
-- valid (GHDL runs it), it was an analysis error and its write was dropped.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use ieee.float_pkg.all;

entity call_ranged_slice is
end entity;

architecture sim of call_ranged_slice is
  function nm (fract : unsigned; expon : signed; constant exponent_width : natural; constant fraction_width : natural; constant nguard : natural) return UNRESOLVED_float is
    variable sfract : UNSIGNED (fract'high downto 0);
    variable rfract : UNSIGNED (fraction_width-1 downto 0);
    variable exp    : SIGNED (exponent_width+1 downto 0);
    variable rexp   : SIGNED (exponent_width+1 downto 0);
    variable rexpon : UNSIGNED (exponent_width-1 downto 0);
    variable result : UNRESOLVED_float (exponent_width downto -fraction_width);
    variable shiftr : integer;
  begin
    shiftr := find_leftmost (to_01(fract), '1') - fraction_width - nguard;
    exp := resize (expon, exp'length) + shiftr;
    sfract := fract srl shiftr;
    rfract := sfract (fraction_width-1+nguard downto nguard);
    rexp   := exp(rexp'range);
    rexpon := UNSIGNED (rexp(exponent_width-1 downto 0));
    rexpon (exponent_width-1)          := not rexpon(exponent_width-1);
    result (7 downto 0)            := UNRESOLVED_float(rexpon);
    result (-1 downto -fraction_width) := UNRESOLVED_float(rfract);
    result (exponent_width) := '0';
    return result;
  end function;
  signal n1 : float32;
begin
  process
    variable uf : unsigned(26 downto 0) := "001010000000000000000000000";
    variable re : signed(8 downto 0) := "000000000";
  begin
    wait for 1 ns;
    n1 <= nm(uf, re, 8, 23, 3);
    wait;
  end process;
end architecture;
