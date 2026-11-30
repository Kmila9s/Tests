-- The end of the run (severity failure, or std.env.stop) inside a process does not
-- apply the assignments that process made in the same delta.
use std.env.all;

entity end_nocommit is
end entity;

architecture sim of end_nocommit is
  signal n : integer := 0;
  signal m : integer := 0;
  signal k : integer := 0;
begin
  process
  begin
    for i in 1 to 5 loop
      n <= i;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process
  begin
    wait for 2 ns;
    m <= 7;
    k <= 9;
    wait for 0 ns;
    m <= 8;
    stop;
    wait;
  end process;
end architecture;
