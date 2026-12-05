-- C24b: locals whose range each call computes, passed to unconstrained formals of a procedure and of a
-- function; an aggregate choice `fr'range`; and an attribute given alone as an argument (`resize(e, e'length)`).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

package call_ranged_pkg is
  type fl is array (integer range <>) of std_ulogic;
  procedure split (arg : in fl; fr : out unsigned; o : out signed);
  function top (arg : fl) return signed;
  function widen (expon : signed; constant w : natural) return signed;
end package;

package body call_ranged_pkg is
  procedure split (arg : in fl; fr : out unsigned; o : out signed) is
    constant w  : natural := arg'high;
    variable e  : signed (o'range);
  begin
    fr := (fr'range => '0');
    e := signed(std_logic_vector(arg(w-1 downto 0)));
    e (w-1) := not e(w-1);
    o := e;
  end procedure;
  function top (arg : fl) return signed is
    constant hw : natural := arg'high;
    constant lw : natural := -arg'low;
    variable fr : unsigned (3 downto 0);
    variable o  : signed (hw-1 downto 0);
    variable lr : fl (hw downto -lw);
  begin
    lr := arg;
    split (arg => lr, fr => fr, o => o);
    return o;
  end function;
  function widen (expon : signed; constant w : natural) return signed is
    variable exp : signed (w+1 downto 0);
  begin
    exp := resize (expon, exp'length);
    return exp;
  end function;
end package body;

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.call_ranged_pkg.all;

entity call_ranged_actuals is
end entity;

architecture sim of call_ranged_actuals is
  constant x : fl(4 downto -3) := "10101011";
  signal e3 : signed(2 downto 0) := "101";
  signal t : signed(3 downto 0);
  signal w : signed(9 downto 0);
begin
  t <= top(x);
  w <= widen(e3, 8);
end architecture;
