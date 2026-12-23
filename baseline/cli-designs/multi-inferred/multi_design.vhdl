-- v3.3.2 E (CLI golden): a design in two files whose top's file name is not an entity. `kmila sim -t multi_design.vhdl
-- --file chain_inv.vhdl` infers the entry "multi_design", which is no unit: Kmila elaborates the top PickTop chooses
-- (chain_top) and says so (ENTRY-NOT-FOUND). Before v3.3.2 it ran without elaborating the instance, silently.
-- GHDL 6.0.0: ghdl -a chain_inv.vhdl multi_design.vhdl; ghdl -r chain_top --vcd (y follows not s).
library ieee;
use ieee.std_logic_1164.all;
entity chain_top is end entity;
architecture rtl of chain_top is
  signal s, y : std_logic := '0';
begin
  s <= not s after 10 ns;
  u0 : entity work.chain_inv port map (i => s, o => y);
end architecture;
