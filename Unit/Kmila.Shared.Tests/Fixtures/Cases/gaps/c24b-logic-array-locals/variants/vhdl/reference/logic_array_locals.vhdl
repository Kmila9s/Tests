-- Locals of an array of std_ulogic of the design sized at each call (copy : uf (arg'range)), whole and element writes (C24b).
library ieee;
use ieee.std_logic_1164.all;
package logic_array_locals_pkg is
  type uf is array (integer range <>) of std_ulogic;
  function cnt(arg : uf) return integer;
  function cnt2(arg : uf) return integer;
end package;
package body logic_array_locals_pkg is
  function cnt(arg : uf) return integer is
    variable n : integer := 0;
  begin
    for i in arg'range loop
      if arg(i) = '1' then n := n + 1; end if;
    end loop;
    return n;
  end function;
  function cnt2(arg : uf) return integer is
    variable copy : uf (arg'range);
    variable n : integer := 0;
  begin
    copy := arg;
    for i in copy'range loop
      if copy(i) = '1' then n := n + 1; end if;
    end loop;
    return n;
  end function;
end package body;
library ieee;
use ieee.std_logic_1164.all;
use work.logic_array_locals_pkg.all;
entity logic_array_locals is
end entity;
architecture sim of logic_array_locals is
  signal a, b, c : integer := 0;
begin
  process
    variable v : uf (3 downto -4) := "10110010";
    variable n : integer := 0;
  begin
    wait for 1 ns;
    for i in v'range loop
      if v(i) = '1' then n := n + 1; end if;
    end loop;
    a <= n;
    b <= cnt(v);
    c <= cnt2(v);
    wait;
  end process;
end architecture;
