-- G134 (v3.2.5): los operadores relacionales estan definidos entre booleanos (false < true).
-- GHDL: lt = '1', le = '1', gt = '0', ge = '0' al inicio; tras 5 ns (a = true, b = true): lt = '0', le = '1', gt = '0', ge = '1'.
library ieee;
use ieee.std_logic_1164.all;

entity bool_rel is
end entity;

architecture tb of bool_rel is
  signal a : boolean := false;
  signal b : boolean := true;
  signal lt, le, gt, ge : std_logic;
begin
  process (a, b)
  begin
    if a < b then lt <= '1'; else lt <= '0'; end if;
    if a <= b then le <= '1'; else le <= '0'; end if;
    if a > b then gt <= '1'; else gt <= '0'; end if;
    if a >= b then ge <= '1'; else ge <= '0'; end if;
  end process;
  a <= true after 5 ns;
end architecture;
