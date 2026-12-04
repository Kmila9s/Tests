-- C24b: operators declared by the user for a record type ("+", "-" binary and unary, "*" with an
-- integer operand, "=", abs), chained, inside another function and in a concurrent assignment.
-- Before, the predefined operator ran on the records' stored bits: a wrong value without a word.
package cplx_pkg is
  type cplx is record
    re, im : integer;
  end record;
  function "+" (l, r : cplx) return cplx;
  function "-" (l, r : cplx) return cplx;
  function "-" (z : cplx) return cplx;
  function "*" (l : cplx; k : integer) return cplx;
  function "=" (l, r : cplx) return boolean;
  function "abs" (z : cplx) return integer;
  function twice(z : cplx) return cplx;
end package;

package body cplx_pkg is
  function "+" (l, r : cplx) return cplx is
  begin
    return (l.re + r.re, l.im + r.im);
  end function;
  function "-" (l, r : cplx) return cplx is
  begin
    return (l.re - r.re, l.im - r.im);
  end function;
  function "-" (z : cplx) return cplx is
  begin
    return (-z.re, -z.im);
  end function;
  function "*" (l : cplx; k : integer) return cplx is
  begin
    return (l.re * k, l.im * k);
  end function;
  function "=" (l, r : cplx) return boolean is
  begin
    return l.re = r.re and l.im = r.im;
  end function;
  function "abs" (z : cplx) return integer is
  begin
    return z.re * z.re + z.im * z.im;
  end function;
  function twice(z : cplx) return cplx is
  begin
    return z + z;
  end function;
end package body;

use work.cplx_pkg.all;

entity user_ops is
end entity;

architecture sim of user_ops is
  signal a : cplx := (3, 4);
  signal b : cplx := (1, -2);
  signal s : cplx := (0, 0);
  signal sre, sim2, cre, cim, dre, mag : integer := 0;
  signal same : boolean := false;
begin
  s <= a + b;
  sre <= s.re;
  sim2 <= s.im;
  process
    variable c, d : cplx;
  begin
    wait for 1 ns;
    c := a + b - (-a) * 2;
    cre <= c.re;
    cim <= c.im;
    d := twice(b) + a + a;
    dre <= d.re;
    mag <= abs(a);
    same <= (a + b) = (b + a);
    wait for 1 ns;
    a <= (5, 5);
    wait;
  end process;
end architecture;
