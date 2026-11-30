-- Two commits at the last instant before the end of the run: n (delta 1), then m (delta 2),
-- then std.env.stop in the process that sees m = 3.
use std.env.all;

entity end_chain is
end entity;

architecture sim of end_chain is
  signal n : integer := 0;
  signal m : integer := 0;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  m <= n;

  process
  begin
    wait until m = 3;
    stop;
  end process;
end architecture;
