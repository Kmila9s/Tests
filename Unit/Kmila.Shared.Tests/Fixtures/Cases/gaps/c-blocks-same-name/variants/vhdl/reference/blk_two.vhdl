-- v3.3.2 C: two blocks of one architecture declare a signal of the same name: two
-- objects (LRM 14.5.3), each in its block's scope.
library ieee;
use ieee.std_logic_1164.all;

entity blk_two is
end entity;

architecture sim of blk_two is
  signal a : std_logic := '0';
  signal p, q : std_logic;
begin
  b1 : block
    signal u : std_logic;
  begin
    u <= a;
    p <= u;
  end block b1;

  b2 : block
    signal u : std_logic;
  begin
    u <= not a;
    q <= u;
  end block b2;

  process
  begin
    wait for 5 ns;
    a <= '1';
    wait;
  end process;
end architecture;
