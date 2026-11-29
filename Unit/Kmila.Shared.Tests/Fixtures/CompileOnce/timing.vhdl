-- v3.2.2 compile-once guard: delays written over constants and over variables
-- (after, reject, wait for).
library ieee;
use ieee.std_logic_1164.all;

entity timing is
  port (a : out std_logic; b : out std_logic; c : out std_logic);
end entity;

architecture sim of timing is
  constant HALF : time := 2 ns;
  signal clk : std_logic := '0';
begin
  clk <= not clk after HALF;
  a <= clk after HALF / 2;
  b <= reject 500 ps inertial clk after 1 ns;

  process
    variable d : time := 1 ns;
  begin
    c <= '1';
    wait for d;
    c <= '0';
    wait for 2 * d;
    d := d + 1 ns;
  end process;
end architecture;
