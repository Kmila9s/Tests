-- M18: names a package another file of the project declares. GHDL 6 (after my_pkg.vhd): no error.
library ieee; use ieee.std_logic_1164.all;
use work.my_pkg.all;

entity uses_my_pkg is
  port (a : in std_logic_vector(WIDTH - 1 downto 0); y : out std_logic_vector(WIDTH - 1 downto 0));
end entity;

architecture rtl of uses_my_pkg is
begin
  y <= a;
end architecture;
