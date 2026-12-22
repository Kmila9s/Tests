-- v3.3.2 C: a block in the architecture of an entity instantiated twice declares one
-- signal per instance (LRM 14.5.3: each instance elaborates its own block).
library ieee;
use ieee.std_logic_1164.all;

entity cell is
  port (x : in std_logic; y : out std_logic);
end entity;

architecture rtl of cell is
begin
  b : block
    signal u : std_logic;
  begin
    u <= x;
    y <= u;
  end block b;
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity blk_inst is
end entity;

architecture sim of blk_inst is
  signal x1 : std_logic := '0';
  signal x2 : std_logic := '1';
  signal y1, y2 : std_logic;
begin
  c1 : entity work.cell port map (x => x1, y => y1);
  c2 : entity work.cell port map (x => x2, y => y2);
  process
  begin
    wait for 5 ns;
    x1 <= '1';
    x2 <= '0';
    wait;
  end process;
end architecture;
