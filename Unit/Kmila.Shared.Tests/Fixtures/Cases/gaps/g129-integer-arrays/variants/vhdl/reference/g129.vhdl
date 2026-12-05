-- G129 (v3.2.5): arrays of integers (constant, signal, from a function with a local sized by its parameter, ranged elements).
library ieee;
use ieee.std_logic_1164.all;

entity g129 is
end entity;

architecture rtl of g129 is
  type itab_t is array (0 to 4) of integer;
  constant IT : itab_t := (0, 1, 4, 9, 16);
  signal a : integer := IT(3);
  signal t : itab_t := IT;
  signal b : integer := 0;
  type tbl_t is array (natural range <>) of integer;
  function init_tbl(n : natural) return tbl_t is
    variable r : tbl_t(0 to n - 1);
  begin
    for i in r'range loop
      r(i) := i * 10 - 3;
    end loop;
    return r;
  end function;
  constant TB : tbl_t(0 to 3) := init_tbl(4);
  type nat_arr is array (0 to 2) of natural range 0 to 15;
  signal small : nat_arr := (3, 15, 7);
  signal c, d, e : integer := 0;
begin
  b <= t(4);
  c <= TB(2);
  d <= small(1) + TB(0);
  process
  begin
    wait for 1 ns;
    t(4) <= -5;
    small(1) <= 9;
    wait;
  end process;
  e <= t(4) * 2;
end architecture;
