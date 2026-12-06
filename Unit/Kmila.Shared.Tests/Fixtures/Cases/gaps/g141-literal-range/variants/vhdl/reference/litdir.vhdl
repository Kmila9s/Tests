library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity litdir is
end entity;

architecture sim of litdir is
  function asc (x : unsigned) return boolean is
  begin
    return x'ascending;
  end function;
  function lft (x : unsigned) return integer is
  begin
    return x'left;
  end function;
  signal a1 : boolean := false;
  signal l1 : integer := 99;
begin
  a1 <= asc("1010");
  l1 <= lft("1010");
end architecture;
