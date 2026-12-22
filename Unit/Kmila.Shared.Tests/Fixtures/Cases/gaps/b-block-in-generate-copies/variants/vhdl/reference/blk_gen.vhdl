-- v3.3.2 B: a block inside a for-generate declares one signal per copy (LRM 14.5.3).
-- Each copy drives its own 'u' with a different value; flattened as one shared 'u'
-- the two drivers resolve to 'X'.
library ieee;
use ieee.std_logic_1164.all;

entity blk_gen is
end entity;

architecture sim of blk_gen is
  signal a : std_logic_vector(1 downto 0) := "01";
  signal z : std_logic_vector(1 downto 0);
begin
  g : for i in 0 to 1 generate
    signal t : std_logic;
  begin
    t <= a(i);
    b : block
      signal u : std_logic;
    begin
      u <= t;
      z(i) <= u;
    end block b;
  end generate;

  process
  begin
    wait for 5 ns;
    a <= "10";
    wait for 5 ns;
    wait;
  end process;
end architecture;
