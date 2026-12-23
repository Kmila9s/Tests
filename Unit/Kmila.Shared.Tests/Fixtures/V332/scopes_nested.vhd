-- v3.3.2 B: nested instances, a for generate of instances and an inout formal.
library ieee;
use ieee.std_logic_1164.all;

entity leaf is
  port (x : in std_logic; y : out std_logic; io : inout std_logic);
end entity;

architecture rtl of leaf is
  signal inner : std_logic;
begin
  inner <= not x;
  y <= inner;
  io <= 'Z';
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity mid is
  port (a : in std_logic_vector(1 downto 0); s : out std_logic_vector(1 downto 0); bus_io : inout std_logic);
end entity;

library ieee;
use ieee.std_logic_1164.all;

architecture rtl of mid is
  signal c : std_logic_vector(1 downto 0);
begin
  g : for i in 0 to 1 generate
    u : entity work.leaf port map (x => a(i), y => c(i), io => bus_io);
  end generate;
  s <= c;
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity scopes_top is
end entity;

architecture sim of scopes_top is
  signal a, s : std_logic_vector(1 downto 0) := "01";
  signal shared_bus : std_logic := 'H';
begin
  m0 : entity work.mid port map (a => a, s => s, bus_io => shared_bus);
end architecture;
