-- M18: a design that uses a package no file declares. GHDL 6: error at 3:10 (unit "missing_pkg" not found in library "work").
library ieee; use ieee.std_logic_1164.all;
use work.missing_pkg.all;

entity uses_missing is
  port (a : in std_logic; y : out std_logic);
end entity;

architecture rtl of uses_missing is
begin
  y <= a;
end architecture;
