-- G120 with signal formals: a concurrent call of a procedure that waits. LRM 11.4: the
-- equivalent process is the call followed by "wait on" the signals of the in/inout actuals
-- (here a); the out actual y is not in the list.
library ieee;
use ieee.std_logic_1164.all;

entity g120in is
end entity;

architecture sim of g120in is
  signal a : std_logic := '0';
  signal y : std_logic := '0';
  signal n : integer := 0;

  procedure follow(signal i : in std_logic; signal o : out std_logic; signal cnt : inout integer) is
  begin
    o <= i;
    wait for 1 ns;
    o <= not i;
    cnt <= cnt + 1;
  end procedure;
begin
  follow(a, y, n);

  stim : process
  begin
    wait for 5 ns;
    a <= '1';
    wait for 5 ns;
    a <= '0';
    wait;
  end process;
end architecture;
