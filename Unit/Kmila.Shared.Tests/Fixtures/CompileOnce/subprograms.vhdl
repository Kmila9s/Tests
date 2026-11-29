-- v3.2.2 compile-once guard: user functions (arguments, return) and procedures
-- called from a sensitivity-list process, from a process with wait and from a
-- function.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity subprograms is
  port (f : out integer; p : out integer; q : out std_logic);
end entity;

architecture sim of subprograms is
  signal n : integer := 0;

  function twice(x : integer) return integer is
  begin
    return x + x;
  end function;

  function plus(a : integer; b : integer) return integer is
    variable t : integer;
  begin
    t := a + b;
    return twice(t) / 2;
  end function;

  procedure put(x : in integer; signal r : out integer) is
    variable t : integer;
  begin
    t := x * 3;
    if t > 10 then
      t := t - 10;
    end if;
    r <= t;
  end procedure;

  procedure blink(signal o : out std_logic) is
  begin
    o <= '1';
    wait for 1 ns;
    o <= '0';
    wait for 1 ns;
  end procedure;
begin
  process
  begin
    wait for 1 ns;
    n <= n + 1;
  end process;

  process (n)
  begin
    f <= plus(n, 2);
    put(n, p);
  end process;

  process
  begin
    blink(q);
  end process;
end architecture;
