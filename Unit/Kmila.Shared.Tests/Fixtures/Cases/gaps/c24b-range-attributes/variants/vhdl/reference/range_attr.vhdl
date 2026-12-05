-- Ranges copied with 'range and 'reverse_range (a local declared t (arg'range), a slice x(y'range)),
-- per-call sized locals of an array of std_ulogic of the design, numeric_std 2008's UNRESOLVED_UNSIGNED,
-- and VHDL-2008's predefined minimum/maximum (C24b, from fixed_pkg's bodies).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
package rap is
  type uf is array (integer range <>) of std_ulogic;
  function ones(arg : uf) return integer;
  function widen(arg : uf) return integer;
  function add1(arg : UNRESOLVED_UNSIGNED) return integer;
end package;
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
package body rap is
  function ones(arg : uf) return integer is
    variable copy : uf (arg'range);
    variable n : integer := 0;
  begin
    copy := arg;
    for i in copy'range loop
      if copy(i) = '1' then n := n + 1; end if;
    end loop;
    return n * 100 + copy'length;
  end function;
  function widen(arg : uf) return integer is
    variable x : uf (arg'high + 2 downto arg'low) := (others => '0');
    variable n : integer := 0;
  begin
    x(arg'range) := arg;
    for i in x'range loop
      if x(i) = '1' then n := n + 1; end if;
    end loop;
    return n * 1000 + x'length * 10 + minimum(arg'low, 0) + maximum(3, arg'high);
  end function;
  function add1(arg : UNRESOLVED_UNSIGNED) return integer is
    variable r : UNRESOLVED_UNSIGNED (arg'range);
  begin
    r := arg + 1;
    return to_integer(r);
  end function;
end package body;
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.rap.all;
entity range_attr is
end entity;
architecture sim of range_attr is
  signal a, b, c : integer := 0;
  signal mn : real := 0.0;
begin
  process
    variable v : uf (3 downto -4) := "10110010";
  begin
    wait for 1 ns;
    a <= ones(v);
    b <= widen(v);
    c <= add1(to_unsigned(41, 8));
    mn <= minimum(2.5, 1.25) + maximum(0.5, 0.25);
    wait;
  end process;
end architecture;
