-- M18: `use work.all` names no unit. GHDL 6: no error.
library ieee; use ieee.std_logic_1164.all;
use work.all;

entity uses_work_all is
  port (a : in std_logic; y : out std_logic);
end entity;

architecture rtl of uses_work_all is
begin
  y <= a;
end architecture;
