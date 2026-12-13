-- G142 (v3.2.7 C8): a subprogram nested in another is visible only inside it.
-- scaled declares its own twice and gt: inside scaled they hide the package's twice; outside it, twice is the
-- package's and gt is the architecture's signal.
library ieee;
use ieee.std_logic_1164.all;

package nest_pkg is
  function twice (x : integer) return integer;
  function scaled (x : integer) return integer;
  procedure bump (variable v : inout integer);
end package;

package body nest_pkg is
  function twice (x : integer) return integer is
  begin
    return 2 * x;
  end function;

  function scaled (x : integer) return integer is
    function twice (y : integer) return integer is
    begin
      return 10 * y;
    end function;
    function gt (a, b : integer) return boolean is
    begin
      return a > b;
    end function;
  begin
    if gt(x, 0) then
      return twice(x) + 1;
    else
      return twice(x) - 1;
    end if;
  end function;

  procedure bump (variable v : inout integer) is
    procedure step (variable w : inout integer) is
    begin
      w := w + 100;
    end procedure;
  begin
    step(v);
    v := v + twice(1);
  end procedure;
end package body;

library ieee;
use ieee.std_logic_1164.all;
use work.nest_pkg.all;

entity nest is
end entity;

architecture sim of nest is
  signal a, b, c, d : integer := 0;
  signal gt : integer := 0;

  procedure step (variable w : inout integer) is
  begin
    w := w - 1;
  end procedure;
begin
  process
    variable v : integer := 0;
  begin
    for i in -2 to 3 loop
      wait for 1 ns;
      a <= twice(i);
      b <= scaled(i);
      gt <= i;
      v := i;
      bump(v);
      step(v);
      d <= v;
    end loop;
    wait;
  end process;
  c <= twice(gt);
end architecture;
