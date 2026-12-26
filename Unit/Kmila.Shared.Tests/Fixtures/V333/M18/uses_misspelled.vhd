-- M18: misspells a package of the project. GHDL 6 (after my_pkg.vhd): 3:10 unit "my_pkgg" not found in library "work".
library ieee; use ieee.std_logic_1164.all;
use work.my_pkgg.all;

entity uses_misspelled is
  port (a : in std_logic; y : out std_logic);
end entity;

architecture rtl of uses_misspelled is
begin
  y <= a;
end architecture;
