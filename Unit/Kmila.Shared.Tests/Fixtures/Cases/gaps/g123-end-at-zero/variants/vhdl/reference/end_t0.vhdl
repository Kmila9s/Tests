-- End of the run at instant 0: in the initialization, and one delta later.
use std.env.all;

entity end_t0 is
  generic (LATE : boolean := false);
end entity;

architecture sim of end_t0 is
  signal n : integer := 5;
  signal m : integer := 0;
begin
  n <= 6;
  m <= n;

  process
  begin
    if LATE then
      wait until m = 6;
    end if;
    stop;
  end process;
end architecture;
