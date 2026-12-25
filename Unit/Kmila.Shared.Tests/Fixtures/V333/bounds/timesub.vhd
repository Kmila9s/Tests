library std;
use std.textio.all;
entity timesub is end entity;
architecture a of timesub is
  subtype short is time range 0 ns to 10 ns;
  signal t : short := 0 ns;
  constant d : delay_length := 5 ns;
begin
  process
    variable l : line;
  begin
    wait for 1 ns;
    t <= 7 ns;
    wait for 1 ns;
    report "t=" & to_string(t) & " d=" & to_string(d) & " sum=" & to_string(t + d) & " img=" & time'image(t);
    write(l, t);
    write(l, string'(" "));
    write(l, d * 2);
    writeline(output, l);
    wait for d;
    report "waited " & to_string(now);
    t <= 20 ns;
    wait for 1 ns;
    wait;
  end process;
end architecture;
