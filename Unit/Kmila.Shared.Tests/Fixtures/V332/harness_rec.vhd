-- v3.3.2 F: a record input registered to a record output, with one field changed.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.harness_types_pkg.all;
entity harness_rec is
  port (clk : in std_logic; din : in pkt; dout : out pkt);
end entity;
architecture rtl of harness_rec is
begin
  process (clk)
  begin
    if rising_edge(clk) then
      dout <= din;
      dout.len <= din.len + 1;
      dout.ok <= not din.ok;
    end if;
  end process;
end architecture;
