-- G124: un procedimiento y un proceso escritos en una sola línea dentro de la arquitectura.
library ieee;
use ieee.std_logic_1164.all;
entity g124 is
end entity;
architecture sim of g124 is
  signal y : std_logic := '0';
  procedure pulse(signal s : out std_logic) is begin s <= '1'; wait for 1 ns; s <= '0'; end procedure;
begin
  p : process begin pulse(y); wait; end process;
end architecture;
