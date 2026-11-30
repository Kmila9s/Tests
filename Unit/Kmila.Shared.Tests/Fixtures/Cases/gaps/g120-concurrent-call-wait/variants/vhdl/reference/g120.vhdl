-- G120: a concurrent procedure call whose procedure waits (a testbench clock generator).
-- LRM 11.4: its equivalent process has no sensitivity list; the call is followed by
-- `wait on` the signals of its actuals (none here: `wait;`), so the procedure runs once.
library ieee;
use ieee.std_logic_1164.all;

entity g120 is
end entity;

architecture sim of g120 is
  signal clk : std_logic := '0';

  procedure clock_gen(signal c : out std_logic; constant half : in time; constant n : in natural) is
  begin
    for i in 1 to n loop
      c <= '1';
      wait for half;
      c <= '0';
      wait for half;
    end loop;
  end procedure;
begin
  clock_gen(clk, 2 ns, 4);
end architecture;
